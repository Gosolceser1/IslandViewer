"""Recover + decompile every function in an address block into one grepable file.

py-query script:  ghidra.ps1 --project <p> py-query tools\\annore\\dump_block.py <from> <to> <out.c>

Functions in these projects start as 1-byte stubs, so a plain `corpus range` dump writes empty
bodies. This recovers each function by flow first (ghidra_power._recover_function, in memory only,
nothing saved to the project), then decompiles it. Output: <out.c> with `// ==== 0xADDR name (N
instr, M bytes)` headers, plus <out.c>.index.tsv (addr, name, instructions, bytes, status).
"""
import os
import sys
import time

sys.path.insert(0, os.path.dirname(os.path.abspath(sys.argv[0])))
import ghidra_power as gp  # noqa: E402

args = sys.argv[1:]
frm, to, dest = int(args[0], 16), int(args[1], 16), args[2]
s = session  # noqa: F821 - provided by py-query

entries = []
it = s.fm.getFunctions(s.addr(hex(frm)), True)
while it.hasNext():
    f = it.next()
    off = f.getEntryPoint().getOffset()
    if off >= to:
        break
    entries.append(off)
print(f"block 0x{frm:x}-0x{to:x}: {len(entries)} function(s)")

os.makedirs(os.path.dirname(os.path.abspath(dest)), exist_ok=True)
t0 = time.time()
ok = failed = 0
with open(dest, "w", encoding="utf-8", newline="\n") as fh, \
        open(dest + ".index.tsv", "w", encoding="utf-8", newline="\n") as ix:
    ix.write("addr\tname\tinstructions\tbytes\tstatus\n")
    for i, off in enumerate(entries):
        status = "ok"
        try:
            f, n = gp._recover_function(s, off)
        except Exception as exc:  # recovery is best-effort per function
            f, n, status = None, 0, f"recover failed: {exc}"
        if f is None:
            f = s.fm.getFunctionAt(s.addr(hex(off)))
        name = f.getName() if f is not None else "?"
        nbytes = f.getBody().getNumAddresses() if f is not None else 0
        code = None
        if f is not None:
            try:
                r = s.decompile(hex(off), timeout=90, use_cache=False, refresh=True)
                code = r.get("code")
            except Exception as exc:
                status = f"decompile failed: {exc}"
        if code is None:
            failed += 1
            if status == "ok":
                status = "decompile failed"
            code = f"// {status}"
        else:
            ok += 1
        fh.write(f"// ==== 0x{off:x}  {name}  ({n} instr, {nbytes} bytes)\n{code.rstrip()}\n\n")
        ix.write(f"0x{off:x}\t{name}\t{n}\t{nbytes}\t{status}\n")
        if (i + 1) % 25 == 0:
            fh.flush()
            print(f"  {i + 1}/{len(entries)}  {time.time() - t0:.0f}s")
print(f"DUMPED={ok} FAILED={failed} FILE={dest} ({time.time() - t0:.0f}s)")
