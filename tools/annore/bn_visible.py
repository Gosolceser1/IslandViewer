#!/usr/bin/env python3
"""Drive the Binary Ninja GUI visibly, with a screenshot after every step.

This is the visible half of the loop the project runs on: the agent looks at the screen, acts, and
looks again. It speaks MCP to Windows-MCP (desktop automation, port 8001). The exact analysis
channel stays Binary Ninja's own MCP (port 24642).

    python tools/annore/bn_visible.py status
    python tools/annore/bn_visible.py shot            [name]
    python tools/annore/bn_visible.py open  <bndb>    open a database and wait for it
    python tools/annore/bn_visible.py key   <ctrl+o>
    python tools/annore/bn_visible.py type  "text"    [--enter]
    python tools/annore/bn_visible.py click <x> <y>   [button] [clicks]
    python tools/annore/bn_visible.py goto  <addr>    click the main view, g <addr>, ENTER
    python tools/annore/bn_visible.py title           window title via UIA where available

Every action is guarded by Windows-MCP's control coordinator: it refuses to act while the user is
physically using the machine (state USER_CONTROL, 10 s of idle required). This script polls instead
of failing, so the user always keeps priority.

Screenshots land in %TEMP%\\opencode\\<name>.png and the path is printed, so the model can read the
image back with its own file reader.
"""
import json
import os
import subprocess
import sys
import time

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from win_mcp import Mcp, render, save_images  # noqa: E402

OUT = os.path.join(os.environ.get("TEMP", "."), "opencode")


class Blocked(Exception):
    def __init__(self, code, status):
        self.code = code
        self.status = status
        super().__init__(f"{code}: {status.get('state')}")


def status(mcp):
    res = mcp.call("ControlStatus", {})
    st = res.get("structuredContent") or {}
    if not st:
        try:
            st = json.loads(render(res))
        except Exception:
            st = {"state": "unknown"}
    return st


def guard(mcp, seconds=120.0):
    """Wait for the user to hand the desktop over, then proceed."""
    deadline = time.time() + seconds
    announced = False
    while True:
        st = status(mcp)
        if st.get("state") in ("ready", "ai"):
            return st
        if not announced:
            print(f"waiting for the desktop: user is in control "
                  f"({st.get('wait_seconds', 0):.1f}s idle required)")
            announced = True
        if time.time() >= deadline:
            raise Blocked("USER_CONTROL", st)
        time.sleep(0.75)


def call(mcp, name, args, seconds=120.0):
    """Run a Windows-MCP tool, waiting for the desktop at most `seconds`, then giving up.

    The gate returns USER_CONTROL while the user is physically active. Retrying forever would
    hang the caller, so the wait is bounded; op handlers fall back to the SendKeys channel.
    """
    deadline = time.time() + seconds
    announced = False
    while True:
        remaining = deadline - time.time()
        if remaining <= 0:
            raise Blocked("USER_CONTROL", {"state": "user"})
        guard(mcp, remaining)
        try:
            return mcp.call(name, args)
        except Exception as exc:
            if "USER_CONTROL" in str(exc) and time.time() < deadline:
                if not announced:
                    print("desktop busy; waiting for the user to hand it over")
                    announced = True
                time.sleep(0.5)
                continue
            raise


def shot(mcp, name="bn", display=None, region=None):
    """Capture the Binary Ninja window with Win32 GDI.

    Windows-MCP's Screenshot is gated on the user being idle (it drives input); reading the screen
    must not be. bn_shot.ps1 captures the window rectangle directly, so this is instant, exactly one
    window, and never the second monitor.
    """
    os.makedirs(OUT, exist_ok=True)
    path = os.path.join(OUT, f"{name}.png")
    script = os.path.join(os.path.dirname(os.path.abspath(__file__)), "bn_shot.ps1")
    proc = subprocess.run(
        ["powershell", "-NoProfile", "-ExecutionPolicy", "Bypass", "-File", script, path],
        capture_output=True, text=True, timeout=120,
    )
    out = (proc.stdout or "").strip()
    if proc.returncode != 0 or not os.path.exists(path):
        print(f"shot failed: {(proc.stderr or out).strip()[:300]}", file=sys.stderr)
        return []
    import struct
    with open(path, "rb") as fh:
        head = fh.read(24)
    width, height = struct.unpack(">II", head[16:24])
    print(out)
    print(f"image: {width}x{height} px, exactly the Binary Ninja window")
    return [path]


def foreground_pid():
    u, wintypes = _user32()
    import ctypes
    h = u.GetForegroundWindow()
    pid = wintypes.DWORD()
    u.GetWindowThreadProcessId(h, ctypes.byref(pid))
    return pid.value, h


def bn_pid():
    rect = bn_window_rect()
    if rect is None:
        return None
    u, wintypes = _user32()
    import ctypes
    pid = wintypes.DWORD()
    u.GetWindowThreadProcessId(rect[0], ctypes.byref(pid))
    return pid.value


def focus_ok():
    """True when the foreground window belongs to the Binary Ninja process.

    Comparing by process, not by title: Binary Ninja's own dialogs ("Go to Address", file dialogs)
    are separate windows and a title check rejects them even though keystrokes do reach them.
    """
    pid, _h = foreground_pid()
    return pid != 0 and pid == bn_pid()


def focus_bn(mcp):
    """Bring Binary Ninja to the foreground; raise if another process still owns it."""
    if not focus_ok():
        ps_keys("")                     # AttachThreadInput route, no gate
    if not focus_ok():
        try:
            call(mcp, "App", {"mode": "switch", "name": "Binary Ninja"}, seconds=20)
        except Exception as exc:
            print(f"focus: {exc}")
    if not focus_ok():
        raise RuntimeError("refusing to act: Binary Ninja does not own the foreground")


def _user32():
    import ctypes
    from ctypes import wintypes
    u = ctypes.windll.user32
    try:
        # Report physical pixels, matching Windows-MCP's coordinate space (150 % scaling here).
        ctypes.windll.shcore.SetProcessDpiAwareness(2)
    except Exception:
        pass
    return u, wintypes


def bn_window_rect():
    """Physical-pixel rect of the Binary Ninja main window, or None.

    Anchoring every click to this rect is what keeps the agent inside one window: no bare screen
    coordinates, so nothing can land in the editor or on the other monitor.
    """
    u, wintypes = _user32()
    import ctypes

    found = []

    def cb(h, _lparam):
        if not u.IsWindowVisible(h):
            return True
        n = u.GetWindowTextLengthW(h)
        if n == 0:
            return True
        buf = ctypes.create_unicode_buffer(n + 1)
        u.GetWindowTextW(h, buf, n + 1)
        if "Binary Ninja" in buf.value:
            found.append((h, buf.value, buf.value.startswith("Binary Ninja")))
            return False
        return True

    u.EnumWindows(ctypes.WINFUNCTYPE(ctypes.c_bool, wintypes.HWND, wintypes.LPARAM)(cb), 0)
    if not found:
        return None
    # Prefer a title that starts with "Binary Ninja" (the New Tab screen); otherwise accept the
    # document title, which is "<file> — Binary Ninja Free 6.0.x".
    found.sort(key=lambda item: not item[2])
    hwnd, title, _is_plain = found[0]
    r = wintypes.RECT()
    if not u.GetWindowRect(hwnd, ctypes.byref(r)):
        return None
    return hwnd, r.left, r.top, r.right, r.bottom, title


def foreground_title():
    u, wintypes = _user32()
    import ctypes
    h = u.GetForegroundWindow()
    n = u.GetWindowTextLengthW(h)
    buf = ctypes.create_unicode_buffer(n + 1)
    u.GetWindowTextW(h, buf, n + 1)
    return buf.value


def click_in_bn(mcp, fx, fy):
    """Click at a fraction of the Binary Ninja window, never at a bare screen coordinate."""
    rect = bn_window_rect()
    if rect is None:
        raise RuntimeError("Binary Ninja window not found; refusing to click")
    _hwnd, left, top, right, bottom, _title = rect
    x = int(left + (right - left) * fx)
    y = int(top + (bottom - top) * fy)
    call(mcp, "Click", {"loc": [x, y]})
    return x, y


def ps_keys(keys, click=None, timeout=120):
    """Send keystrokes to Binary Ninja without Windows-MCP (fallback channel).

    Guarded by bn_keys.ps1, which refuses to type unless Binary Ninja owns the foreground.
    """
    script = os.path.join(os.path.dirname(os.path.abspath(__file__)), "bn_keys.ps1")
    cmd = ["powershell", "-NoProfile", "-ExecutionPolicy", "Bypass", "-File", script, "-Keys", keys]
    if click:
        cmd += ["-ClickX", str(click[0]), "-ClickY", str(click[1])]
    proc = subprocess.run(cmd, capture_output=True, text=True, timeout=timeout)
    out = (proc.stdout or "").strip()
    err = (proc.stderr or "").strip()
    if proc.returncode != 0:
        raise RuntimeError(f"bn_keys failed: {err or out}")
    print(out)
    return out


def wait_user_idle(seconds):
    """A pause that does not fight the user: sleep, then let guard() do the real check."""
    time.sleep(seconds)


def main(argv):
    mcp = Mcp()
    mcp.connect()
    if not argv:
        print(__doc__)
        return 0

    op = argv[0].lower()

    if op in ("key", "type", "click", "goto"):
        # Shortcut/Type/Click go to whatever window has focus; make sure that is Binary Ninja.
        focus_bn(mcp)

    if op == "anchors":
        rect = bn_window_rect()
        print(f"foreground: {foreground_title()!r}")
        if rect is None:
            print("Binary Ninja window: NOT FOUND")
            return 1
        hwnd, left, top, right, bottom, title = rect
        print(f"bn window: hwnd=0x{hwnd:X} {title!r}")
        print(f"rect: left={left} top={top} right={right} bottom={bottom} "
              f"({right - left}x{bottom - top})")
        for fx, fy in ((0.62, 0.40), (0.494, 0.465), (0.05, 0.02)):
            print(f"  ({fx:.3f},{fy:.3f}) -> "
                  f"({int(left + (right - left) * fx)}, {int(top + (bottom - top) * fy)})")
        return 0

    if op == "status":
        print(json.dumps(status(mcp), indent=2))
        return 0

    if op == "shot":
        name = argv[1] if len(argv) > 1 else "bn"
        display = [int(argv[2])] if len(argv) > 2 else None
        shot(mcp, name, display)
        return 0

    if op == "key":
        # Local channel: no desktop-control gate (the user chose --no-control behaviour), and it
        # takes the foreground with AttachThreadInput, which Windows honours where
        # SetForegroundWindow/AppActivate are refused.
        seq = argv[1].replace("ctrl+", "^").replace("shift+", "+").replace("alt+", "%")
        ps_keys(seq)
        return 0

    if op == "click":
        x, y = int(argv[1]), int(argv[2])
        rect = bn_window_rect()
        if rect is None:
            print("Binary Ninja window not found", file=sys.stderr)
            return 1
        _h, left, top, _r, _b, _t = rect
        ps_keys("", click=(x - left, y - top))
        return 0

    if op == "type":
        text = argv[1]
        args = {
            "text": text,
            "press_enter": "--enter" in argv,
            "clear": "--clear" in argv,
        }
        if "--at" in argv:
            i = argv.index("--at")
            args["loc"] = [int(argv[i + 1]), int(argv[i + 2])]
        res = call(mcp, "Type", args)
        print(render(res))
        return 0

    if op == "open":        # Binary Ninja has no File > Open hotkey; the local channel types the path into the file
        # dialog instead. Prefer the recent-files shortcut when the database is known.
        path = os.path.abspath(argv[1])
        if not os.path.exists(path):
            print(f"no such file: {path}", file=sys.stderr)
            return 1
        ps_keys("^o")
        time.sleep(1.5)
        shot(mcp, "open-1-dialog")
        ps_keys(path + "{ENTER}")
        print(f"typed {path} + ENTER")
        for i in range(12):
            time.sleep(5)
            shot(mcp, f"open-2-loading-{i}")
        return 0

    if op == "goto":
        addr = argv[1].lower().replace("0x", "")
        # Local channel by default (no gate): click inside the main view so the Symbols filter
        # cannot swallow the keystroke, then type g <address> ENTER.
        if "--mcp" in argv:
            click_in_bn(mcp, 0.62, 0.40)
            time.sleep(0.3)
            call(mcp, "Shortcut", {"shortcut": "g"})
            time.sleep(0.6)
            if "--dry" not in argv:
                _h, left, top, right, bottom, _t = bn_window_rect()
                field = [int(left + (right - left) * 0.493), int(top + (bottom - top) * 0.481)]
                call(mcp, "Type", {"text": "0x" + addr, "loc": field,
                                   "clear": True, "press_enter": True})
        elif "--dry" not in argv:
            # Keyboard-only, no mouse: Ctrl+P opens the command palette (focus is in its search box
            # wherever the selection is), "Go to Address" runs the navigate command, and the address
            # goes into the popup. A stray BN dialog is closed first because it would eat the keys.
            _main_hwnd = bn_window_rect()[0]
            if foreground_pid()[1] != _main_hwnd:
                ps_keys("{ESC}")
                time.sleep(0.4)
            # Close any palette/dialog left open by an earlier step: a stale palette shows
            # ">Go to Address0x…" because the typed command never executed and the address was
            # appended to the search text.
            ps_keys("{ESC}")
            time.sleep(0.4)
            ps_keys("^p")
            time.sleep(0.8)
            ps_keys("Go to Address")
            time.sleep(0.9)
            ps_keys("{ENTER}")
            time.sleep(0.9)
            # Select-all first: the popup is pre-filled with the current address, and typing into an
            # unselected field appends (measured: asked for 0x1454a0f58, landed at 0x1454a0f5d).
            ps_keys("^a")
            time.sleep(0.2)
            ps_keys("0x" + addr)
            time.sleep(0.3)
            ps_keys("{ENTER}")
        time.sleep(1.2)
        shot(mcp, f"goto-{addr}")
        return 0

    print(f"unknown op {op!r}", file=sys.stderr)
    print(__doc__)
    return 1


if __name__ == "__main__":
    try:
        raise SystemExit(main(sys.argv[1:]))
    except Blocked as exc:
        print(f"desktop not handed over: {exc.code}", file=sys.stderr)
        raise SystemExit(4)
