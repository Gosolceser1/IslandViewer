# py-query (Anno 117, ghproj_117): flow-disassemble + create function (discarded transaction),
# list every instruction of the body; then byte-scan refs to a few string addresses.
import os, sys
from ghidra.app.cmd.disassemble import DisassembleCommand
from ghidra.app.cmd.function import CreateFunctionCmd
from ghidra.program.model.address import AddressSet

OUT = sys.argv[1]
targets = [int(x, 16) for x in sys.argv[2].split(',')]
strs = [int(x, 16) for x in sys.argv[3].split(',')] if len(sys.argv) > 3 else []
prog = program
listing = prog.getListing()
tx = prog.startTransaction("v117 flow (discarded)")
try:
    for t in targets:
        a = s.addr(t)
        DisassembleCommand(a, None, True).applyTo(prog, monitor)
        f = prog.getFunctionManager().getFunctionAt(a)
        if f is None:
            CreateFunctionCmd(a).applyTo(prog, monitor)
            f = prog.getFunctionManager().getFunctionAt(a)
        if f is not None:
            CreateFunctionCmd.fixupFunctionBody(prog, f, monitor)
        body = f.getBody() if f else AddressSet(a, a)
        n = 0
        with open(os.path.join(OUT, f"{t:x}.flow.asm"), 'w', encoding='utf-8') as fh:
            it = listing.getInstructions(body, True)
            while it.hasNext():
                ins = it.next()
                fh.write(f"{ins.getAddress()}\t{ins}\n")
                n += 1
        out(f"{t:#x}\tbody={body.getMinAddress()}..{body.getMaxAddress()}\tranges={body.getNumAddressRanges()}\tinsns={n}")
finally:
    prog.endTransaction(tx, False)
for sa in strs:
    try:
        hits = s.scan_direct_calls(sa) if False else None
    except Exception:
        hits = None
    refs = s.xrefs_to(sa)
    out(f"refs to {sa:#x}: {len(refs)}")
    for r in refs[:20]:
        out(f"   {r}")
