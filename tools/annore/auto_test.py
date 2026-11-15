"""Bounded auto-analysis test.

Runs Ghidra's AutoAnalysisManager over one address range of the active program and reports what
the chain created (instructions, functions, references). Used to answer one question: does the
project's missing analysis explain the empty xref/callers results, and can a bounded pass fix it?

Usage: ghidra.ps1 --project ghproj_auto py-query tools/annore/auto_test.py <start-hex> <end-hex>
"""

import sys

from ghidra.app.plugin.core.analysis import AutoAnalysisManager
from ghidra.program.model.address import AddressSet
from ghidra.util.task import TaskMonitor

prog = globals().get("currentProgram")
if prog is None:
    prog = globals().get("program")
if prog is None:
    prog = s.program  # ghidra_cli.py injects the session as `s`

start_hex = int(sys.argv[1], 16) if len(sys.argv) > 1 else 0x141C00000
end_hex = int(sys.argv[2], 16) if len(sys.argv) > 2 else 0x141C10000

space = prog.getAddressFactory().getDefaultAddressSpace()
start = space.getAddress(start_hex)
end = space.getAddress(end_hex)

fm = prog.getFunctionManager()
listing = prog.getListing()
refmgr = prog.getReferenceManager()


def counts():
    refs = 0
    it = refmgr.getReferenceIterator(start)
    while it.hasNext() and refs < 10_000_000:
        it.next()
        refs += 1
    return listing.getNumInstructions(), fm.getFunctionCount(), refs


bi, bf, br = counts()
print("BEFORE instructions=%d functions=%d refs_from_range=%d" % (bi, bf, br))

mgr = AutoAnalysisManager.getAnalysisManager(prog)
mgr.startAnalysis(prog, AddressSet(start, end), TaskMonitor.DUMMY)

ai, af, ar = counts()
print("AFTER  instructions=%d functions=%d refs_from_range=%d" % (ai, af, ar))
print("DELTA  instructions=%+d functions=%+d refs=%+d" % (ai - bi, af - bf, ar - br))

func = fm.getFunctionContaining(space.getAddress(0x141C42170))
print("function at 0x141c42170: %s" % (func.getName() if func else "NONE"))
if func:
    callers = []
    it = refmgr.getReferencesTo(func.getEntryPoint())
    while it.hasNext():
        callers.append(it.next().getFromAddress().toString())
    print("callers of 0x141c42170: %d %s" % (len(callers), callers[:5]))
