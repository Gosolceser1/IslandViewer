#!/usr/bin/env python3
"""One synchronised step: move the Binary Ninja view to an address, then read it through MCP.

    python tools/annore/bn_step.py decompile 0x1424786e0 [lines]
    python tools/annore/bn_step.py disasm    0x1424786e0 [lines]
    python tools/annore/bn_step.py xrefs     0x14247a280
    python tools/annore/bn_step.py info      0x14247a280

Call-graph and structure (all take a function start expression unless noted):

    callers     who calls this            callees     what it calls
    blocks      basic blocks              complexity  cyclomatic metrics
    stack       stack layout              il          IL (kind as 2nd arg: hlil|mlil|llil)
    from        outgoing function refs    data        data xrefs TO an address
    symbols     symbol search (query)     strings     string search (query)
    functions   function search (query)   triage      view summary, no address
    at          which function contains an address (mid-address lookup; the other
                function ops require an exact function start)

Anything else:

    call <tool> ['{"json":"args"}']       raw passthrough to any of the 75 MCP tools
    active <binaryView>                   select the active view (persists in the GUI server)
    views                                 list open views and items

`--no-sync` skips the GUI half (no keystrokes); use it from automation. Search ops and
`triage`/`views`/`active`/`call` never touch the GUI, because their argument is not an address.

Why this exists: the user watches the Binary Ninja window while the agent reads the same address
through the MCP server. Running the read and the navigation as two separate calls lets them drift —
the screen stays on one address while the analysis moves to another. This keeps them on the same one.

The GUI half is keyboard only (bn_focus: Ctrl+Alt+G, select-all, address, Enter), so the mouse is
never touched and no screenshot is taken.

The tool inventory is `docs/anno1800/tools/BINJA-MCP-TOOLS.md`, generated from the running server by
`tools/annore/bn_tools.py` — check there before assuming a tool does not exist.
"""
import json
import os
import sys
import time
import urllib.error
import urllib.request

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bn_visible as b  # noqa: E402

BN_MCP = "http://127.0.0.1:24642/mcp"


class BnMcp:
    def __init__(self, url=BN_MCP):
        self.url = url
        self.session = None
        self.next_id = 1

    def _post(self, payload):
        headers = {"content-type": "application/json",
                   "accept": "application/json, text/event-stream"}
        if self.session:
            headers["mcp-session-id"] = self.session
        req = urllib.request.Request(self.url, data=json.dumps(payload).encode(),
                                     headers=headers, method="POST")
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
        self._post({"jsonrpc": "2.0", "id": 0, "method": "initialize",
                    "params": {"protocolVersion": "2024-11-05", "capabilities": {},
                               "clientInfo": {"name": "bn_step", "version": "1"}}})
        self._post({"jsonrpc": "2.0", "method": "notifications/initialized"})

    def call(self, name, args):
        self.next_id += 1
        payload = self._decode(self._post({
            "jsonrpc": "2.0", "id": self.next_id, "method": "tools/call",
            "params": {"name": name, "arguments": args}}))
        if "error" in payload:
            raise RuntimeError(json.dumps(payload["error"])[:300])
        res = payload.get("result", {})
        blocks = res.get("content") or []
        return "\n".join(x.get("text", "") for x in blocks if x.get("type") == "text")


# op -> (tool, argument key, navigates the GUI, passes a result limit)
OPS = {
    "decompile":  ("bn_function_decompile", "function", True, True),
    "disasm":     ("bn_function_disassembly", "function", True, True),
    "xrefs":      ("bn_function_xrefs_to", "function", True, False),
    "info":       ("bn_function_info", "function", True, False),
    "callers":    ("bn_function_callers", "function", True, False),
    "callees":    ("bn_function_callees", "function", True, False),
    "blocks":     ("bn_function_basic_blocks", "function", True, False),
    "complexity": ("bn_function_complexity", "function", True, False),
    "stack":      ("bn_function_stack_layout", "function", True, False),
    "from":       ("bn_function_xrefs_from", "function", True, False),
    "il":         ("bn_function_il", "function", True, False),
    "data":       ("bn_data_xrefs_to", "address", True, False),
    "symbols":    ("bn_symbol_list", "query", False, True),
    "strings":    ("bn_string_list", "query", False, True),
    "functions":  ("bn_function_list", "query", False, True),
    "triage":     ("bn_binary_view_triage", None, False, False),
    "views":      ("bn_binary_view_list", None, False, False),
}

NO_LIMIT = {"triage", "views", "callers", "callees", "blocks", "complexity", "stack", "from", "data"}


def sync_gui(address):
    b.ps_keys("%^g")
    time.sleep(1.0)
    b.ps_keys("^a")
    b.ps_keys(address)
    time.sleep(0.2)
    b.ps_keys("{ENTER}")
    time.sleep(0.7)


def main(argv):
    argv = [a for a in argv if a != "--no-sync"]
    no_sync = len(argv) != len(sys.argv) - 1
    if not argv:
        print(__doc__)
        return 1

    op = argv[0]
    mcp = BnMcp()
    try:
        mcp.connect()
    except urllib.error.URLError as exc:
        print(f"MCP unreachable at {BN_MCP}: {exc}", file=sys.stderr)
        return 2

    if op == "active":
        if len(argv) < 2:
            print("usage: bn_step.py active <binaryView>")
            return 1
        print(mcp.call("bn_binary_view_set_active", {"binaryView": argv[1]}))
        return 0

    if op == "call":
        if len(argv) < 2:
            print("usage: bn_step.py call <tool> ['{json args}']")
            return 1
        args = json.loads(argv[2]) if len(argv) > 2 else {}
        print(mcp.call(argv[1], args))
        return 0

    if op == "at":
        # Resolve the function that contains an address. bn_function_list is address-sorted and
        # paged, and the function tools require exact starts, so binary-search the list: this
        # works for named and unnamed functions alike.
        if len(argv) < 2:
            print("usage: bn_step.py at <address>")
            return 1
        want = int(argv[1], 16)

        first = mcp.call("bn_function_list", {"limit": 1, "offset": 0})
        total = 0
        for line in first.splitlines():
            if line.startswith("total:"):
                total = int(line.split(":", 1)[1])
        if not total:
            print("function list unavailable", file=sys.stderr)
            return 2

        lo, hi = 0, total - 1
        while lo <= hi:
            mid = (lo + hi) // 2
            text = mcp.call("bn_function_list", {"limit": 1, "offset": mid})
            got = None
            for line in text.splitlines():
                if line.startswith("| 0x"):
                    cells = [c.strip() for c in line.strip("|").split("|")]
                    got = (int(cells[4], 16), int(cells[5], 16), cells[2], cells[4], cells[5], cells[6])
                    break
            if not got:
                break
            start, end, name, los, his, sig = got
            if want < start:
                hi = mid - 1
            elif want > end:
                lo = mid + 1
            else:
                print("%s (%s..%s) %s" % (name, los, his, sig))
                return 0
        print("no function contains 0x%x (%d functions searched by address)" % (want, total))
        return 1

    if op not in OPS:
        print(__doc__)
        return 1

    tool, key, navigates, takes_limit = OPS[op]
    args = {}
    if key:
        if len(argv) < 2:
            print(f"usage: bn_step.py {op} <{key}>")
            return 1
        args[key] = argv[1]
    if takes_limit:
        args["limit"] = int(argv[2]) if len(argv) > 2 else 60
    if op == "il" and len(argv) > 2:
        args["kind"] = argv[2]

    if navigates and not no_sync:
        sync_gui(argv[1])
        print(f"--- view: {argv[1]} ---", flush=True)

    print(mcp.call(tool, args))
    return 0


if __name__ == "__main__":
    raise SystemExit(main(sys.argv[1:]))
