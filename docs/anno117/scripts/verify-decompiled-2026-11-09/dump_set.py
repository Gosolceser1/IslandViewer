# py-query (either game): flow-disassemble, rebuild body, decompile; all inside ONE discarded transaction.
# argv: OUTDIR addr,addr,...   Writes <addr>.flow.asm and <addr>.gc (Ghidra C) per address.
import os, sys
from ghidra.app.cmd.disassemble import DisassembleCommand
from ghidra.app.cmd.function import CreateFunctionCmd

OUT = sys.argv[1]
targets = [int(x, 16) for x in sys.argv[2].split(',') if x]
os.makedirs(OUT, exist_ok=True)
prog = program
listing = prog.getListing()
fm = prog.getFunctionManager()
tx = prog.startTransaction("dump_set (discarded)")
try:
    for t in targets:
        a = s.addr(t)
        DisassembleCommand(a, None, True).applyTo(prog, monitor)
        f = fm.getFunctionAt(a)
        if f is None:
            CreateFunctionCmd(a).applyTo(prog, monitor)
            f = fm.getFunctionAt(a)
        if f is not None:
            CreateFunctionCmd.fixupFunctionBody(prog, f, monitor)
    for t in targets:
        a = s.addr(t)
        f = fm.getFunctionAt(a)
        body = f.getBody() if f else None
        n = 0
        calls = []
        with open(os.path.join(OUT, f"{t:x}.flow.asm"), 'w', encoding='utf-8') as fh:
            if body is not None:
                it = listing.getInstructions(body, True)
                while it.hasNext():
                    ins = it.next()
                    fh.write(f"{ins.getAddress()}\t{ins}\n")
                    n += 1
        r = s.decompile(t, timeout=180, refresh=True, use_cache=False)
        with open(os.path.join(OUT, f"{t:x}.gc"), 'w', encoding='utf-8') as fh:
            fh.write(r.get('code') or r.get('error') or '')
        out(f"{t:#x}\tbody={r.get('body')}\tinsns={n}\tclines={(r.get('code') or '').count(chr(10))}\terr={r.get('error')}")
finally:
    prog.endTransaction(tx, False)
