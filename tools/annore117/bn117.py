#!/usr/bin/env python3
"""bn117.py — Anno 117 Binary Ninja MCP helper (standalone, isolated from the 1800 tooling).

    python tools/annore117/bn117.py status
    python tools/annore117/bn117.py views
    python tools/annore117/bn117.py guard
    python tools/annore117/bn117.py use view_3
    python tools/annore117/bn117.py decompile 0x140000000 [lines] [--switch]
    python tools/annore117/bn117.py disasm | xrefs | callers | callees <addr>
    python tools/annore117/bn117.py strings "term" / functions "term"
    python tools/annore117/bn117.py label 0xADDR "label" confirmed|structure "evidence" [--ledger PATH]

Boundary contract (do not cross):
  * This script never writes inside tools/annore/, docs/anno1800/, docs/generated/ or docs/evidence/.
    Its only writable target is its own ledger, default %TEMP%\\anno117\\identified.tsv, or --ledger.
  * Read-only MCP calls only: no analysis mutation, no renames, no comments.
  * The *active view* is shared with other sessions. `decompile`/`disasm`/`xrefs`/... refuse to run when
    the active view is not Anno 117 (guard). `--switch` switches to the 117 view for the call and
    restores the previous view afterwards; `use` switches and leaves it (explicit only).
  * The Anno 1800 analysis DB is recognised by entryPoint 0x159a40020 and is never operated on.

The 117 view is recognised by entryPoint 0x14e28fbe0 (override with --entry). If the DB is re-analysed
and the entry changes, pass --entry or --view explicitly.
"""
import json
import os
import sys
import urllib.error
import urllib.request

BN_MCP = "http://127.0.0.1:24642/mcp"
ENTRY_117 = "0x14e28fbe0"
ENTRY_1800 = "0x159a40020"
DEFAULT_LEDGER = os.path.join(os.environ.get("TEMP", "."), "anno117", "identified.tsv")

OPS = {
    "decompile": ("bn_function_decompile", "function", True),
    "disasm":    ("bn_function_disassembly", "function", True),
    "xrefs":     ("bn_function_xrefs_to", "function", True),
    "callers":   ("bn_function_callers", "function", True),
    "callees":   ("bn_function_callees", "function", True),
    "info":      ("bn_function_info", "function", True),
    "blocks":    ("bn_function_basic_blocks", "function", True),
    "strings":   ("bn_string_list", "query", False),
    "functions": ("bn_function_list", "query", False),
    "symbols":   ("bn_symbol_list", "query", False),
    "data":      ("bn_data_xrefs_to", "address", True),
}


class Mcp:
    def __init__(self, url=BN_MCP):
        self.url, self.session, self.next_id = url, None, 1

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
                               "clientInfo": {"name": "bn117", "version": "1"}}})
        self._post({"jsonrpc": "2.0", "method": "notifications/initialized"})

    def call(self, name, args=None):
        self.next_id += 1
        payload = self._decode(self._post({
            "jsonrpc": "2.0", "id": self.next_id, "method": "tools/call",
            "params": {"name": name, "arguments": args or {}}}))
        if "error" in payload:
            raise RuntimeError(json.dumps(payload["error"])[:300])
        res = payload.get("result", {})
        return "\n".join(x.get("text", "") for x in (res.get("content") or []))

    def set_active(self, view):
        return self.call("bn_binary_view_set_active", {"binaryView": view})

    def triage(self):
        txt = self.call("bn_binary_view_triage")
        return json.loads(txt)


def active_info(mcp):
    t = mcp.triage()
    bv = t.get("binaryView", {})
    return {"view": bv.get("handle"), "entry": (bv.get("entryPoint") or "").lower(),
            "functions": t.get("functionCount"), "symbols": t.get("symbolCount"),
            "raw": t}


def is_117(info, entry):
    return info["entry"] == entry.lower()


def is_1800(info):
    return info["entry"] == ENTRY_1800


def guard(mcp, entry, allow_any=False):
    info = active_info(mcp)
    if is_1800(info):
        print("REFUSING: the active view is the Anno 1800 analysis DB (%s, %s functions)."
              % (info["view"], info["functions"]), file=sys.stderr)
        print("This tool is for Anno 117 only. Switch with: bn117.py use <117 view>  (or pass --switch).",
              file=sys.stderr)
        return 3
    if not is_117(info, entry) and not allow_any:
        print("REFUSING: active view %s (entry %s, %s functions) is not the Anno 117 view (entry %s)."
              % (info["view"], info["entry"], info["functions"], entry), file=sys.stderr)
        print("Run `bn117.py status` to see the views, then `bn117.py use <view>`.", file=sys.stderr)
        return 3
    return 0


def find_view(mcp, entry):
    """Return the handle of the PE view whose entryPoint matches, from the view list table."""
    txt = mcp.call("bn_binary_view_list")
    for line in txt.splitlines():
        if not line.startswith("| view_"):
            continue
        c = [x.strip() for x in line.strip("|").split("|")]
        # columns: binaryView openItem viewType longName created active available recommended
        #          architecture platform addressSize start end entryPoint modified analysisModified
        if len(c) >= 14 and c[2] == "PE" and c[13].lower() == entry.lower():
            return c[0]
    return None


def cmd_status(mcp, entry):
    info = active_info(mcp)
    print("active: %s  entry=%s  functions=%s  symbols=%s"
          % (info["view"], info["entry"], info["functions"], info["symbols"]))
    print("target 117 entry: %s  -> %s" % (entry, "ACTIVE" if is_117(info, entry) else "NOT active"))
    if is_1800(info):
        print("note: active is the Anno 1800 DB; do not decompile here with this tool.")
    v = find_view(mcp, entry)
    if v:
        print("117 view available: %s" % v)
    return 0


def cmd_views(mcp):
    print(mcp.call("bn_binary_view_list"))
    return 0


def cmd_use(mcp, view):
    print(mcp.set_active(view))
    return 0


def with_guard(mcp, entry, switch, fn):
    """Run fn against the 117 view; switch+restore only when explicitly allowed."""
    info = active_info(mcp)
    ok = is_117(info, entry)
    if not ok:
        if not switch:
            rc = guard(mcp, entry)
            return rc
        target = find_view(mcp, entry)
        if not target:
            print("no PE view with entry %s found; run `bn117.py views`" % entry, file=sys.stderr)
            return 3
        prev = info["view"]
        mcp.set_active(target)
        try:
            return fn()
        finally:
            mcp.set_active(prev)
    return fn()


def main(argv):
    url = BN_MCP
    entry = ENTRY_117
    rest = []
    switch = False
    ledger = DEFAULT_LEDGER
    i = 0
    while i < len(argv):
        a = argv[i]
        if a == "--switch":
            switch = True; i += 1; continue
        if a == "--entry" and i + 1 < len(argv):
            entry = argv[i + 1]; i += 2; continue
        if a == "--ledger" and i + 1 < len(argv):
            ledger = argv[i + 1]; i += 2; continue
        if a == "--url" and i + 1 < len(argv):
            url = argv[i + 1]; i += 2; continue
        rest.append(a); i += 1

    if not rest:
        print(__doc__)
        return 1
    op, args = rest[0], rest[1:]

    mcp = Mcp(url)
    try:
        mcp.connect()
    except urllib.error.URLError as exc:
        print("MCP unreachable at %s: %s" % (url, exc), file=sys.stderr)
        return 2

    if op == "views":
        return cmd_views(mcp)
    if op == "status":
        return cmd_status(mcp, entry)
    if op == "use":
        if not args:
            print("usage: bn117.py use <view>", file=sys.stderr); return 1
        return cmd_use(mcp, args[0])
    if op == "guard":
        return guard(mcp, entry, allow_any=("--any" in args))
    if op == "label":
        if len(args) < 4:
            print("usage: bn117.py label 0xADDR \"label\" confirmed|structure \"evidence\"", file=sys.stderr)
            return 1
        addr, label, conf, ev = args[0], args[1], args[2], " ".join(args[3:])
        if conf not in ("confirmed", "structure"):
            print("confidence must be confirmed or structure", file=sys.stderr); return 1
        os.makedirs(os.path.dirname(os.path.abspath(ledger)), exist_ok=True)
        new = not os.path.exists(ledger)
        with open(ledger, "a", encoding="utf-8") as fh:
            if new:
                fh.write("# Anno 117 identified functions (bn117.py)\naddress\tlabel\tconfidence\tevidence\n")
            fh.write("%s\t%s\t%s\t%s\n" % (addr, label, conf, ev))
        print("appended to", ledger)
        return 0

    if op not in OPS:
        print("unknown op %r; see the module docstring" % op, file=sys.stderr)
        return 1

    tool, key, is_addr = OPS[op]
    if not args:
        print("usage: bn117.py %s <%s>" % (op, key), file=sys.stderr)
        return 1
    value = args[0]
    limit = 0
    for a in args[1:]:
        if a.isdigit():
            limit = int(a)
    arguments = {key: value}
    if is_addr and value.startswith("0x") is False:
        print("warning: %r does not look like an address" % value, file=sys.stderr)
    if limit:
        arguments["limit"] = limit

    def run():
        print(mcp.call(tool, arguments))
        return 0

    return with_guard(mcp, entry, switch, run)


if __name__ == "__main__":
    raise SystemExit(main(sys.argv[1:]))
