"""Recover and inspect a function body in ONE transaction, from its entry point.

    .\\tools\\annore\\ghidra.ps1 --game 117 py-query tools\\annore\\fn_inspect.py 14242b22f
    .\\tools\\annore\\ghidra.ps1 --game 117 py-query tools\\annore\\fn_inspect.py --tail 40 143cf2430

Why this exists
---------------
The project copies in this workspace were imported without analysis: 0 instructions, every function
body 1 byte.  `recover` disassembles inside a transaction, but PyGhidra opens projects transiently
(`isTransient=True`), so the instruction boundaries are thrown away when the command ends.  A later
`disasm` on a *different* invocation then decodes raw bytes from a made-up start address and can
report instructions that do not exist (documented failures: 0x1406eee40, 0x14242b0a1, 0x143cf24e0).

This script does the whole job in one session: it finds the function that owns the address, decodes
from the function ENTRY (a real instruction boundary, so the following bytes cannot be misaligned)
up to the next function entry, and prints the listing immediately.

Arguments
    <addr>...     one or more addresses (hex, no 0x needed)
    --tail N      print only the last N decoded instructions of each body
    --calls       after the body, list direct call/jump targets as `addr -> target`
    --bytes N     cap the candidate extent at N bytes (hex ok), default 0x4000

Read-only apart from the transient disassembly transaction.
"""
import sys

s = session  # noqa: F821 - injected by py-query

tail = 0
show_calls = False
max_bytes = 0x4000
force_entry = False
end_override = None


def address_value(text):
    return int(text, 16)


addrs = []
i = 0
args = sys.argv[1:]
while i < len(args):
    a = args[i]
    if a == "--tail":
        i += 1
        tail = int(args[i])
    elif a == "--bytes":
        i += 1
        max_bytes = int(args[i], 16) if not args[i].isdigit() else int(args[i])
    elif a == "--calls":
        show_calls = True
    elif a == "--entry":
        # Treat the given address as a function entry even when the function manager has none.
        # Needed where .pdata declares a function that Ghidra merged into its neighbour
        # (Anno1800.exe 0x141c9133f is one such case; cite the .pdata start, not the neighbour).
        force_entry = True
    elif a == "--end":
        i += 1
        end_override = int(args[i], 16)
    else:
        addrs.append(int(a, 16))
    i += 1

if not addrs:
    print("usage: fn_inspect.py [--tail N] [--calls] [--bytes N] [--entry] [--end A] <addr>...")
    raise SystemExit(2)

for value in addrs:
    if force_entry or end_override is not None:
        lo = s.addr(value)
        if end_override is not None:
            hi = s.addr(end_override)
        else:
            func = s.fm.getFunctionAt(lo) or s.create_function_at(lo)
            nxt = s.function_after(func) if func is not None else None
            hi = nxt.getEntryPoint() if nxt is not None else lo.add(max_bytes)
            if hi.compareTo(lo) <= 0 or hi.subtract(lo) > max_bytes:
                hi = lo.add(max_bytes)
        print(f"== 0x{value:x}  forced entry {s.hex(lo)} .. {s.hex(hi)}  ({hi.subtract(lo):#x} bytes)")
        rows = s.disasm(lo, hi, max_instructions=4000)
        if tail and len(rows) > tail:
            print(f"   ... {len(rows) - tail} earlier instructions omitted (--tail {tail}) ...")
            rows = rows[-tail:]
        for address, text, _fname in rows:
            mark = " <== target" if address_value(address) == value else ""
            print(f"   {address}  {text}{mark}")
        continue
    rng = s.function_range(value, max_bytes=max_bytes)
    if rng is None:
        print(f"== 0x{value:x}  NO FUNCTION (not the entry of, or below, any defined function)")
        continue
    func, lo, hi = rng
    span = hi.subtract(lo)
    print(f"== 0x{value:x}  function {s.hex(lo)} .. {s.hex(hi)}  ({span:#x} bytes candidate)")
    print(f"   name={func.getName()}")
    rows = s.disasm(lo, hi, max_instructions=4000)
    if not rows:
        print("   (no instructions decoded - not executable or outside the block)")
        continue
    if tail and len(rows) > tail:
        print(f"   ... {len(rows) - tail} earlier instructions omitted (--tail {tail}) ...")
        rows = rows[-tail:]
    for address, text, _fname in rows:
        mark = " <== target" if address_value(address) == value else ""
        print(f"   {address}  {text}{mark}")
    if show_calls:
        print("   -- direct call/jump targets")
        for address, text, _fname in rows:
            for token in ("CALL ", "JMP "):
                if token in text.upper():
                    print(f"   {address}  {text}")
                    break
