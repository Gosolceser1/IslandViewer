#!/usr/bin/env python3
"""Batch Binary Ninja MCP lookups: one connection, many addresses, compact output.

Why: bn_step.py is one address per process and one MCP round-trip per operation. This reuses one
MCP session for triage over many functions/imports, and falls back from code xrefs to data xrefs so
IAT imports (`CreateThread`, `SetEvent`, ...) resolve instead of returning function_not_found.

    python -I tools/annore/bn_query.py lookup 0x141c41f80 0x141c37c30
    python -I tools/annore/bn_query.py xrefs  0x159a443d8 0x159a44978
    python -I tools/annore/bn_query.py batch --ops info,callers,callees --file addrs.txt
    python -I tools/annore/bn_query.py callargs 0x141c37c30 0x141c3d9f0

`lookup` = info + callers + callees + xrefs for each address. `batch` prints one TSV row per
(address, op, result). `callargs` prints the argument setup before every call to a callee (static
registers only; no emulation).
"""
import os
import re
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from bn_step import BnMcp  # noqa: E402


def rows(text):
    out = []
    for line in text.splitlines():
        if not line.startswith("|"):
            continue
        cells = [c.strip() for c in line.strip("|").split("|")]
        if cells and (cells[0].startswith("0x") or cells[0].startswith("0X")):
            out.append(cells)
    return out


def first_addr(cells):
    for c in cells:
        m = re.search(r"0x[0-9a-fA-F]+", c)
        if m:
            return int(m.group(0), 16)
    return None


class Q:
    def __init__(self):
        self.mcp = BnMcp()
        self.mcp.connect()
        self.fn_cache = {}

    def call(self, tool, args):
        text = self.mcp.call(tool, args)
        if text.strip().startswith("{\"errorCode\"") or '"errorCode"' in text[:200]:
            raise RuntimeError(text[:240])
        return text

    def function_at(self, addr):
        if addr in self.fn_cache:
            return self.fn_cache[addr]
        # bn_function_info is one call and returns the exact range; list is only a fallback.
        try:
            text = self.call("bn_function_info", {"function": "0x%x" % addr})
            name = start = end = None
            for line in text.splitlines():
                if "| Name |" in line:
                    name = line.split("|")[2].strip()
                elif "| Start |" in line:
                    m = re.search(r"0x[0-9a-fA-F]+", line)
                    start = int(m.group(0), 16) if m else None
                elif "| Highest Address |" in line:
                    m = re.search(r"0x[0-9a-fA-F]+", line)
                    end = int(m.group(0), 16) if m else None
            if start is not None and end is not None:
                self.fn_cache[addr] = (name, start, end)
                return self.fn_cache[addr]
        except RuntimeError:
            pass
        text = self.call("bn_function_list", {"start": "0x%x" % addr, "length": 1, "limit": 3})
        for cells in rows(text):
            addrs = [int(m.group(0), 16) for c in cells for m in [re.search(r"0x[0-9a-fA-F]+", c)] if m]
            if len(addrs) >= 2 and addrs[0] <= addr <= addrs[1]:
                name = next((c for c in cells if not c.startswith("0x")), "?")
                self.fn_cache[addr] = (name, addrs[0], addrs[1])
                return self.fn_cache[addr]
        self.fn_cache[addr] = (None, None, None)
        return self.fn_cache[addr]

    def info(self, addr):
        name, start, end = self.function_at(addr)
        if not start:
            return "no function at 0x%x" % addr
        return "0x%x..0x%x  %s" % (start, end, name or "?")

    def callers(self, addr):
        try:
            text = self.call("bn_function_callers", {"function": "0x%x" % addr, "limit": 200})
        except RuntimeError:
            return []
        out = []
        for c in rows(text):
            site = first_addr(c)
            fn = c[-1] if len(c) > 1 else "?"
            out.append("0x%x <- %s" % (site, fn) if site else fn)
        return out

    def callees(self, addr):
        try:
            text = self.call("bn_function_callees", {"function": "0x%x" % addr, "limit": 400})
        except RuntimeError:
            return []
        out = []
        for c in rows(text):
            site = first_addr(c)
            target = c[2] if len(c) > 2 else "?"
            fn = c[3] if len(c) > 3 else ""
            out.append("0x%x -> %s %s" % (site, target, fn) if site else target)
        return out

    def xrefs(self, addr):
        # code refs first; IAT/data imports fall back to data xrefs
        for tool in ("bn_function_xrefs_to", "bn_data_xrefs_to"):
            try:
                text = self.call(tool, {"function": "0x%x" % addr, "limit": 200} if tool.startswith("bn_function") else {"address": "0x%x" % addr, "limit": 200})
            except RuntimeError:
                continue
            out = []
            for c in rows(text):
                site = first_addr(c)
                fn = c[2] if len(c) > 2 else (c[-1] if c else "?")
                out.append("0x%x %s" % (site, fn) if site else fn)
            if out:
                return out
        return []

    def disasm(self, addr, limit=200):
        return self.call("bn_function_disassembly", {"function": "0x%x" % addr, "limit": limit})


def main(argv):
    if not argv:
        print(__doc__)
        return 1
    op = argv[0]
    if op == "batch":
        ops = "info,callers,callees,xrefs"
        addrs = []
        i = 1
        while i < len(argv):
            if argv[i] == "--ops":
                ops = argv[i + 1]
                i += 2
            elif argv[i] == "--file":
                for line in open(argv[i + 1], encoding="utf-8"):
                    line = line.strip().split("\t")[0].split()[0] if line.strip() else ""
                    if line.startswith("0x"):
                        addrs.append(int(line, 16))
                i += 2
            elif argv[i].startswith("0x"):
                addrs.append(int(argv[i], 16))
                i += 1
            else:
                i += 1
        q = Q()
        print("# addr\top\tresult")
        for a in addrs:
            for name in [x for x in ops.split(",") if x]:
                try:
                    if name == "info":
                        value = q.info(a)
                    elif name == "callers":
                        value = " | ".join(q.callers(a))
                    elif name == "callees":
                        value = " | ".join(q.callees(a))
                    elif name == "xrefs":
                        value = " | ".join(q.xrefs(a))
                    elif name == "disasm":
                        value = "\\n".join(q.disasm(a, 80).splitlines()[:20])
                    else:
                        value = "unknown op"
                except Exception as exc:  # noqa: BLE001
                    value = "ERR " + str(exc)[:160]
                print("0x%x\t%s\t%s" % (a, name, value.replace("\n", "\\n")))
        return 0

    if op == "callargs":
        if len(argv) < 3:
            print("usage: bn_query.py callargs <function> <callee>")
            return 1
        q = Q()
        fn = int(argv[1], 16)
        target = int(argv[2], 16)
        text = q.disasm(fn, 4000)
        lines = [ln for ln in text.splitlines() if re.match(r"^0x[0-9a-f]+\s", ln.strip())]
        for i, ln in enumerate(lines):
            if "call" in ln and ("0x%x" % target) in ln or re.search(r"call\s+sub_%x" % target, ln):
                print("--- call at %s ---" % ln.split()[0])
                for prev in lines[max(0, i - 8):i + 1]:
                    print(prev)
        return 0

    addrs = [int(a, 16) for a in argv[1:] if a.startswith("0x")]
    if not addrs:
        print(__doc__)
        return 1
    q = Q()
    for a in addrs:
        print("== 0x%x ==" % a)
        if op == "lookup":
            print("info:", q.info(a))
            print("callers:")
            for x in q.callers(a)[:20]:
                print("  ", x)
            print("callees:")
            for x in q.callees(a)[:30]:
                print("  ", x)
            print("xrefs:")
            for x in q.xrefs(a)[:20]:
                print("  ", x)
        elif op == "xrefs":
            for x in q.xrefs(a):
                print(x)
        elif op == "info":
            print(q.info(a))
        elif op == "callers":
            for x in q.callers(a):
                print(x)
        elif op == "callees":
            for x in q.callees(a):
                print(x)
        elif op == "disasm":
            print(q.disasm(a))
        else:
            print(__doc__)
            return 1
    return 0


if __name__ == "__main__":
    raise SystemExit(main(sys.argv[1:]))
