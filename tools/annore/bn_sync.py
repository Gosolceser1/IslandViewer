#!/usr/bin/env python3
"""Synchronised reverse engineering: background read + visible GUI movement in one command.

    python tools/annore/bn_sync.py decompile 0x1403afb30 [lines]
    python tools/annore/bn_sync.py disasm    0x1403afb30 [lines]
    python tools/annore/bn_sync.py xrefs     0x1454a0f58 [to|from]
    python tools/annore/bn_sync.py symbol_at 0x140076d80
    python tools/annore/bn_sync.py strings   "Resource File" [limit]
    python tools/annore/bn_sync.py comment   0x140076d80 "text"
    python tools/annore/bn_sync.py goto      0x1454a0f58

Two channels, always paired:

  background  the MCP server (binaryninja_ui_mcp at http://127.0.0.1:24642/mcp) answers the query.
              This is the agent's channel: exact, textual, no UI dependency.
  visible     tools/annore/bn_goto.ps1 clicks the disassembly pane and sends g <address> ENTER so
              the same address is on screen. This is the user's channel.

The pair is what "synchronised" means: the text in the transcript and the view on screen describe
the same address. If the GUI step fails the MCP result is still printed and the failure is shown
separately -- neither channel is faked.

Exit codes: 0 ok, 2 MCP unreachable, 3 GUI step failed (MCP result still printed).
"""
import json
import os
import subprocess
import sys
import urllib.error
import urllib.request

MCP_URL = "http://127.0.0.1:24642/mcp"
GOTO_PS1 = os.path.join(os.path.dirname(os.path.abspath(__file__)), "bn_goto.ps1")

USAGE = __doc__


class Mcp:
    def __init__(self, url=MCP_URL):
        self.url = url
        self.session = None
        self.next_id = 1

    def _post(self, payload, extra_headers=None):
        headers = {
            "content-type": "application/json",
            "accept": "application/json, text/event-stream",
        }
        if self.session:
            headers["mcp-session-id"] = self.session
        if extra_headers:
            headers.update(extra_headers)
        data = json.dumps(payload).encode("utf-8")
        req = urllib.request.Request(self.url, data=data, headers=headers, method="POST")
        with urllib.request.urlopen(req, timeout=120) as resp:
            body = resp.read().decode("utf-8", "replace")
            sid = resp.headers.get("mcp-session-id")
            if sid:
                self.session = sid
            return body

    def connect(self):
        out = self._post({
            "jsonrpc": "2.0", "id": 1, "method": "initialize",
            "params": {"protocolVersion": "2024-11-05", "capabilities": {},
                       "clientInfo": {"name": "bn_sync", "version": "1.0"}},
        })
        self._post({"jsonrpc": "2.0", "method": "notifications/initialized"})
        return out

    def call(self, name, arguments):
        self.next_id += 1
        body = self._post({
            "jsonrpc": "2.0", "id": self.next_id, "method": "tools/call",
            "params": {"name": name, "arguments": arguments},
        })
        # the server may answer as SSE; take the last JSON object
        text = body.strip()
        if text.startswith("event:") or "\ndata:" in text:
            chunks = [l[5:].strip() for l in text.splitlines() if l.startswith("data:")]
            text = chunks[-1] if chunks else text
        payload = json.loads(text)
        if "error" in payload:
            raise RuntimeError(json.dumps(payload["error"])[:300])
        result = payload.get("result", {})
        content = result.get("content") or []
        if content and content[0].get("type") == "text":
            return content[0]["text"]
        return json.dumps(result)[:2000]


def parse(argv):
    """Return (mcp_tool_name, mcp_arguments, address_for_gui).

    Argument names differ per tool: function tools take `function`, data tools take `address`,
    the comment tools take `comment` for the location. Getting this wrong returns invalid_params.
    """
    if not argv:
        raise SystemExit(USAGE)
    op = argv[0].lower()
    if op == "goto":
        return "bn_function_info", {"function": argv[1]}, argv[1]
    if op in ("decompile", "disasm"):
        args = {"function": argv[1]}
        if len(argv) > 2:
            args["limit"] = int(argv[2])
        name = "bn_function_decompile" if op == "decompile" else "bn_function_disassembly"
        return name, args, argv[1]
    if op == "xrefs":
        args = {"address": argv[1]}
        if len(argv) > 2:
            args["direction"] = argv[2]
        return "bn_data_xrefs_to", args, argv[1]
    if op == "symbol_at":
        return "bn_symbol_list_at", {"address": argv[1]}, argv[1]
    if op == "comment":
        return "bn_comment_set", {"comment": argv[1], "text": argv[2]}, argv[1]
    if op == "strings":
        args = {"query": argv[1]}
        if len(argv) > 2:
            args["limit"] = int(argv[2])
        return "bn_string_list", args, None
    raise SystemExit(f"unknown op {op!r}\n{USAGE}")


def gui_goto(address, xrefs=False):
    if not address:
        return True, "gui: skipped (no single address for this op)"
    if not os.path.exists(GOTO_PS1):
        return False, f"gui: {GOTO_PS1} missing"
    cmd = ["powershell", "-NoProfile", "-ExecutionPolicy", "Bypass", "-File", GOTO_PS1, address]
    if xrefs:
        cmd.append("-Xrefs")
    try:
        proc = subprocess.run(cmd, capture_output=True, text=True, timeout=60)
    except Exception as exc:
        return False, f"gui: failed to run {GOTO_PS1}: {exc}"
    out = (proc.stdout or "").strip()
    err = (proc.stderr or "").strip()
    if proc.returncode != 0:
        return False, f"gui: exit {proc.returncode} {err or out}".strip()
    return True, out or f"gui: g {address}"


def first_hit_address(text):
    for line in text.splitlines():
        line = line.strip()
        if line.startswith("| 0x"):
            return line.split("|")[1].strip()
    return None


def main(argv):
    mcp_name, args, address = parse(argv)
    mcp = Mcp()

    try:
        mcp.connect()
        text = mcp.call(mcp_name, args)
    except urllib.error.URLError as exc:
        print(f"background: MCP unreachable at {MCP_URL} ({exc})", file=sys.stderr)
        print("Binary Ninja must be running with Plugins > MCP > Start Server.", file=sys.stderr)
        return 2
    except Exception as exc:
        print(f"background: call failed: {exc}", file=sys.stderr)
        return 2

    if argv[0].lower() == "strings":
        address = first_hit_address(text)

    gui_ok, gui_note = gui_goto(address, xrefs=(argv[0].lower() == "xrefs"))

    print(text)
    print()
    print(gui_note)
    if not gui_ok:
        print("background result above is valid; only the visible step failed", file=sys.stderr)
        return 3
    return 0


if __name__ == "__main__":
    raise SystemExit(main(sys.argv[1:]))
