#!/usr/bin/env python3
"""Talk to the Windows-MCP desktop server (streamable HTTP, default port 8001).

This is the agent's *eyes and hands* on the desktop: it can screenshot the Binary Ninja window,
read its accessibility tree, click, type and send shortcuts. It is the visible channel; the
Binary Ninja MCP (port 24642) remains the exact analysis channel.

    python tools/annore/win_mcp.py tools
    python tools/annore/win_mcp.py call Screenshot '{"window":"Binary Ninja"}'
    python tools/annore/win_mcp.py shot [out.png]
    python tools/annore/win_mcp.py snapshot ["Binary Ninja"]

Exit codes: 0 ok, 2 server unreachable, 3 tool returned an error.
"""
import json
import os
import sys
import urllib.error
import urllib.request

URL = os.environ.get("WINDOWS_MCP_URL", "http://127.0.0.1:8001/mcp")
OUT_DIR = os.path.join(os.environ.get("TEMP", "."), "opencode")


class Mcp:
    def __init__(self, url=URL):
        self.url = url
        self.session = None
        self.next_id = 1

    def _post(self, payload):
        headers = {
            "content-type": "application/json",
            "accept": "application/json, text/event-stream",
        }
        if self.session:
            headers["mcp-session-id"] = self.session
        data = json.dumps(payload).encode("utf-8")
        req = urllib.request.Request(self.url, data=data, headers=headers, method="POST")
        with urllib.request.urlopen(req, timeout=180) as resp:
            body = resp.read().decode("utf-8", "replace")
            sid = resp.headers.get("mcp-session-id")
            if sid:
                self.session = sid
            return body

    @staticmethod
    def _decode(body):
        text = body.strip()
        if text.startswith("event:") or "\ndata:" in text:
            chunks = [l[5:].strip() for l in text.splitlines() if l.startswith("data:")]
            text = chunks[-1] if chunks else text
        return json.loads(text)

    def connect(self):
        body = self._post({
            "jsonrpc": "2.0", "id": 0, "method": "initialize",
            "params": {"protocolVersion": "2024-11-05", "capabilities": {},
                       "clientInfo": {"name": "win_mcp", "version": "1.0"}},
        })
        self._post({"jsonrpc": "2.0", "method": "notifications/initialized"})
        return self._decode(body)

    def rpc(self, method, params=None):
        self.next_id += 1
        payload = {"jsonrpc": "2.0", "id": self.next_id, "method": method}
        if params is not None:
            payload["params"] = params
        return self._decode(self._post(payload))

    def call(self, name, arguments):
        payload = self.rpc("tools/call", {"name": name, "arguments": arguments})
        if "error" in payload:
            raise RuntimeError(json.dumps(payload["error"])[:400])
        result = payload.get("result", {})
        return result


def _blocks(result):
    """Windows-MCP returns either {"content": [...]} or the list of blocks itself."""
    if isinstance(result, list):
        return result
    if isinstance(result, dict):
        return result.get("content") or []
    return []


def render(result):
    """Flatten an MCP tool result into printable text, keeping image paths visible."""
    content = _blocks(result)
    parts = []
    for item in content:
        if not isinstance(item, dict):
            parts.append(str(item)[:300])
            continue
        kind = item.get("type")
        if kind == "text":
            parts.append(item.get("text", ""))
        elif kind == "image":
            parts.append(f"[image {item.get('mimeType')} {len(item.get('data', ''))} b64 chars]")
        else:
            parts.append(json.dumps(item)[:500])
    if isinstance(result, dict) and result.get("isError"):
        parts.append("isError: true")
    return "\n".join(parts)


def save_images(result):
    """Write any image blocks to disk and return their paths (models can read files)."""
    os.makedirs(OUT_DIR, exist_ok=True)
    paths = []
    for i, item in enumerate(_blocks(result)):
        if not isinstance(item, dict) or item.get("type") != "image":
            continue
        import base64
        data = base64.b64decode(item.get("data", ""))
        path = os.path.join(OUT_DIR, f"win_mcp_{os.getpid()}_{i}.png")
        with open(path, "wb") as fh:
            fh.write(data)
        paths.append(path)
    return paths


def main(argv):
    mcp = Mcp()
    try:
        mcp.connect()
    except urllib.error.URLError as exc:
        print(f"windows-mcp unreachable at {URL} ({exc})", file=sys.stderr)
        print("start it: uvx windows-mcp serve --transport streamable-http --port 8001", file=sys.stderr)
        return 2

    if not argv or argv[0] in ("help", "-h", "--help"):
        print(__doc__)
        return 0

    op = argv[0].lower()

    if op == "tools":
        payload = mcp.rpc("tools/list")
        for tool in payload["result"]["tools"]:
            props = (tool.get("inputSchema") or {}).get("properties") or {}
            args = ", ".join(props) if props else "-"
            print(f"{tool['name']}({args})")
            desc = (tool.get("description") or "").strip().splitlines()
            if desc:
                print(f"    {desc[0][:150]}")
        return 0

    if op == "call":
        if len(argv) < 2:
            print("usage: call <ToolName> ['<json args>']", file=sys.stderr)
            return 1
        args = json.loads(argv[2]) if len(argv) > 2 else {}
        result = mcp.call(argv[1], args)
        print(render(result))
        for path in save_images(result):
            print(f"image saved: {path}")
        return 3 if result.get("isError") else 0

    if op == "wait":
        # Every tool except ControlStatus is gated on the user being physically idle for 10 s
        # (windows_mcp/desktop/control.py: _tick_locked). Poll, then run the requested call.
        seconds = float(argv[1]) if len(argv) > 1 else 60.0
        tool = argv[2] if len(argv) > 2 else "Screenshot"
        args = json.loads(argv[3]) if len(argv) > 3 else {}
        import time
        deadline = time.time() + seconds
        while True:
            status = mcp.call("ControlStatus", {})
            state = status.get("structuredContent") or {}
            if not state:
                try:
                    state = json.loads(render(status))
                except Exception:
                    state = {"state": "unknown"}
            if state.get("state") in ("ready", "ai"):
                break
            if time.time() >= deadline:
                print(f"still {state.get('state')} after {seconds:.0f}s "
                      f"(user idle wait {state.get('wait_seconds')})", file=sys.stderr)
                return 4
            time.sleep(0.7)
        result = mcp.call(tool, args)
        print(render(result))
        for path in save_images(result):
            print(f"image saved: {path}")
        return 3 if result.get("isError") else 0

    if op in ("shot", "screenshot"):
        args = {"window": argv[1]} if len(argv) > 1 else {}
        result = mcp.call("Screenshot", args)
        print(render(result))
        paths = save_images(result)
        for path in paths:
            print(f"image saved: {path}")
        return 0 if paths or not result.get("isError") else 3

    if op in ("snapshot", "snap"):
        args = {"use_vision": False}
        if len(argv) > 1:
            args["window"] = argv[1]
        result = mcp.call("Snapshot", args)
        print(render(result))
        return 0

    print(f"unknown op {op!r}", file=sys.stderr)
    print(__doc__)
    return 1


if __name__ == "__main__":
    raise SystemExit(main(sys.argv[1:]))
