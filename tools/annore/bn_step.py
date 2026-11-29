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

Data, image and function detail:

    mem <addr> [len]     raw bytes as hex + ASCII (bn_memory_read)
    dataat <addr>        data variable/type/symbols at an address (bn_data_at)
    datavars <s> <e>     data variables in a range
    datafrom <addr>      data references from an address
    symat <addr>         symbols at an address
    entry                entry points        sections / segments / relocs   image tables
    imports / exports    query + limit       search <q>                     bn_function_search
    prototype <func>     function prototype  vars <func>                    local variables
    cc <func>            calling conventions types / typesearch / typeinfo   type database
    viewinfo / status    view and analysis   items                          open items

Anything else:

    call <tool> ['{"json":"args"}']       raw passthrough to any of the 75 MCP tools
    active <binaryView>                   select the active view (persists in the GUI server)
    views                                 list open views and items

`--no-sync` skips the GUI half (no keystrokes); use it from automation. `--all` follows the documented
pagination (`nextOffset` while `truncated`) and prints every page. Search ops and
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
import re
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
    "dataat":     ("bn_data_at", "address", False, False),
    "symat":      ("bn_symbol_list_at", "address", False, False),
    "entry":      ("bn_entry_point_list", None, False, True),
    "sections":   ("bn_section_list", None, False, True),
    "segments":   ("bn_segment_list", None, False, True),
    "relocs":     ("bn_relocation_list", None, False, True),
    "imports":    ("bn_import_list", "query", False, True),
    "exports":    ("bn_export_list", "query", False, True),
    "search":     ("bn_function_search", "query", False, True),
    "prototype":  ("bn_function_prototype_get", "function", True, False),
    "vars":       ("bn_variable_list", "function", True, False),
    "symbols":    ("bn_symbol_list", "query", False, True),
    "strings":    ("bn_string_list", "query", False, True),
    "functions":  ("bn_function_list", "query", False, True),
    "viewinfo":   ("bn_binary_view_info", None, False, False),
    "status":     ("bn_analysis_status", None, False, False),
    "items":      ("bn_open_item_list", None, False, True),
    "datafrom":   ("bn_data_xrefs_from", "address", False, True),
    "types":      ("bn_type_list", None, False, True),
    "typesearch": ("bn_type_search", "query", False, True),
    "typeinfo":   ("bn_type_info", "type", False, False),
    "cc":         ("bn_calling_convention_list", "function", True, False),
    "triage":     ("bn_binary_view_triage", None, False, False),
    "views":      ("bn_binary_view_list", None, False, True),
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
    all_pages = "--all" in argv
    argv = [a for a in argv if a not in ("--no-sync", "--all")]
    no_sync = "--no-sync" in sys.argv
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

    def run(tool, args):
        text = mcp.call(tool, args)
        stripped = text.strip()
        if stripped.startswith("{\"errorCode\"") or '\"errorCode\"' in stripped[:200]:
            print(text, file=sys.stderr)
            return 3
        print(text)
        if all_pages:
            # follow the documented pagination: nextOffset while truncated is true
            for _ in range(200):
                nxt = re.search(r"nextOffset:\s*(\d+)", text)
                trunc = re.search(r"truncated:\s*(true|false)", text)
                if not nxt or not trunc or trunc.group(1) != "true":
                    break
                args = dict(args)
                args["offset"] = int(nxt.group(1))
                text = mcp.call(tool, args)
                if '"errorCode"' in text[:200]:
                    print(text, file=sys.stderr)
                    return 3
                print(text)
        return 0

    if op == "call":
        if len(argv) < 2:
            print("usage: bn_step.py call <tool> ['{json args}']")
            return 1
        args = json.loads(argv[2]) if len(argv) > 2 else {}
        return run(argv[1], args)

    if op == "mem":
        if len(argv) < 2:
            print("usage: bn_step.py mem <address> [length]")
            return 1
        length = int(argv[2], 0) if len(argv) > 2 else 64
        text = mcp.call("bn_memory_read", {"address": argv[1], "length": length})
        stripped = text.strip()
        try:
            raw = json.loads(stripped[stripped.index("{"):])
            data = bytes.fromhex(raw["hex"])
        except (ValueError, KeyError):
            print(text, file=sys.stderr)
            return 3
        base = int(argv[1], 16)
        for i in range(0, len(data), 16):
            chunk = data[i:i + 16]
            hexpart = " ".join("%02x" % c for c in chunk)
            textpart = "".join(chr(c) if 32 <= c < 127 else "." for c in chunk)
            print("%012x  %-47s  %s" % (base + i, hexpart, textpart))
        return 0

    if op == "at":
        # Resolve the function that contains an address. bn_function_list takes address+length and
        # returns the overlapping function in one call; the binary search is the fallback.
        if len(argv) < 2:
            print("usage: bn_step.py at <address>")
            return 1
        want = int(argv[1], 16)

        text = mcp.call("bn_function_list", {"start": "0x%x" % want, "length": 1, "limit": 3})
        for line in text.splitlines():
            if line.startswith("| 0x"):
                cells = [c.strip() for c in line.strip("|").split("|")]
                print("%s (%s..%s) %s" % (cells[2], cells[4], cells[5], cells[6]))
                return 0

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

    if op == "datavars":
        # data variables in [start, end); both optional (whole view if omitted)
        if len(argv) < 3:
            print("usage: bn_step.py datavars <start> <end> [limit]")
            return 1
        args = {"start": argv[1], "end": argv[2]}
        if len(argv) > 3:
            args["limit"] = int(argv[3])
        return run("bn_data_variable_list", args)

    if op == "dataat":
        if len(argv) < 2:
            print("usage: bn_step.py dataat <address>")
            return 1
        text = mcp.call("bn_data_at", {"address": argv[1]})
        stripped = text.strip()
        try:
            raw = json.loads(stripped[stripped.index("{"):])
        except ValueError:
            print(text, file=sys.stderr)
            return 3
        dv = raw.get("dataVariable") or {}
        print("datavar %s  type=%s  confidence=%s" % (raw.get("address"), dv.get("definition"), dv.get("typeConfidence")))
        if dv.get("formatted"):
            print(dv["formatted"])
        syms = [s.get("name") for s in raw.get("symbols") or []]
        if syms:
            print("symbols: " + ", ".join(syms))
        return 0

    if op not in OPS:
        print(__doc__)
        return 1

    tool, key, navigates, takes_limit = OPS[op]
    args = {}
    if key:
        if len(argv) > 1:
            args[key] = argv[1]
        elif key != "query":
            print(f"usage: bn_step.py {op} <{key}>")
            return 1
    if takes_limit:
        args["limit"] = int(argv[2]) if len(argv) > 2 else 60
    if op == "il" and len(argv) > 2:
        args["level"] = argv[2]

    if navigates and not no_sync:
        sync_gui(argv[1])
        print(f"--- view: {argv[1]} ---", flush=True)

    return run(tool, args)


if __name__ == "__main__":
    raise SystemExit(main(sys.argv[1:]))
