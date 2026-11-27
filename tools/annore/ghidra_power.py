"""ghidra_power.py - deeper Ghidra commands for ghidra.ps1, each aimed at a wall hit in practice.

    recover  <addr...>             disassemble by flow + rebuild the function body, then list what the
                                   body references (calls, data, strings). Fixes 1-byte stub bodies,
                                   which have no references because nothing was ever disassembled.
    refs     <addr...>             every reference to an address in one pass: Ghidra's reference
                                   table, rel32/RIP/imm encodings, and 8-byte pointer slots in EVERY
                                   section (vtables live in executable .xtext here). Entries inside
                                   the PE exception directory (.pdata) are flagged, never counted.
    callargs <addr> [callee]       per call site: the decompiler's P-code arguments (traced back
                                   through COPY/CAST/INT_ADD/LOAD to constants and [reg+off] loads)
                                   AND the last raw writes to RCX/RDX/R8/R9/XMM0-3 before the call,
                                   because a callee with an unknown prototype gets no P-code inputs
                                   (that is how powf's arguments disappeared from the C view).
    stores   <addr>                every memory store in the function as `[base + off] <- value`,
                                   from P-code (the field map of a packer, automatically).
    emu      <addr> [reg=val...]   run the function in Ghidra's P-code emulator and print RAX/XMM0
                                   (float) on return. reg=val takes ints (0x..) or floats (1.5f);
                                   XMMn=float sets the low lane. --max N bounds the steps.
    fsearch  <value> [tol]         aligned float32/float64 hits in initialized memory.

All of them run inside the one PyGhidra session (ghidra_session.open_session). Listing changes made
by `recover` live in that session only: the project is opened transient (PyGhidra default), so
nothing is written back to the .gpr/.rep.
"""

from __future__ import annotations

import struct

import ghidra_session as gs

ARG_REGS_INT = ["RCX", "RDX", "R8", "R9"]
ARG_REGS_FLT = ["XMM0", "XMM1", "XMM2", "XMM3"]
SENTINEL = 0xDEAD0000


def _out(*a):
    print(*a)


def _err(*a):
    import sys
    print(*a, file=sys.stderr)


# --------------------------------------------------------------------------- helpers
def _recover_function(s, value):
    """Disassemble the candidate extent by flow, then rebuild the body. Returns (func, n_instr)."""
    from ghidra.app.cmd.disassemble import DisassembleCommand
    from ghidra.app.cmd.function import CreateFunctionCmd
    from ghidra.program.model.address import AddressSet

    rng = s.function_range(value)
    if rng is None:
        f = s.create_function_at(value)
        if f is None:
            return None, 0
        rng = s.function_range(value)
    f, lo, hi = rng
    tx = s.program.startTransaction("ghidra_power: recover")
    try:
        cmd = DisassembleCommand(lo, AddressSet(lo, hi.subtract(1)), True)
        cmd.enableCodeAnalysis(False)
        cmd.applyTo(s.program, s.monitor)
        CreateFunctionCmd.fixupFunctionBody(s.program, f, s.monitor)
    finally:
        s.program.endTransaction(tx, True)
    n = 0
    it = s.listing.getInstructions(f.getBody(), True)
    while it.hasNext():
        it.next()
        n += 1
    return f, n


def _string_at(s, addr, limit=80):
    try:
        raw = s.bytes_at(addr, limit)
    except Exception:
        return None
    end = raw.find(b"\0")
    txt = raw[: end if end >= 0 else limit]
    if len(txt) >= 4 and all(0x20 <= b < 0x7F for b in txt):
        return txt.decode("ascii")
    return None


def _ghidra_refs_to(s, a):
    out = []
    it = s.rm.getReferencesTo(a)
    while it.hasNext():
        r = it.next()
        out.append((r.getFromAddress().getOffset(), str(r.getReferenceType())))
    return out


def _qword_slots(s, target, limit):
    """8-byte little-endian pointers to `target` anywhere in initialized memory (Ghidra findBytes)."""
    import jpype
    pat = jpype.JArray(jpype.JByte)([b - 256 if b > 127 else b for b in struct.pack("<Q", target)])
    hits = []
    start = s.mem.getMinAddress()
    while start is not None and len(hits) < limit:
        h = s.mem.findBytes(start, pat, None, True, s.monitor)
        if h is None:
            break
        hits.append(h.getOffset())
        start = h.add(1)
    return hits


def _describe(s, vn, depth=0):
    """A readable expression for a P-code varnode, tracing COPY/CAST/arith/LOAD a few levels."""
    from ghidra.program.model.pcode import PcodeOp
    if vn is None:
        return "?"
    if vn.isConstant():
        v = vn.getOffset()
        if vn.getSize() == 4:
            f = struct.unpack("<f", struct.pack("<I", v & 0xFFFFFFFF))[0]
            if 1e-6 < abs(f) < 1e9:
                return f"0x{v:x}({f:g}f)"
        return hex(v)
    if vn.isAddress():
        a = vn.getAddress()
        try:
            raw = s.bytes_at(a, vn.getSize())
            if vn.getSize() == 4:
                return f"[{s.hex(a)}]={struct.unpack('<f', raw)[0]:g}f"
            if vn.getSize() == 8:
                return f"[{s.hex(a)}]=0x{struct.unpack('<Q', raw)[0]:x}"
        except Exception:
            pass
        return f"[{s.hex(a)}]"
    if vn.isRegister():
        reg = s.program.getRegister(vn.getAddress(), vn.getSize())
        name = reg.getName() if reg else "reg"
        if depth > 5:
            return name
    hv = vn.getHigh() if hasattr(vn, "getHigh") else None
    d = vn.getDef() if hasattr(vn, "getDef") else None
    if d is None or depth > 5:
        if vn.isRegister():
            reg = s.program.getRegister(vn.getAddress(), vn.getSize())
            return reg.getName() if reg else "reg"
        return hv.getName() if hv is not None and hv.getName() else "v"
    op = d.getOpcode()
    P = lambda *names: {getattr(PcodeOp, n) for n in names if hasattr(PcodeOp, n)}  # noqa: E731
    ins = [d.getInput(i) for i in range(d.getNumInputs())]
    sub = lambda i: _describe(s, ins[i], depth + 1)  # noqa: E731
    if op in P("COPY", "CAST", "INT_ZEXT", "INT_SEXT", "FLOAT_FLOAT2FLOAT", "FLOAT_INT2FLOAT", "SUBPIECE"):
        return sub(0)
    if op == PcodeOp.LOAD:
        return f"*({sub(1)})"
    if op in P("INT_ADD", "PTRSUB"):
        return f"({sub(0)} + {sub(1)})"
    if op == PcodeOp.PTRADD:
        return f"({sub(0)} + {sub(1)}*{sub(2)})"
    if op == PcodeOp.INT_SUB:
        return f"({sub(0)} - {sub(1)})"
    if op in P("FLOAT_MULT", "INT_MULT"):
        return f"({sub(0)} * {sub(1)})"
    if op == PcodeOp.FLOAT_ADD:
        return f"({sub(0)} +f {sub(1)})"
    if op == PcodeOp.FLOAT_SUB:
        return f"({sub(0)} -f {sub(1)})"
    if op == PcodeOp.FLOAT_DIV:
        return f"({sub(0)} /f {sub(1)})"
    if op == PcodeOp.CALL:
        return f"call({sub(0)})"
    if op == PcodeOp.MULTIEQUAL:
        return "phi(" + ", ".join(sub(i) for i in range(len(ins))[:3]) + ")"
    return f"{d.getMnemonic()}(" + ", ".join(sub(i) for i in range(min(len(ins), 3))) + ")"


def _high_function(s, f, timeout=120):
    from ghidra.app.decompiler import DecompInterface, DecompileOptions
    ifc = DecompInterface()
    opts = DecompileOptions()
    opts.setEliminateUnreachable(False)
    ifc.setOptions(opts)
    ifc.toggleSyntaxTree(True)
    ifc.openProgram(s.program)
    try:
        res = ifc.decompileFunction(f, timeout, s.monitor)
        if res is None or not res.decompileCompleted():
            return None
        return res.getHighFunction()
    finally:
        ifc.dispose()


def _call_target(s, op):
    t = op.getInput(0)
    if t is not None and t.isAddress():
        a = t.getAddress()
        g = s.fm.getFunctionAt(a)
        return s.hex(a), (g.getName() if g else "")
    return "indirect", ""


def _raw_arg_writes(s, call_ins, back=16):
    """Last write to each ABI argument register before a CALL, within `back` instructions."""
    wanted = set(ARG_REGS_INT + ARG_REGS_FLT)
    found = {}
    ins = call_ins.getPrevious()
    steps = 0
    while ins is not None and steps < back and len(found) < len(wanted):
        if ins.getFlowType().isCall():
            break
        for obj in ins.getResultObjects():
            name = str(obj)
            for r in wanted:
                if name == r or name.startswith(r + "_") or (r.startswith("XMM") and name.startswith(r)):
                    if r not in found:
                        found[r] = f"{s.hex(ins.getAddress())}: {ins}"
        ins = ins.getPrevious()
        steps += 1
    return found


# --------------------------------------------------------------------------- commands
def cmd_recover(argv):
    if not argv:
        _err("usage: recover <addr...>")
        return 2
    with gs.open_session() as s:
        for a in argv:
            f, n = _recover_function(s, a)
            if f is None:
                _out(f"== {a}: no function")
                continue
            body = f.getBody()
            _out(f"== {s.hex(f.getEntryPoint())} {f.getName()}  body {s.hex(body.getMinAddress())}..{s.hex(body.getMaxAddress())}  {n} instruction(s)")
            seen = set()
            it = s.listing.getInstructions(body, True)
            while it.hasNext():
                ins = it.next()
                targets = {}
                for r in ins.getReferencesFrom():
                    targets.setdefault(r.getToAddress().getOffset(), str(r.getReferenceType()))
                # With analysis off no operand references exist. Every RIP-relative LEA/MOV/CALL
                # target appears as a constant in the instruction's P-code; keep the ones that land
                # in initialized memory.
                for op in ins.getPcode():
                    for k in range(op.getNumInputs()):
                        vn = op.getInput(k)
                        if vn is None or not vn.isConstant() or vn.getSize() < 8:
                            continue
                        try:
                            ca = s.addr(hex(vn.getOffset()))
                        except Exception:
                            continue
                        if s.mem.contains(ca) and ca.getOffset() >= 0x140000000:
                            targets.setdefault(ca.getOffset(), ins.getMnemonicString())
                for off, rtype in targets.items():
                    to = s.addr(hex(off))
                    key = (off, rtype)
                    if key in seen or not to.isMemoryAddress():
                        continue
                    seen.add(key)
                    g = s.fm.getFunctionAt(to)
                    label = g.getName() if g else (_string_at(s, to) or "")
                    if label and not g:
                        label = f'"{label}"'
                    _out(f"  {s.hex(ins.getAddress())}  {rtype:<20} -> {s.hex(to)}  {label}")
    return 0


def cmd_refs(argv):
    if not argv:
        _err("usage: refs <addr...>")
        return 2
    with gs.open_session() as s:
        pe = s.pe
        for a in argv:
            target = s.addr(a).getOffset()
            _out(f"== refs to {target:#x}")
            rows = []
            for frm, kind in _ghidra_refs_to(s, s.addr(a)):
                rows.append((frm, f"ghidra {kind}"))
            for site, kind in pe.scan_refs(target, limit=500):
                rows.append((site, kind))
            for slot in _qword_slots(s, target, 200):
                blk = s.mem.getBlock(s.addr(hex(slot)))
                rows.append((slot, f"qword slot in {blk.getName() if blk else '?'}"))
            merged = {}
            for site, kind in rows:
                merged.setdefault(site, []).append(kind)
            real = 0
            for site in sorted(merged):
                kind = " + ".join(dict.fromkeys(merged[site]))
                pdata = pe.in_pdata(site)
                f = s.fm.getFunctionContaining(s.addr(hex(site)))
                tag = "  [.pdata - exception table, not a reference]" if pdata else ""
                if not pdata:
                    real += 1
                _out(f"  {site:#x}  {kind:<24} {(f.getName() if f else '-'):<24}{tag}")
            _out(f"  {real} reference(s) outside .pdata")
    return 0


def cmd_callargs(argv):
    if not argv:
        _err("usage: callargs <func> [callee]")
        return 2
    with gs.open_session() as s:
        f, _ = _recover_function(s, argv[0])
        if f is None:
            _out("no function")
            return 2
        want = s.addr(argv[1]).getOffset() if len(argv) > 1 else None
        hf = _high_function(s, f)
        high = {}
        if hf is not None:
            from ghidra.program.model.pcode import PcodeOp
            ops = hf.getPcodeOps()
            while ops.hasNext():
                op = ops.next()
                if op.getOpcode() not in (PcodeOp.CALL, PcodeOp.CALLIND):
                    continue
                site = op.getSeqnum().getTarget().getOffset()
                high[site] = [_describe(s, op.getInput(i)) for i in range(1, op.getNumInputs())]
        it = s.listing.getInstructions(f.getBody(), True)
        n = 0
        while it.hasNext():
            ins = it.next()
            if not ins.getFlowType().isCall():
                continue
            refs = [r.getToAddress() for r in ins.getReferencesFrom() if r.getReferenceType().isCall()]
            tgt = refs[0] if refs else None
            if want is not None and (tgt is None or tgt.getOffset() != want):
                continue
            g = s.fm.getFunctionAt(tgt) if tgt else None
            n += 1
            _out(f"{s.hex(ins.getAddress())}  {ins}   -> {g.getName() if g else (s.hex(tgt) if tgt else 'indirect')}")
            site = ins.getAddress().getOffset()
            if high.get(site):
                _out("    pcode args: " + ", ".join(high[site]))
            for reg, w in sorted(_raw_arg_writes(s, ins).items()):
                _out(f"    {reg:<5} <- {w}")
        _out(f"{n} call site(s)")
    return 0


def cmd_stores(argv):
    if not argv:
        _err("usage: stores <func>")
        return 2
    with gs.open_session() as s:
        from ghidra.program.model.pcode import PcodeOp
        f, _ = _recover_function(s, argv[0])
        hf = _high_function(s, f) if f else None
        if hf is None:
            _out("decompile failed")
            return 2
        rows = []
        ops = hf.getPcodeOps()
        while ops.hasNext():
            op = ops.next()
            if op.getOpcode() != PcodeOp.STORE:
                continue
            site = op.getSeqnum().getTarget()
            rows.append((site.getOffset(), _describe(s, op.getInput(1)), _describe(s, op.getInput(2))))
        for site, dst, val in sorted(rows):
            _out(f"{site:#x}  [{dst}] <- {val}")
        _out(f"{len(rows)} store(s) in {f.getName()}")
    return 0


def _parse_val(text):
    t = text.strip().lower()
    if t.endswith("f"):
        return ("f", float(t[:-1]))
    if "." in t or "e" in t and not t.startswith("0x"):
        return ("f", float(t))
    return ("i", int(t, 0))


def cmd_emu(argv):
    if not argv:
        _err("usage: emu <func> [REG=val ...] [--max N]")
        return 2
    max_steps = 200000
    args = []
    i = 1
    while i < len(argv):
        if argv[i] == "--max":
            max_steps = int(argv[i + 1])
            i += 2
            continue
        args.append(argv[i])
        i += 1
    with gs.open_session() as s:
        from ghidra.app.emulator import EmulatorHelper
        from java.math import BigInteger
        f, _ = _recover_function(s, argv[0])
        if f is None:
            _out("no function")
            return 2
        emu = EmulatorHelper(s.program)
        try:
            entry = f.getEntryPoint()
            stack = 0x2FFF0000
            emu.writeRegister("RSP", BigInteger.valueOf(stack))
            emu.writeMemory(s.addr(hex(stack)), struct.pack("<Q", SENTINEL))
            emu.writeRegister(emu.getPCRegister(), BigInteger.valueOf(entry.getOffset()))
            for a in args:
                reg, val = a.split("=", 1)
                kind, v = _parse_val(val)
                reg = reg.upper()
                if kind == "f":
                    bits = struct.unpack("<I", struct.pack("<f", v))[0]
                    emu.writeRegister(reg if not reg.startswith("XMM") else reg + "_Da", BigInteger.valueOf(bits))
                else:
                    emu.writeRegister(reg, BigInteger.valueOf(v))
            emu.setBreakpoint(s.addr(hex(SENTINEL)))
            steps = 0
            while steps < max_steps:
                pc = emu.getExecutionAddress().getOffset()
                if pc == SENTINEL:
                    break
                if not emu.step(s.monitor):
                    _out(f"stopped at {pc:#x}: {emu.getLastError()}")
                    break
                steps += 1
            rax = emu.readRegister("RAX").longValue()
            xmm0 = emu.readRegister("XMM0_Da").longValue() & 0xFFFFFFFF
            _out(f"returned after {steps} step(s), pc={emu.getExecutionAddress()}")
            _out(f"  RAX  = {rax:#x} ({rax})")
            _out(f"  XMM0 = {struct.unpack('<f', struct.pack('<I', xmm0))[0]:g}f (bits {xmm0:#010x})")
        finally:
            emu.dispose()
    return 0


#: Memory-safety bound for every raw block read. A 2026-11-07 run that copied whole blocks with
#: np.array(java_byte_array) (JPype converts element by element, one Python object per byte) drove
#: python.exe to 88 GB of virtual memory and took the machine down. Reads are now fixed-size chunks
#: through one reused Java buffer, exposed via the buffer protocol (no per-element objects).
CHUNK = 16 << 20
OVERLAP = 256


def _iter_block_chunks(s, blk, chunk=CHUNK, overlap=OVERLAP):
    """Yield (absolute_offset, bytes) for an initialized block, `chunk` bytes at a time.

    Consecutive chunks overlap by `overlap` bytes so a match straddling a boundary is still seen;
    callers drop hits that start inside the overlap of the previous chunk.
    """
    import jpype
    size = int(blk.getSize())
    start = blk.getStart()
    jb = jpype.JArray(jpype.JByte)(min(chunk, size))
    pos = 0
    while pos < size:
        n = min(chunk, size - pos)
        got = blk.getBytes(start.add(pos), jb, 0, n)
        data = bytes(memoryview(jb))[:got]
        yield start.getOffset() + pos, data, pos
        if pos + n >= size:
            break
        pos += n - overlap


def cmd_fsearch(argv):
    if not argv:
        _err("usage: fsearch <value> [tol]")
        return 2
    import numpy as np
    value = float(argv[0])
    tol = float(argv[1]) if len(argv) > 1 else max(abs(value) * 1e-6, 1e-7)
    with gs.open_session() as s:
        n = 0
        seen = set()
        for blk in s.mem.getBlocks():
            if not blk.isInitialized():
                continue
            for base, data, _ in _iter_block_chunks(s, blk):
                raw = np.frombuffer(data, dtype=np.uint8)
                for dt, width in (("<f4", 4), ("<f8", 8)):
                    # aligned only: start the view on the first absolute multiple of `width`
                    lead = (-base) % width
                    usable = (len(raw) - lead) // width * width
                    if usable <= 0:
                        continue
                    arr = raw[lead:lead + usable].view(dt)
                    with np.errstate(invalid="ignore", over="ignore"):
                        idx = np.nonzero(np.abs(arr - value) <= tol)[0]
                    for k in idx[:40]:
                        addr = base + lead + int(k) * width
                        if (addr, width) in seen:
                            continue
                        seen.add((addr, width))
                        fn = s.fm.getFunctionContaining(s.addr(hex(addr)))
                        _out(f"  {'f32' if width == 4 else 'f64'} {addr:#x} [{blk.getName()}] = {arr[k]:.9g}  {fn.getName() if fn else ''}")
                        n += 1
        _out(f"{n} aligned hit(s) for {value} +- {tol}")
    return 0


def inventory_dir(program_name: str) -> str:
    """The inventory directory for this program: `inventory` for Anno 1800, `inventory-117` for 117.

    Keeping one directory per game means a 117 scan never overwrites the 1800 inventory the other
    tools grep (`ghidra.ps1 find`, `inventory_view.py`). ANNO_GAME (set by `--game`) decides;
    the program name is the fallback when the module is used without the wrapper.
    """
    import os

    game = gs.game() if hasattr(gs, "game") else ""
    if not game:
        game = "117" if "117" in (program_name or "") else "1800"
    return os.path.join(gs.project_root(), "inventory-117" if game == "117" else "inventory")


def cmd_inventory(argv):
    """Write a directory that maps the whole executable for every agent (see summary.md inside)."""
    import os
    import re
    import time
    import jpype
    import numpy as np
    dest = argv[0] if argv else None
    skip_strings = {".text", ".text1"}
    t0 = time.time()
    with gs.open_session() as s:
        prog = s.program
        if dest is None:
            dest = inventory_dir(prog.getName())
        os.makedirs(dest, exist_ok=True)
        base = prog.getImageBase().getOffset()
        counts = {}

        # sections
        with open(os.path.join(dest, "sections.tsv"), "w", encoding="utf-8", newline="\n") as fh:
            fh.write("name\tstart\tend\tsize\tperm\tinitialized\n")
            for blk in s.mem.getBlocks():
                perm = ("r" if blk.isRead() else "-") + ("w" if blk.isWrite() else "-") + ("x" if blk.isExecute() else "-")
                fh.write(f"{blk.getName()}\t{s.hex(blk.getStart())}\t{s.hex(blk.getEnd())}\t{blk.getSize()}\t{perm}\t{blk.isInitialized()}\n")
                counts["sections"] = counts.get("sections", 0) + 1

        # PE data directories, read from the image header
        hdr = s.bytes_at(hex(base), 0x400)
        lfanew = struct.unpack_from("<I", hdr, 0x3C)[0]
        opt = lfanew + 0x18
        magic = struct.unpack_from("<H", hdr, opt)[0]
        dd_off = opt + (0x70 if magic == 0x20B else 0x60)
        entry_rva = struct.unpack_from("<I", hdr, opt + 0x10)[0]
        names = ["export", "import", "resource", "exception (.pdata)", "security", "basereloc", "debug",
                 "architecture", "globalptr", "tls", "load_config", "bound_import", "iat",
                 "delay_import", "clr", "reserved"]
        with open(os.path.join(dest, "datadirs.tsv"), "w", encoding="utf-8", newline="\n") as fh:
            fh.write("index\tname\tva_start\tva_end\tsize\n")
            for i, nm in enumerate(names):
                rva, size = struct.unpack_from("<II", hdr, dd_off + 8 * i)
                if rva:
                    fh.write(f"{i}\t{nm}\t{base + rva:#x}\t{base + rva + size:#x}\t{size}\n")

        # imports
        st = prog.getSymbolTable()
        with open(os.path.join(dest, "imports.tsv"), "w", encoding="utf-8", newline="\n") as fh:
            fh.write("library\tfunction\tiat_slots\n")
            it = st.getExternalSymbols()
            n = 0
            while it.hasNext():
                sym = it.next()
                lib = sym.getParentNamespace().getName()
                slots = []
                rit = s.rm.getReferencesTo(sym.getAddress())
                while rit.hasNext():
                    slots.append(s.hex(rit.next().getFromAddress()))
                fh.write(f"{lib}\t{sym.getName()}\t{','.join(slots[:4])}\n")
                n += 1
            counts["imports"] = n

        # functions
        default = re.compile(r"^(FUN|thunk_FUN|LAB|SUB)_[0-9a-fA-F]+$")
        nf = nstub = nnamed = 0
        with open(os.path.join(dest, "functions.tsv"), "w", encoding="utf-8", newline="\n") as ff, \
                open(os.path.join(dest, "named.tsv"), "w", encoding="utf-8", newline="\n") as fn:
            ff.write("entry\tname\tbody_bytes\tstub\tsection\n")
            fn.write("entry\tname\tsection\n")
            fit = s.fm.getFunctions(True)
            while fit.hasNext():
                f = fit.next()
                e = f.getEntryPoint()
                size = f.getBody().getNumAddresses()
                stub = size <= 1
                blk = s.mem.getBlock(e)
                sec = blk.getName() if blk else "?"
                ff.write(f"{s.hex(e)}\t{f.getName()}\t{size}\t{int(stub)}\t{sec}\n")
                nf += 1
                nstub += stub
                if not default.match(f.getName()):
                    fn.write(f"{s.hex(e)}\t{f.getName()}\t{sec}\n")
                    nnamed += 1
        counts.update(functions=nf, stub_functions=nstub, named_functions=nnamed)

        # strings: raw byte scan (defined strings are only what analysis typed)
        ascii_rx = re.compile(rb"[\x20-\x7e]{5,}(?=\x00)")
        utf16_rx = re.compile(rb"(?:[\x20-\x7e]\x00){5,}(?=\x00\x00)")
        ns = 0
        scanned = []
        with open(os.path.join(dest, "strings.tsv"), "w", encoding="utf-8", newline="\n") as fh:
            fh.write("address\tencoding\tsection\ttext\n")
            for blk in s.mem.getBlocks():
                if not blk.isInitialized() or blk.getName() in skip_strings:
                    continue
                scanned.append(blk.getName())
                emitted = set()
                for b0, raw, rel in _iter_block_chunks(s, blk):
                    for rx, enc in ((ascii_rx, "ascii"), (utf16_rx, "utf16")):
                        for m in rx.finditer(raw):
                            addr = b0 + m.start()
                            if addr in emitted or (enc == "utf16" and addr % 2):
                                continue
                            emitted.add(addr)
                            txt = m.group().decode("ascii" if enc == "ascii" else "utf-16-le").replace("\t", "\\t")
                            fh.write(f"{addr:#x}\t{enc}\t{blk.getName()}\t{txt}\n")
                            ns += 1
        counts["strings"] = ns

        with open(os.path.join(dest, "summary.md"), "w", encoding="utf-8", newline="\n") as fh:
            fh.write(f"# Executable inventory: {prog.getName()}\n\n")
            fh.write(f"Generated {time.strftime('%Y-%m-%d %H:%M')} by `ghidra.ps1 inventory` from project "
                     f"`{s.project}` in {time.time() - t0:.0f} s. Regenerate after the project changes.\n\n")
            fh.write(f"* image base `{base:#x}`, entry `{base + entry_rva:#x}`, PE magic `{magic:#x}`\n")
            for k, v in counts.items():
                fh.write(f"* {k}: {v:,}\n")
            fh.write(f"\nStrings scanned in: {', '.join(scanned)}. Skipped (pure code): {', '.join(sorted(skip_strings))}.\n\n")
            fh.write("""## Files

| file | use |
|---|---|
| `sections.tsv` | which block an address is in, and whether it is code (`x`) |
| `datadirs.tsv` | PE directories. A hit inside `exception (.pdata)` is unwind data, never a reference |
| `imports.tsv` | DLL functions and their IAT slots (`call [iat]` sites name the API) |
| `functions.tsv` | every function; `stub=1` means a 1-byte body (never disassembled, so it has no xrefs): run `ghidra.ps1 recover <entry>` |
| `named.tsv` | functions with real names (log-string `namescan` names, imports); grep this first |
| `strings.tsv` | every ASCII/UTF-16 string by raw scan, including the ones Ghidra never defined; find a key here, then `ghidra.ps1 refs <address>` |

Workflow: grep `strings.tsv` / `named.tsv`, then `refs <addr>`, `recover <func>`, `callargs` / `stores` / `emu`.
""")
    _out(f"inventory written to {dest}")
    try:  # tree.txt + explorer.html from the TSVs just written
        import importlib.util
        spec = importlib.util.spec_from_file_location(
            "inventory_view", os.path.join(os.path.dirname(os.path.abspath(__file__)), "inventory_view.py"))
        inventory_view = importlib.util.module_from_spec(spec)
        spec.loader.exec_module(inventory_view)
        model, strings, named, imports, _ = inventory_view.build_model(dest)
        inventory_view.write_tree(model, os.path.join(dest, "tree.txt"))
        inventory_view.write_html(model, strings, named, imports, os.path.join(dest, "explorer.html"))
        _out("  tree.txt and explorer.html rebuilt")
    except Exception as exc:
        _out(f"  view build failed: {exc} (run: python inventory_view.py build)")
    for k, v in counts.items():
        _out(f"  {k}: {v:,}")
    return 0


# --------------------------------------------------------------------------- REA-inspired additions
def _parse_pattern(text):
    """'48 8B ?? 05' -> (bytes, mask). `??` (or `?`) is a wildcard byte."""
    vals, mask = [], []
    for tok in text.replace(",", " ").split():
        if tok in ("?", "??"):
            vals.append(0)
            mask.append(0)
        else:
            vals.append(int(tok, 16))
            mask.append(0xFF)
    if not vals or all(m == 0 for m in mask):
        raise ValueError("pattern needs at least one fixed byte")
    return bytes(vals), bytes(mask)


def cmd_searchbytes(argv):
    """Byte-pattern search with ?? wildcards over initialized memory (Ghidra Memory.findBytes)."""
    if not argv:
        _err('usage: searchbytes "48 8B ?? 05" [--start A] [--end A] [--limit N]')
        return 2
    import jpype
    pat_text, start, end, limit = argv[0], None, None, 100
    i = 1
    while i < len(argv):
        if argv[i] in ("--start", "--end", "--limit") and i + 1 < len(argv):
            if argv[i] == "--start":
                start = argv[i + 1]
            elif argv[i] == "--end":
                end = argv[i + 1]
            else:
                limit = int(argv[i + 1])
            i += 2
        else:
            i += 1
    vals, mask = _parse_pattern(pat_text)
    with gs.open_session() as s:
        jv = jpype.JArray(jpype.JByte)([b - 256 if b > 127 else b for b in vals])
        jm = jpype.JArray(jpype.JByte)([b - 256 if b > 127 else b for b in mask])
        lo = s.addr(start) if start else s.mem.getMinAddress()
        hi = s.addr(end) if end else s.mem.getMaxAddress()
        n = 0
        cur = lo
        while cur is not None and n < limit:
            h = s.mem.findBytes(cur, hi, jv, jm, True, s.monitor)
            if h is None:
                break
            blk = s.mem.getBlock(h)
            f = s.fm.getFunctionContaining(h)
            pdata = s.pe.in_pdata(h.getOffset())
            _out(f"  {s.hex(h)}  [{blk.getName() if blk else '?'}]  {f.getName() if f else '-'}{'  (.pdata)' if pdata else ''}")
            n += 1
            cur = h.add(1)
        _out(f"{n} hit(s){' (limit reached; use --start to continue from the last hit)' if n >= limit else ''}")
    return 0


def _call_edges_out(s, f):
    """Direct call targets of a recovered function body (function entry offsets)."""
    out = []
    it = s.listing.getInstructions(f.getBody(), True)
    while it.hasNext():
        ins = it.next()
        if not ins.getFlowType().isCall():
            continue
        for r in ins.getReferencesFrom():
            if r.getReferenceType().isCall():
                out.append((ins.getAddress().getOffset(), r.getToAddress().getOffset()))
    return out


def cmd_dossier(argv):
    """One call: recover, decompiled C, callers (byte refs), callees, data/string targets."""
    if not argv:
        _err("usage: dossier <func> [--no-c]")
        return 2
    show_c = "--no-c" not in argv
    with gs.open_session() as s:
        f, n = _recover_function(s, argv[0])
        if f is None:
            _out("no function")
            return 2
        e = f.getEntryPoint()
        body = f.getBody()
        _out(f"=== {s.hex(e)} {f.getName()}  {n} instruction(s)  body {s.hex(body.getMinAddress())}..{s.hex(body.getMaxAddress())}")
        _out("--- callers (call/jmp rel32 + pointer slots; .pdata excluded)")
        callers = 0
        for site, kind in s.pe.scan_refs(e.getOffset(), limit=200):
            if s.pe.in_pdata(site):
                continue
            g = s.fm.getFunctionContaining(s.addr(hex(site)))
            _out(f"  {site:#x}  {kind:<16} {g.getName() if g else '-'}")
            callers += 1
        for slot in _qword_slots(s, e.getOffset(), 50):
            if not s.pe.in_pdata(slot):
                _out(f"  {slot:#x}  qword slot (vtable?) [{s.mem.getBlock(s.addr(hex(slot))).getName()}]")
                callers += 1
        if callers == 0:
            _out("  none found by bytes (may be reached through a computed/indirect call)")
        _out("--- callees")
        for site, tgt in _call_edges_out(s, f):
            g = s.fm.getFunctionAt(s.addr(hex(tgt)))
            _out(f"  {site:#x} -> {tgt:#x}  {g.getName() if g else ''}")
        _out("--- strings and data")
        it = s.listing.getInstructions(body, True)
        seen = set()
        while it.hasNext():
            ins = it.next()
            for op in ins.getPcode():
                for k in range(op.getNumInputs()):
                    vn = op.getInput(k)
                    if vn is None or not vn.isConstant() or vn.getSize() < 8:
                        continue
                    off = vn.getOffset()
                    if off in seen or off < 0x140000000:
                        continue
                    try:
                        a = s.addr(hex(off))
                    except Exception:
                        continue
                    # skip the function's own addresses (CALL P-code pushes the return address)
                    if not s.mem.contains(a) or s.fm.getFunctionAt(a) is not None or body.contains(a):
                        continue
                    seen.add(off)
                    txt = _string_at(s, a)
                    _out(f"  {s.hex(ins.getAddress())}  -> {off:#x}  {repr(txt) if txt else ''}")
        if show_c:
            r = s.decompile(s.hex(e), eliminate_unreachable=False, refresh=True)
            _out("--- decompiled C")
            _out(r["code"] if r.get("code") else f"  ({r.get('error')})")
    return 0


def cmd_path(argv):
    """Bounded BFS for a call path from <from> to <to> over recovered direct call edges."""
    if len(argv) < 2:
        _err("usage: path <from> <to> [--depth N] [--budget N]")
        return 2
    depth, budget = 6, 400
    if "--depth" in argv:
        depth = int(argv[argv.index("--depth") + 1])
    if "--budget" in argv:
        budget = int(argv[argv.index("--budget") + 1])
    from collections import deque
    with gs.open_session() as s:
        src = s.addr(argv[0]).getOffset()
        dst = s.addr(argv[1]).getOffset()
        prev = {src: None}
        q = deque([(src, 0)])
        visited = 0
        found = False
        while q and visited < budget:
            cur, d = q.popleft()
            visited += 1
            if cur == dst:
                found = True
                break
            if d >= depth:
                continue
            f, _ = _recover_function(s, hex(cur))
            if f is None:
                continue
            for _, tgt in _call_edges_out(s, f):
                if tgt not in prev:
                    prev[tgt] = cur
                    q.append((tgt, d + 1))
        if not found:
            _out(f"no path within depth {depth} after {visited} function(s) (budget {budget}). "
                 "Indirect/vtable calls are not followed; check them with `refs` on the target.")
            return 1
        chain = []
        node = dst
        while node is not None:
            chain.append(node)
            node = prev[node]
        for k, a in enumerate(reversed(chain)):
            g = s.fm.getFunctionAt(s.addr(hex(a)))
            _out(f"  {'  ' * k}{a:#x}  {g.getName() if g else ''}")
        _out(f"path of {len(chain) - 1} call(s); {visited} function(s) explored")
    return 0


def cmd_rename(argv):
    """Persist a name in the overlay (re-applied in every later session). --list / --remove ADDR."""
    names = gs.load_names_overlay()
    if not argv or argv[0] == "--list":
        for a, rec in sorted(names.items()):
            _out(f"  {a}  {rec['name']}  ({rec.get('evidence', '')})")
        _out(f"{len(names)} name(s) in {gs.names_overlay_path()}")
        return 0
    if argv[0] == "--remove" and len(argv) > 1:
        key = argv[1].lower().replace("0x", "")
        names.pop(key, None)
        gs.save_names_overlay(names)
        _out(f"removed {key}")
        return 0
    if len(argv) < 3:
        _err('usage: rename <addr> <name> "<evidence: address + line that proves it>"  |  --list  |  --remove <addr>')
        return 2
    key = argv[0].lower().replace("0x", "")
    names[key] = {"name": argv[1], "evidence": " ".join(argv[2:])}
    gs.save_names_overlay(names)
    _out(f"saved {key} = {argv[1]}  ({len(names)} name(s) in {gs.names_overlay_path()})")
    return 0


def cmd_types(argv):
    """Persistent struct + parameter types (re-applied every session, like `rename`).

    types struct <Name> <size> "<off:type:name[:comment]>;..." "<evidence>"
    types param <func> <paramN> "<Type *>" [name] "<evidence>"     (paramN as the decompiler prints it: param_4 -> 4)
    types --list | --remove struct <Name> | --remove param <func>:<index>
    """
    data = gs.load_types_overlay()
    if not argv or argv[0] == "--list":
        for name, spec in sorted(data["structs"].items()):
            _out(f"  struct {name} size {spec['size']:#x}  ({spec.get('evidence', '')})")
            for field in spec.get("fields", []):
                _out(f"      +{int(field[0]):#06x} {field[1]:<14} {field[2]}" + (f"   // {field[3]}" if len(field) > 3 else ""))
        for key, rec in sorted(data["params"].items()):
            _out(f"  param  {key}  {rec['type']} {rec.get('name', '')}  ({rec.get('evidence', '')})")
        _out(f"{len(data['structs'])} struct(s), {len(data['params'])} param type(s) in {gs.types_overlay_path()}")
        return 0
    if argv[0] == "--remove" and len(argv) > 2:
        (data["structs"] if argv[1] == "struct" else data["params"]).pop(argv[2], None)
        gs.save_types_overlay(data)
        _out(f"removed {argv[1]} {argv[2]}")
        return 0
    if argv[0] == "struct" and len(argv) >= 5:
        name, size, spec, evidence = argv[1], int(argv[2], 0), argv[3], " ".join(argv[4:])
        fields = []
        for part in [p.strip() for p in spec.split(";") if p.strip()]:
            bits = part.split(":")
            if len(bits) < 3:
                _err(f"field '{part}' must be off:type:name[:comment]")
                return 2
            fields.append([int(bits[0], 0), bits[1], bits[2]] + ([":".join(bits[3:])] if len(bits) > 3 else []))
        end = max((f[0] for f in fields), default=0)
        if end >= size:
            _err(f"field at {end:#x} lies outside size {size:#x}")
            return 2
        data["structs"][name] = {"size": size, "fields": fields, "evidence": evidence}
        gs.save_types_overlay(data)
        _out(f"saved struct {name} ({size:#x}, {len(fields)} field(s)) in {gs.types_overlay_path()}")
        return 0
    if argv[0] == "param" and len(argv) >= 5:
        func, index, ptype = argv[1], int(argv[2]) - 1, argv[3]
        rest = argv[4:]
        pname = rest[0] if len(rest) > 1 else None
        evidence = " ".join(rest[1:] if len(rest) > 1 else rest)
        key = f"{func.lower().replace('0x', '')}:{index}"
        data["params"][key] = {"type": ptype, "name": pname, "evidence": evidence}
        gs.save_types_overlay(data)
        _out(f"saved param {key} = {ptype} {pname or ''}")
        return 0
    _err(cmd_types.__doc__)
    return 2


def cmd_decomptree(argv):
    """decomptree <func> [--depth N] [--max N] [--out file.c]: the function and every function it calls (direct calls,
    bodies recovered first), N levels deep, decompiled with unreachable-code elimination OFF, into one C file.
    Indirect calls are listed with their instruction so they can be resolved (vtable) instead of guessed."""
    if not argv:
        _err(cmd_decomptree.__doc__)
        return 2
    depth, limit, out_path = 2, 60, None
    args = list(argv)
    root = args.pop(0)
    while args:
        flag = args.pop(0)
        if flag == "--depth":
            depth = int(args.pop(0))
        elif flag == "--max":
            limit = int(args.pop(0))
        elif flag == "--out":
            out_path = args.pop(0)
    with gs.open_session() as s:
        seen, order, indirect = {}, [], []
        queue = [(s.addr(root).getOffset(), 0, None)]
        while queue and len(order) < limit:
            va, level, caller = queue.pop(0)
            if va in seen:
                continue
            f, n = _recover_function(s, hex(va))
            if f is None:
                seen[va] = None
                order.append((va, level, caller, None, 0))
                continue
            entry = f.getEntryPoint().getOffset()
            if entry in seen:
                continue
            seen[entry] = f
            order.append((entry, level, caller, f, n))
            it = s.listing.getInstructions(f.getBody(), True)
            while it.hasNext():
                ins = it.next()
                if not ins.getFlowType().isCall():
                    continue
                targets = [r.getToAddress().getOffset() for r in ins.getReferencesFrom() if r.getReferenceType().isCall()]
                if not targets:
                    indirect.append((entry, ins.getAddress().getOffset(), str(ins)))
                elif level < depth:
                    for t in targets:
                        queue.append((t, level + 1, entry))
        lines = [f"// decomptree {root} depth {depth}: {len(order)} function(s), {len(indirect)} indirect call(s)", ""]
        for va, level, caller, f, n in order:
            if f is None:
                lines.append(f"// ==== {va:#x} (level {level}, from {caller:#x}) NO FUNCTION could be recovered")
                continue
            res = s.decompile(hex(va), eliminate_unreachable=False, timeout=120)
            lines.append(f"// ==== {va:#x} {f.getName()} level {level}" + (f" called from {caller:#x}" if caller else "") + f", {n} instruction(s)")
            lines.append(res.get("code") or f"// decompile failed: {res.get('error')}")
            lines.append("")
        lines.append("// ==== indirect calls (resolve through the vtable: ghidra.ps1 vtable / refs)")
        for fn, at, text in indirect:
            lines.append(f"//   in {fn:#x} at {at:#x}: {text}")
        text = chr(10).join(lines)
        if out_path:
            with open(out_path, "w", encoding="utf-8") as fh:
                fh.write(text)
            _out(f"wrote {out_path}: {len(order)} function(s), {len(indirect)} indirect call(s)")
        else:
            _out(text)
    return 0


def _normalise(text):
    import re
    text = re.sub(r"\b(FUN|LAB|DAT|PTR|UNK|thunk_FUN|switchD|caseD)_[0-9a-fA-F]+\b", r"\1_X", text)
    text = re.sub(r"\b0x1[0-9a-f]{8}\b", "ADDR", text)
    text = re.sub(r"\b1[0-9a-f]{8}\b", "ADDR", text)
    return text


def cmd_diff(argv):
    """Compare two functions' instructions and C with addresses and generated names normalised."""
    if len(argv) < 2:
        _err("usage: diff <a> <b>")
        return 2
    import difflib
    with gs.open_session() as s:
        sides = []
        for a in argv[:2]:
            f, _ = _recover_function(s, a)
            if f is None:
                _out(f"{a}: no function")
                return 2
            asm = []
            it = s.listing.getInstructions(f.getBody(), True)
            while it.hasNext():
                asm.append(_normalise(str(it.next())))
            r = s.decompile(s.hex(f.getEntryPoint()), eliminate_unreachable=False, refresh=True)
            c = _normalise(r.get("code") or "").split("\n")
            sides.append((f, asm, c))
        (fa, aa, ca), (fb, ab, cb) = sides
        ratio_asm = difflib.SequenceMatcher(None, aa, ab).ratio()
        ratio_c = difflib.SequenceMatcher(None, ca, cb).ratio()
        _out(f"{fa.getName()} vs {fb.getName()}: instructions {len(aa)} vs {len(ab)}, similarity asm {ratio_asm:.3f}, C {ratio_c:.3f}")
        for ln in list(difflib.unified_diff(ca, cb, fa.getName(), fb.getName(), n=1, lineterm=""))[:200]:
            _out(ln)
    return 0


COMMANDS = {
    "searchbytes": cmd_searchbytes,
    "dossier": cmd_dossier,
    "path": cmd_path,
    "rename": cmd_rename,
    "diff": cmd_diff,
    "types": cmd_types,
    "decomptree": cmd_decomptree,
    "inventory": cmd_inventory,
    "recover": cmd_recover,
    "refs": cmd_refs,
    "callargs": cmd_callargs,
    "stores": cmd_stores,
    "emu": cmd_emu,
    "fsearch": cmd_fsearch,
}

USAGE = """\
  inventory [dir]                  map the whole exe (sections, PE dirs, imports, functions, strings) + tree/explorer
  searchbytes "48 8B ?? 05" [--start A] [--end A] [--limit N]  byte pattern with ?? wildcards
  dossier <func> [--no-c]          recover + callers + callees + strings/data + C in one call
  path <from> <to> [--depth N]     bounded call path over recovered direct calls
  rename <addr> <name> "<evidence>" | --list | --remove <addr>  persistent names overlay
  diff <a> <b>                     compare two functions (addresses/FUN_ names normalised)
  types struct|param|--list ...      persistent struct + parameter types, re-applied every session (see docstring)
  decomptree <func> [--depth N] [--max N] [--out f.c]  function + its callees decompiled into one file
  recover <addr...>                disassemble by flow + rebuild body, list what it references
  refs <addr...>                   all references: Ghidra + rel32/RIP/imm + qword slots (vtables), .pdata flagged
  callargs <func> [callee]         call-site arguments: P-code expressions + raw ABI register writes
  stores <func>                    every memory store as [base + off] <- value (P-code)
  emu <func> [REG=val...] [--max N]  P-code emulation to return; prints RAX and XMM0
  fsearch <value> [tol]            aligned float32/float64 constants in initialized memory
"""
