"""ghidra_cli.py - the implementation behind `tools\\annore\\ghidra.ps1`.

Every subcommand except `symbolise` and `corpus`-dumping runs inside ONE PyGhidra process against
the already-open project (see ghidra_session.py).  Output formats are kept identical to
AnnoTool.java so existing notes, greps and the reporting format in AGENTS.md keep working:

    decomp  ==== / name= / "| " prefixed C          (AnnoTool cmdDecomp)
    xref    STRING <addr>  "text" / REF / STRINGS=  (AnnoTool cmdXref, cmdXrefAddr)
    vtable  VTABLE / [i] slot -> target  name       (AnnoTool cmdVtable)
    funcs   function/body/thunk/calling/caller      (AnnoTool cmdFuncs)

`run <script.py>` is the escape hatch: it opens the session, injects `session`, `program`,
`toAddr`, `decompile`, `xrefs_to`, `vtable`, ... as globals and executes the script, so a script
can issue hundreds of queries for the price of one program open.
"""

from __future__ import annotations

import os
import shutil
import sys
import time

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))

import bisect  # noqa: E402
import mmap  # noqa: E402
import re  # noqa: E402

import ghidra_session as gs  # noqa: E402

USAGE = """\
ghidra.ps1 <command> [args]

  field-writers <global> <off>[,..] [--reads]   stores/reads of [global]+offset via the global's load sites
  py-query <script.py> [args...]   run a Python script inside one open PyGhidra session
  py-query --expr "<python>"       one-liner against the same session
  decomp <addr...>                 decompile (add --create to define a missing function)
  xref <addr|term...>              xrefs to an address, or refs to defined strings matching terms
  vtable <addr> [max]              function pointers until 0
  funcs <addr|pattern>             function info for an address, or a name search
  grep <pattern>                   grep the decompiled corpus, print the containing header
  disasm <start> <end>             force-disassemble a range
  hex <addr> <len>                 hex + ASCII dump
  ptrstr <addr> <count>            array of char* -> strings
  info                             project / program summary
  corpus [named|all|range <f> <t>] dumpall wrapper
  symbolise [--copy DIR]           namescan + nameapply into a writable project copy

global flags (any position):  --project NAME  --program /Path  --root DIR
"""


def out(*a):
    print(*a)


def err(*a):
    print(*a, file=sys.stderr)


def parse_flags(argv, spec):
    """Split argv into (positional, flags).  spec maps flag -> takes_value."""
    pos, flags = [], {}
    i = 0
    while i < len(argv):
        a = argv[i]
        key = a.split("=", 1)[0]
        if key in spec:
            if spec[key]:
                if "=" in a:
                    flags[key] = a.split("=", 1)[1]
                else:
                    i += 1
                    flags[key] = argv[i] if i < len(argv) else ""
            else:
                flags[key] = True
        else:
            pos.append(a)
        i += 1
    return pos, flags


# --------------------------------------------------------------------------- decomp
def cmd_decomp(argv):
    pos, fl = parse_flags(argv, {"--create": False, "--raw": False, "--timeout": True,
                                 "-o": True, "--out": True})
    if not pos:
        err("usage: decomp <addr> [addr...] [--create] [--raw] [--timeout N] [-o file]")
        return 2
    dest = fl.get("-o") or fl.get("--out")
    lines = []
    rc = 0
    with gs.open_session() as s:
        for a in pos:
            r = s.decompile(a, timeout=int(fl.get("--timeout", 60) or 60),
                            create=bool(fl.get("--create")),
                            eliminate_unreachable=not fl.get("--raw"))
            if r["code"] is None:
                lines.append(f"== {r['address']}  {r['error']}")
                rc = 2
                continue
            entry = r.get("entry")
            if isinstance(entry, tuple):
                entry = entry[0]
            if r.get("thunk_from"):
                lines.append(f"# {r['thunk_from']} is a thunk (straight-line code ending in a direct JMP); "
                             f"decompiling the jump target {r['address']} as itself")
            if r.get("resolved_entry"):
                lines.append(f"# {r['address']} is inside a function body; decompiling its .pdata entry "
                             f"{r['resolved_entry']}")
            lines.append(f"===== FUNCTION AT {entry or r.get('address')} =====")
            lines.append(f"name={r['name']} body={r['body']}")
            for ln in r["code"].split("\n"):
                lines.append("| " + ln)
    text = "\n".join(lines)
    if dest:
        with open(dest, "w", encoding="utf-8", newline="\n") as fh:
            fh.write(text + "\n")
        err(f"wrote {len(lines)} lines to {dest}")
    else:
        out(text)
    return rc


# --------------------------------------------------------------------------- xref
def cmd_xref(argv):
    pos, fl = parse_flags(argv, {"--limit": True, "--refresh": False, "--strings-only": False,
                                 "--addr-only": False})
    if not pos:
        err("usage: xref <addr|term> [more...] [--limit N]")
        return 2
    addrs = [p for p in pos if gs.Session.is_addr_text(p)]
    terms = [p for p in pos if not gs.Session.is_addr_text(p)]
    if fl.get("--strings-only"):
        addrs = []
    if fl.get("--addr-only"):
        terms = []
    rc = 0
    with gs.open_session() as s:
        if terms:
            hits = s.string_xrefs(terms, limit=int(fl.get("--limit", 400) or 400),
                                  refresh=bool(fl.get("--refresh")))
            if not hits:
                out(f"no defined string matched {terms}")
                rc = 2
            total_refs = 0
            for a, v, refs in hits:
                out(f'STRING {a}  "{v}"')
                for r in refs:
                    out(f"   REF {r['from']}  {r['type']}  {r['function']} @{r['function_entry']}")
                total_refs += len(refs)
            out(f"STRINGS={len(hits)} REFS={total_refs}")
        if addrs:
            for a in addrs:
                info = s.addr(a)
                out(f"ADDR {s.hex(info)}")
                kept, dropped, code_refs = [], 0, 0
                for r in s.xrefs_to(info):
                    if s.pe.in_pdata(s.addr(r["from"]).getOffset()):
                        dropped += 1          # RUNTIME_FUNCTION entry: not an xref (AGENTS.md)
                        continue
                    kind = s.section_of(r["from"])
                    if kind == "code":
                        code_refs += 1
                    kept.append((r, kind))
                for r, kind in kept:
                    out(f"   REF {r['from']}  {r['type']}  {r['function']} "
                        f"@{r['function_entry']}  [{kind}]")
                if dropped:
                    out(f"   ({dropped} reference(s) excluded: PE exception table source)")
                total = len(kept)
                if not code_refs:
                    # The listing has no instructions in these project copies, so listing xrefs are
                    # structurally empty.  Report the exact byte patterns instead of "no xrefs".
                    hits = s.scan_refs(info, limit=int(fl.get("--limit", 400) or 400))
                    for site, kind in hits:
                        if kind == "qword pointer":
                            out(f"   BYTE {s.hex(site)}  {kind}")
                        else:
                            owner = s.function_before(site)
                            out(f"   BYTE {s.hex(site)}  {kind}  "
                                f"{owner.getName() if owner else '?'}")
                    total += len(hits)
                out(f"   REFS={total}" + ("  (byte scan)" if not code_refs else ""))
                if not total:
                    rc = 2
    return rc


# --------------------------------------------------------------------------- field-writers
def cmd_field_writers(argv):
    """field-writers <global> <offset>[,<offset>...] [--reads] [--window N]

    Every instruction that stores to (and with --reads, reads from) [G]+offset, where G is a global
    pointer: byte-scans the RIP-relative loads of G (works in the unanalysed projects), follows the
    register each load fills for up to --window instructions (default 40) until it is overwritten or
    control leaves (RET/JMP), and prints each access with its .pdata function. Fields written through
    'this' inside the object's own methods (constructor, appliers) are not reached this way: run
    `xref <G>` and look for the 'op89' store that sets G to find the constructor."""
    import re
    pos, fl = parse_flags(argv, {"--reads": False, "--window": True})
    if len(pos) < 2:
        err("usage: field-writers <global> <offset>[,<offset>...] [--reads] [--window N]")
        return 2
    glob = int(pos[0], 16)
    offsets = {int(o, 16) for part in pos[1:] for o in part.replace(",", " ").split()}
    window = int(fl.get("--window", 40) or 40)
    want_reads = bool(fl.get("--reads"))
    found = 0
    with gs.open_session() as s:
        sites = [site for site, kind in s.scan_refs(s.addr(hex(glob)), limit=100000) if kind != "qword pointer"]
        out(f"GLOBAL {glob:#x}  load sites {len(sites)}  fields {', '.join(hex(o) for o in sorted(offsets))}")
        for site in sites:
            start = site if isinstance(site, int) else site.getOffset()
            rows = s.disasm(hex(start), hex(start + window * 15), max_instructions=window)
            if not rows:
                continue
            m = re.match(r"MOV (R\w+),qword ptr \[0x0*%x\]" % glob, rows[0][1])
            if not m:
                continue
            reg = m.group(1)
            for addr, ins, _fn in rows[1:]:
                mem = re.search(r"\[%s \+ (0x[0-9a-f]+)\]" % reg, ins)
                if mem and int(mem.group(1), 16) in offsets:
                    dest = ins.split(",")[0]
                    store = "[" in dest and not ins.startswith(("CMP", "TEST", "BT "))
                    if store or want_reads:
                        hit = s.pdata_entry(int(addr, 16))
                        owner = f"0x{hit[0]:x}" if hit else "no .pdata"
                        out(f"   {'WRITE' if store else 'READ '} {addr}  {ins:58s} in {owner}  (G -> {reg} at {start:#x})")
                        found += 1
                first = ins.split(",")[0].split(" ", 1)[-1].strip()
                if ins.startswith(("RET", "JMP")) or (first == reg and not ins.startswith(("CMP", "TEST", "PUSH"))):
                    break
        out(f"ACCESSES={found}")
    return 0 if found else 2


# --------------------------------------------------------------------------- vtable
def cmd_vtable(argv):
    pos, _ = parse_flags(argv, {})
    if not pos:
        err("usage: vtable <addr> [max]")
        return 2
    max_slots = int(pos[1], 0) if len(pos) > 1 else 256
    with gs.open_session() as s:
        base = s.addr(pos[0])
        rows = s.vtable(base, max_slots)
        out(f"VTABLE {s.hex(base)}")
        for r in rows:
            if r["note"] == "end":
                out(f"  [{r['index']}] 0  (end)")
            elif r["note"]:
                out(f"  [{r['index']}] {r['target']}  ({r['note']})")
            else:
                out(f"  [{r['index']}] {r['slot']} -> {r['target']}  {r['name'] or '?'}")
        out(f"SLOTS={sum(1 for r in rows if r['target'] not in (None, '0'))}")
    return 0


# --------------------------------------------------------------------------- funcs
def cmd_funcs(argv):
    pos, fl = parse_flags(argv, {"--regex": False, "--limit": True, "--all": False,
                                 "--case": False, "--callers": False})
    if not pos:
        err("usage: funcs <addr> | funcs <pattern> [--regex] [--limit N] [--all]")
        return 2
    target = pos[0]
    limit = int(fl.get("--limit", 200) or 200)
    with gs.open_session() as s:
        if gs.Session.is_addr_text(target):
            info = s.func_info(target)
            if info["function"] is None:
                out(f"{info['address']}  NO FUNCTION")
                return 2
            out(f"function  {info['function']} @{info['entry']}")
            out(f"body      {info['body']}")
            out(f"thunk     {'true' if info['thunk'] else 'false'}")
            out(f"calling   {info['calling']}")
            for c in info["callers"]:
                out(f"  caller  {c['from']}  {c['function']}")
            out(f"CALLERS={len(info['callers'])}")
            return 0

        funcs = s.functions_matching(target, limit=limit, regex=bool(fl.get("--regex")),
                                     include_fun=bool(fl.get("--all")),
                                     ignore_case=not fl.get("--case"))
        for f in funcs:
            body = f.getBody()
            line = (f"{s.hex(f.getEntryPoint())}  {f.getName()}  "
                    f"{body.getNumAddresses()} bytes")
            if fl.get("--callers"):
                n = sum(1 for r in s.rm.getReferencesTo(f.getEntryPoint())
                        if r.getReferenceType().isCall())
                line += f"  callers={n}"
            out(line)
        out(f"MATCHES={len(funcs)}")
        return 0 if funcs else 2


# --------------------------------------------------------------------------- misc
def cmd_disasm(argv):
    """disasm <start> <end>   - a range
    disasm <start> <length>   - when the second number is below <start> it is a byte count
                                (decimal, or hex with 0x), e.g. `disasm 141ddcdf7 48`
    disasm <addr>             - the whole .pdata chunk of the function holding <addr>"""
    pos, fl = parse_flags(argv, {"--limit": True})
    if not pos:
        err("usage: disasm <start> [<end> | <byte count>]   (one address = its whole .pdata chunk)")
        return 2
    with gs.open_session() as s:
        start = int(pos[0], 16)
        if len(pos) == 1:
            hit = s.pdata_entry(start)
            if hit is None:
                err(f"{start:#x} is in no .pdata function; give an end address or a byte count")
                return 2
            entry, lo, hi = hit
            out(f"# chunk [{lo:#x}, {hi:#x}) of the function at {entry:#x}")
            first, last = hex(lo), hex(hi)
        else:
            second = int(pos[1], 16)
            if second > start:
                first, last = hex(start), hex(second)
            else:
                first, last = hex(start), hex(start + int(pos[1], 0))
        # The label comes from .pdata, not from Ghidra: in these unanalysed projects every function is
        # a 1-byte stub, so Ghidra's "containing" function can be one that starts after the range.
        for addr, ins, ghidra_fn in s.disasm(first, last,
                                              max_instructions=int(fl.get("--limit", 5000) or 5000)):
            try:
                hit = s.pdata_entry(int(addr, 16))
                label = f"in 0x{hit[0]:x}" if hit else "no .pdata"
            except Exception:  # noqa: BLE001 - never worse than before: Ghidra's label
                label = ghidra_fn
            out(f"{addr}: {ins}   [{label}]")
    return 0


def cmd_hex(argv):
    pos, _ = parse_flags(argv, {})
    if not pos:
        err("usage: hex <addr> [len]")
        return 2
    with gs.open_session() as s:
        for line in s.hexdump(pos[0], int(pos[1], 0) if len(pos) > 1 else 64):
            out(line)
    return 0


def cmd_ptrstr(argv):
    pos, _ = parse_flags(argv, {})
    if not pos:
        err("usage: ptrstr <addr> [count]")
        return 2
    with gs.open_session() as s:
        for i, slot, target, text in s.ptr_strings(pos[0], int(pos[1]) if len(pos) > 1 else 8):
            out(f"  [{i}] {slot} -> {target or '0'}  {text or ''}")
    return 0


def cmd_info(argv):
    pos, fl = parse_flags(argv, {"--no-strings": False, "--min-functions": True})
    with gs.open_session() as s:
        p = s.program
        # The tool chain itself, so a stale install or interpreter is visible on every `info`.
        try:
            from ghidra.framework import Application
            ghidra_version = f"{Application.getApplicationVersion()} {Application.getApplicationReleaseName()}"
        except Exception as exc:  # noqa: BLE001 - reported, not hidden
            ghidra_version = f"unknown ({exc})"
        try:
            import importlib.metadata as md
            pyghidra_version = md.version("pyghidra")
        except Exception:  # noqa: BLE001
            pyghidra_version = "unknown"
        out(f"ghidra     {ghidra_version}  ({gs.install_dir()})")
        out(f"python     {sys.version.split()[0]}  pyghidra {pyghidra_version}  ({sys.executable})")
        out(f"project    {s.project}  ({s.project_dir})")
        out(f"program    {p.getName()}  open={getattr(s, 'open_seconds', 0):.1f}s")
        out(f"language   {p.getLanguageID()}  compiler={p.getCompiler()}")
        out(f"imagebase  {s.hex(p.getImageBase())}")
        nfunc = s.fm.getFunctionCount()
        out(f"functions  {nfunc}")
        out(f"symbols    {s.symbols.getNumSymbols()}")
        out(f"blocks     {len(list(s.mem.getBlocks()))}")
        ninstr = 0
        for _ in s.listing.getInstructions(True):
            ninstr += 1
            if ninstr >= 1_000_000:
                break
        out(f"instructions {ninstr:,}" + ("+ (capped)" if ninstr >= 1_000_000 else ""))

        # --- identity and analysis-state assertions.
        # A project can silently hold a partially analysed copy: a function that the corpus records as
        # 2,781 bytes came back as a 1-byte stub in one copy, and every query then returned
        # confident-looking nonsense.  These checks make that loud instead of silent.
        try:
            sha = p.getExecutableSHA256()
        except Exception:
            sha = None
        out(f"sha256     {sha or 'unavailable'}")

        warnings = []
        floor = int(fl.get("--min-functions", 40000) or 40000)
        if nfunc < floor:
            warnings.append(
                f"function count {nfunc} is below the expected floor {floor}: "
                f"this project copy may be partially analysed")
        if sha is None:
            warnings.append("executable SHA-256 unavailable - cannot pin the binary identity")

        # General analysis-coverage check. No addresses are hardcoded: the corpus index records the
        # size every function had when it was dumped, so the whole project can be compared against it.
        # A function that is now a stub, or far smaller than recorded, means this copy is partially
        # analysed and every query against it is unreliable.
        try:
            corpus = os.environ.get("ANNO_CORPUS") or os.path.join(gs.project_root(), "corpus")
            idx = os.path.join(corpus, "named.c.index.tsv")
            checked = 0
            mismatched = []
            if os.path.exists(idx):
                with open(idx, encoding="utf-8", errors="ignore") as fh:
                    for line in fh:
                        parts = line.rstrip("\n").split("\t")
                        if len(parts) < 3:
                            continue
                        addr, name, size = parts[0], parts[1], parts[2]
                        try:
                            expect = int(size)
                        except ValueError:
                            continue
                        if expect < 32:
                            continue
                        f = s.function_at(addr)
                        checked += 1
                        got = f.getBody().getNumAddresses() if f is not None else 0
                        if got < expect * 0.5:
                            mismatched.append((addr, name, got, expect))
                out(f"coverage   {checked - len(mismatched):,}/{checked:,} corpus function(s) match "
                    f"their recorded size")
                if mismatched:
                    warnings.append(
                        f"{len(mismatched):,} function(s) are stubs or far smaller than the corpus "
                        f"records - this copy is partially analysed")
                    for addr, name, got, expect in mismatched[:5]:
                        out(f"  mismatch {addr} {name}: {got} bytes, corpus {expect}")
            else:
                out(f"coverage   corpus index not found at {idx}")
        except Exception as exc:
            out(f"coverage   check skipped ({exc})")

        for w in warnings:
            out(f"WARNING    {w}")
        if ninstr == 0:
            out("analysis   none - the listing holds no instructions, so listing-derived xref / "
                "callers / callees are empty")
            out("           (xref and callers fall back to an exact PE byte scan; verify disassembles "
                "on demand; decompile is unaffected)")
        out(f"verdict    {'OK' if not warnings else 'SUSPECT - do not trust results from this copy'}")
        if warnings and not fl.get("--allow-suspect"):
            return 1

        if not fl.get("--no-strings"):
            t = time.time()
            strings = s.strings(progress=err)
            scope = sum(1 for _, v in strings if "::" in v)
            out(f"strings    {len(strings)}  scope_strings={scope}  ({time.time() - t:.1f}s)")
    return 0


# --------------------------------------------------------------------------- dumpall
def cmd_dumpall(argv):
    pos, fl = parse_flags(argv, {"--limit": True, "--quiet": False})
    if not pos:
        err("usage: dumpall <outfile.c> [named|all|range] [fromHex] [toHex] [limit]")
        return 2
    dest = pos[0]
    mode = (pos[1].lower() if len(pos) > 1 else "all")
    frm = int(pos[2], 16) if len(pos) > 2 else 0
    to = int(pos[3], 16) if len(pos) > 3 else (1 << 63)
    limit = int(pos[4]) if len(pos) > 4 else int(fl.get("--limit", 1000000) or 1000000)
    return dumpall(dest, mode, frm, to, limit, quiet=bool(fl.get("--quiet")))


def dumpall(dest, mode="all", frm=0, to=(1 << 63), limit=1000000, quiet=False):
    """Same output contract as AnnoTool `dumpall`: header + C + blank line, plus .index.tsv."""
    named_only = mode == "named"
    ranged = mode == "range"
    os.makedirs(os.path.dirname(os.path.abspath(dest)) or ".", exist_ok=True)
    if os.path.exists(dest) and os.path.getsize(dest) > 1_000_000:
        err(f"replacing existing corpus file {dest} "
            f"({os.path.getsize(dest) / 1e6:.1f} MB) - re-run `corpus --list` afterwards")
    index_path = dest + ".index.tsv"
    headers_path = dest + ".headers.tsv"
    done = failed = 0
    t0 = time.time()
    with gs.open_session() as s:
        s.decompiler()  # one interface for the whole dump
        with open(dest, "w", encoding="utf-8", newline="\r\n") as fh, \
                open(index_path, "w", encoding="utf-8", newline="\r\n") as ix, \
                open(headers_path, "w", encoding="utf-8", newline="\r\n") as hd:
            line_no = 1
            for f in s.fm.getFunctions(True):
                name = f.getName()
                if named_only and name.startswith("FUN_"):
                    continue
                if ranged:
                    off = f.getEntryPoint().getOffset()
                    if off < frm or off > to:
                        continue
                r = s.decompile(f.getEntryPoint(), use_cache=False)
                code = r["code"] if r["code"] is not None else "// DECOMP FAILED"
                if r["code"] is None:
                    failed += 1
                nbytes = f.getBody().getNumAddresses()
                header = f"// ==== {s.hex(f.getEntryPoint())}  {name}  ({nbytes} bytes)"
                block = header + "\n" + code.rstrip("\n") + "\n\n"
                fh.write(block)
                hd.write(f"{line_no}\t{header}\n")
                ix.write(f"{s.hex(f.getEntryPoint())}\t{name}\t{nbytes}\n")
                line_no += block.count("\n")
                done += 1
                if not quiet and done % 100 == 0:
                    err(f"  {done} functions, {time.time() - t0:.0f}s")
                if done >= limit:
                    break
    out(f"DUMPED={done} FAILED={failed} FILE={dest}")
    out(f"INDEX={index_path}")
    return 0


def cmd_corpus(argv):
    pos, fl = parse_flags(argv, {"--limit": True, "--quiet": False, "--list": False})
    corpus_dir = _corpus_dir()
    if fl.get("--list"):
        if not os.path.isdir(corpus_dir):
            err(f"no corpus directory at {corpus_dir}")
            return 2
        for fn in sorted(os.listdir(corpus_dir)):
            if not fn.endswith((".c", ".tsv")):
                continue
            path = os.path.join(corpus_dir, fn)
            n = 0
            with open(path, "rb") as fh:
                with mmap.mmap(fh.fileno(), 0, access=mmap.ACCESS_READ) as mm:
                    n = len(_headers(mm)) if fn.endswith(".c") else mm[:].count(b"\n")
            out(f"{fn:<28} {os.path.getsize(path) / 1e6:8.1f} MB  "
                f"{n:>7} {'functions' if fn.endswith('.c') else 'lines'}")
        return 0
    mode = (pos[0].lower() if pos else "named")
    if mode not in ("named", "all", "range"):
        err(f"unknown corpus mode {pos[0]!r}: use named | all | range <from> <to> | --list")
        return 2
    if mode == "range":
        if len(pos) < 3:
            err("usage: corpus range <fromHex> <toHex>")
            return 2
        frm, to = int(pos[1], 16), int(pos[2], 16)
        dest = os.path.join(corpus_dir, f"range_{pos[1].lower()}_{pos[2].lower()}.c")
        return dumpall(dest, "range", frm, to,
                       int(fl.get("--limit", 1000000) or 1000000), quiet=bool(fl.get("--quiet")))
    if mode == "all":
        dest = os.path.join(corpus_dir, "all.c")
        return dumpall(dest, "all", 0, 1 << 63,
                       int(fl.get("--limit", 1000000) or 1000000), quiet=bool(fl.get("--quiet")))
    dest = os.path.join(corpus_dir, "named.c")
    return dumpall(dest, "named", 0, 1 << 63,
                   int(fl.get("--limit", 1000000) or 1000000), quiet=bool(fl.get("--quiet")))


# --------------------------------------------------------------------------- namescan / symbolise
def _scope_names(prog, limit=20000):
    """[(entry, old_name, scope_string)] - the engine's own log strings name their function."""
    from ghidra.program.model.data import StringDataInstance

    rm, fm = prog.getReferenceManager(), prog.getFunctionManager()
    seen = set()
    names = []
    it = prog.getListing().getDefinedData(True)
    strings = 0
    while it.hasNext():
        d = it.next()
        if not d.hasStringValue():
            continue
        v = StringDataInstance.getStringDataInstance(d).getStringValue()
        if not v or "::" not in v:
            continue
        strings += 1
        for r in rm.getReferencesTo(d.getAddress()):
            f = fm.getFunctionContaining(r.getFromAddress())
            if f is None:
                continue
            key = f.getEntryPoint().getOffset()
            if key in seen:
                break
            seen.add(key)
            names.append((f.getEntryPoint(), f.getName(), v.replace("\n", " ")))
            break
        if len(names) >= limit:
            break
    return strings, names


def cmd_namescan(argv):
    pos, fl = parse_flags(argv, {"--limit": True})
    limit = int(fl.get("--limit", 20000) or 20000)
    with gs.open_session() as s:
        strings, names = _scope_names(s.program, limit=limit)
        for entry, old, text in names:
            out(f"NAME\t{s.hex(entry)}\t{old}\t{text}")
        out(f"SCOPE_STRINGS={strings} FUNCTIONS_NAMED={len(names)}")
    return 0


def cmd_symbolise(argv):
    pos, fl = parse_flags(argv, {"--copy": True, "--limit": True, "--dry-run": False,
                                 "--refresh": False})
    limit = int(fl.get("--limit", 20000) or 20000)
    src = gs.default_project()
    if gs.is_read_only_project(src):
        err(f"refusing to symbolise {src}: it is the authoritative project (AGENTS.md)")
        return 2
    src_dir = os.path.join(gs.project_root(), src)
    dst_dir = fl.get("--copy") or os.path.join(gs.project_root(), src + "_sym")

    if fl.get("--dry-run"):
        # No copy, no transaction: just report what nameapply would do.
        with gs.open_session(project=src) as s:
            strings, names = _scope_names(s.program, limit=limit)
            err(f"scope_strings={strings} candidates={len(names)} (dry run, nothing written)")
            for entry, old, text in names[:20]:
                out(f"WOULD\t{s.hex(entry)}\t{old}\t{text}")
            out(f"DRY_RUN candidates={len(names)}")
        return 0

    pyghidra = gs.ensure_started()
    from ghidra.base.project import GhidraProject

    if os.path.abspath(dst_dir).lower() == os.path.abspath(src_dir).lower():
        target_dir, created = dst_dir, False
    elif os.path.isdir(dst_dir) and os.listdir(dst_dir):
        target_dir, created = dst_dir, False
        err(f"using existing writable copy {dst_dir}")
    else:
        target_dir, created = dst_dir, True
        err(f"copying {src_dir} -> {dst_dir} (this is a full project copy, several GB)")
        t0 = time.time()
        n = 0
        for root, _dirs, files in os.walk(src_dir):
            rel = os.path.relpath(root, src_dir)
            tgt = dst_dir if rel == "." else os.path.join(dst_dir, rel)
            os.makedirs(tgt, exist_ok=True)
            for fn in files:
                shutil.copy2(os.path.join(root, fn), os.path.join(tgt, fn))
                n += 1
                if n % 200 == 0:
                    err(f"  {n} files, {time.time() - t0:.0f}s")
        err(f"  copied {n} files in {time.time() - t0:.0f}s")

    pname = gs.find_project_name(target_dir)
    prog_name = os.path.basename(gs.default_program())
    t0 = time.time()
    gp = None
    for attempt in range(8):
        try:
            gp = GhidraProject.openProject(target_dir, pname, False)
            break
        except Exception as exc:
            if not gs._looks_like_lock_error(exc) or attempt == 7:
                raise
            err(f"{target_dir} is locked; retrying in 5s")
            time.sleep(5)
    prog = gp.openProgram("/", prog_name, False)
    renamed = failed = skipped = 0
    try:
        strings, names = _scope_names(prog, limit=limit)
        err(f"scope_strings={strings} candidates={len(names)}")
        txid = prog.startTransaction("ghidra.ps1 symbolise")
        try:
            fm = prog.getFunctionManager()
            for entry, old, text in names:
                name = "".join(c if (c.isalnum() or c == "_") else "_" for c in text.strip())
                if not name:
                    continue
                if not (name[0].isalpha() or name[0] == "_"):
                    name = "sym_" + name
                name = name[:190]
                if old == name:
                    skipped += 1
                    continue
                try:
                    f = fm.getFunctionAt(entry)
                    f.setName(name, _source_type())
                    renamed += 1
                except Exception:
                    failed += 1
        finally:
            prog.endTransaction(txid, True)
        gp.save(prog)
        err(f"saved in {time.time() - t0:.0f}s")
    finally:
        try:
            gp.close(prog)
        finally:
            gp.close()
    out(f"RENAMED={renamed} SKIPPED={skipped} FAILED={failed} PROJECT={target_dir}")
    if created:
        out(f"(new copy created at {target_dir})")
    return 0


def _source_type():
    from ghidra.program.model.symbol import SourceType

    return SourceType.USER_DEFINED


# --------------------------------------------------------------------------- run (py-query)
def cmd_run(argv):
    pos, fl = parse_flags(argv, {"--quiet": False, "--expr": True})
    if fl.get("--expr"):
        source, script_path, rest = fl["--expr"], "<expr>", pos
    elif pos:
        target = pos[0]
        rest = pos[1:]
        if target == "-":
            source = sys.stdin.read()
            script_path = "<stdin>"
        else:
            script_path = os.path.abspath(target)
            if not os.path.exists(script_path):
                err(f"no such script: {target}")
                return 2
            source = None
    else:
        err("usage: run <script.py> [args...]   |   run --expr '<python>'")
        return 2

    with gs.open_session() as s:
        if not fl.get("--quiet"):
            err(f"# session: project={s.project} program={s.program.getName()} "
                f"functions={s.fm.getFunctionCount()} open={getattr(s, 'open_seconds', 0):.1f}s")
        inject = _session_globals(s)
        if source is None:
            code = compile(open(script_path, "r", encoding="utf-8").read(), script_path, "exec")
            sys.argv = [script_path] + rest
            exec(code, inject)
        else:
            code = compile(source, script_path, "exec")
            sys.argv = [script_path] + rest
            exec(code, inject)
    return 0


def _session_globals(s):
    """Globals a py-query script sees: session + the GhidraScript-style names AnnoTool uses."""
    ns = {
        "__name__": "__main__",
        "__builtins__": __builtins__,
        "session": s,
        "s": s,
        "program": s.program,
        "currentProgram": s.program,
        "monitor": s.monitor,
        "ghidra_session": gs,
        "addr": s.addr,
        "toAddr": s.addr,
        "hexa": gs.Session.hex,
        "getFunctionAt": lambda a: s.fm.getFunctionAt(s.addr(a)),
        "getFunctionContaining": lambda a: s.fm.getFunctionContaining(s.addr(a)),
        "getDataAt": lambda a: s.listing.getDataAt(s.addr(a)),
        "decompile": s.decompile,
        "xrefs_to": s.xrefs_to,
        "vtable": s.vtable,
        "strings": s.strings,
        "strings_matching": s.strings_matching,
        "disasm": s.disasm,
        "hexdump": s.hexdump,
        "ptrstr": s.ptr_strings,
        "find_functions": s.functions_matching,
        "func_info": s.func_info,
        "out": out,
        "err": err,
    }
    return ns


# --------------------------------------------------------------------------- grep
def _corpus_dir() -> str:
    return os.environ.get("ANNO_CORPUS") or os.path.join(gs.project_root(), "corpus")


def _corpus_files(which: str):
    d = _corpus_dir()
    named = os.path.join(d, "named.c")
    renderer = os.path.join(d, "renderer.c")
    if which is None:
        # Default to EVERY .c in the corpus. Searching only named.c silently misses renderer.c, so
        # an agent grepping a renderer address got zero hits and concluded it was not in the corpus.
        files = sorted(os.path.join(d, f) for f in os.listdir(d) if f.endswith(".c"))
        if not files:
            files = [named]
    elif which == "named":
        files = [named]
    elif which == "renderer":
        files = [renderer]
    elif which == "all":
        files = [named, renderer]
    else:
        files = [os.path.join(d, which)] if not os.path.isabs(which) else [which]
    return [f for f in files if os.path.exists(f)]


def _headers(mm):
    """[(offset, addr_int, header_text)] for every `// ==== 0xADDR name` line in the corpus."""
    out = []
    needle = b"// ==== "
    pos = 0
    while True:
        i = mm.find(needle, pos)
        if i < 0:
            break
        end = mm.find(b"\n", i)
        if end < 0:
            end = len(mm)
        text = bytes(mm[i:end]).decode("latin-1").rstrip("\r")
        parts = text.split()
        try:
            a = int(parts[2], 16)
        except (IndexError, ValueError):
            a = None
        out.append((i, a, text))
        pos = end
    return out


def _line_bounds(mm, pos):
    start = mm.rfind(b"\n", 0, pos) + 1
    end = mm.find(b"\n", pos)
    if end < 0:
        end = len(mm)
    return start, end


def cmd_grep(argv):
    """Streaming grep over the decompiled corpus, reporting the containing `// ==== ` header."""
    pos, fl = parse_flags(argv, {"-i": False, "-F": False, "--limit": True, "--context": True,
                                 "--file": True, "--functions": False, "--addr": False,
                                 "--headers": False, "--list": False})
    if fl.get("--list"):
        return cmd_corpus(["--list"])
    if not pos:
        err("usage: grep <pattern> [-i] [-F] [--file named|renderer|all|PATH] [--context N] "
            "[--limit N] [--functions] [--headers] [--addr]")
        return 2
    pattern = pos[0]
    files = _corpus_files(fl.get("--file"))
    if not files:
        err(f"no corpus files under {_corpus_dir()}")
        return 2
    limit = int(fl.get("--limit", 50) or 50)
    ctx = int(fl.get("--context", 0) or 0)
    want_funcs = bool(fl.get("--functions"))
    want_headers = bool(fl.get("--headers"))
    addr_mode = bool(fl.get("--addr"))

    if fl.get("-F") or addr_mode:
        rx = re.compile(re.escape(pattern).encode("latin-1"),
                        re.IGNORECASE if fl.get("-i") else 0)
    else:
        rx = re.compile(pattern.encode("latin-1"), re.IGNORECASE if fl.get("-i") else 0)

    total = 0
    files_hit = 0
    seen_funcs = set()
    for path in files:
        label = os.path.basename(path)
        with open(path, "rb") as fh:
            with mmap.mmap(fh.fileno(), 0, access=mmap.ACCESS_READ) as mm:
                heads = _headers(mm)
                head_offsets = [h[0] for h in heads]

                if addr_mode:
                    target = int(pattern.replace("0x", "").replace("0X", ""), 16)
                    hits = [h for h in heads if h[1] == target]
                    for _off, _a, text in hits:
                        out(f"{label}  {text}")
                        total += 1
                    if hits:
                        files_hit += 1
                    continue

                file_hits = 0
                # Matches are in increasing order, so line numbers are a running count: O(n)
                # for the whole file instead of mm.count() per hit.
                scan_pos, line_no = 0, 1
                for m in rx.finditer(mm):
                    line_no += mm[scan_pos:m.start()].count(b"\n")
                    scan_pos = m.start()
                    file_hits += 1
                    total += 1
                    idx = bisect.bisect_right(head_offsets, m.start()) - 1
                    header = heads[idx][2] if idx >= 0 else "(no header)"
                    if want_headers or want_funcs:
                        if header in seen_funcs:
                            continue
                        seen_funcs.add(header)
                        out(f"{label}  {header}")
                        continue
                    out(f"{label}:{line_no}  {header}")
                    if ctx:
                        for ln in range(max(1, line_no - ctx), line_no + ctx + 1):
                            s, e = _line_of(mm, ln - 1)
                            if s < 0:
                                continue
                            text = bytes(mm[s:e]).decode("latin-1").rstrip("\r")
                            out(f"  {ln}: {text}")
                    if file_hits >= limit:
                        out(f"  ... {label}: stopped at --limit {limit}")
                        break
                if file_hits:
                    files_hit += 1
    out(f"HITS={total} FILES={files_hit}")
    return 0 if total else 2


def _line_of(mm, index):
    """Byte range of 0-based line `index` (slow path: only used with --context)."""
    pos = 0
    for _ in range(index):
        nxt = mm.find(b"\n", pos)
        if nxt < 0:
            return -1, -1
        pos = nxt + 1
    end = mm.find(b"\n", pos)
    if end < 0:
        end = len(mm)
    return pos, end


# --------------------------------------------------------------------------- dispatch
def cmd_role(argv):
    """Classify a function as READER / WRITER / MIXED by the API names in its call tree.

    Motivation: four functions were mistaken for readers in one session because the string xref
    pointed at them (FUN_141ddcf40, FUN_141dbeeb0, FUN_141dd00d0, FUN_1411763e0 were all writers or
    plumbing).  Walking the callee names one or two levels deep answers that in one query.
    """
    pos, fl = parse_flags(argv, {"--depth": True, "--limit": True})
    if not pos:
        err("usage: role <addr...> [--depth N] [--limit N]")
        return 2
    depth = max(1, int(fl.get("--depth", 2) or 2))
    limit = int(fl.get("--limit", 4000) or 4000)

    # Token matching, not substring matching.  Substring matching made "serialize" match
    # "Deserialize" (so every deserialiser counted as a writer) and "compress" match "decompress".
    # It also missed FileDb_WriteTag / FileDb_ReadStringField entirely, which are exactly the
    # functions that mattered.
    write_tokens = {"write", "writer", "writes", "serialize", "serialise", "save", "encode",
                    "compress", "export", "store", "storeto", "writeto", "writetofile"}
    read_tokens = {"read", "reader", "reads", "deserialize", "deserialise", "parse", "load",
                   "open", "decode", "uncompress", "inflate", "decompress", "readfrom",
                   "readfromfile", "loadfrom"}

    def _tokens(ident):
        # split on non-alphanumerics and camelCase boundaries
        parts = re.split(r"[^A-Za-z0-9]+", ident)
        out = set()
        for p in parts:
            if not p:
                continue
            for sub in re.findall(r"[A-Z]+(?![a-z])|[A-Z][a-z0-9]*|[a-z0-9]+", p):
                out.add(sub.lower())
        return out

    with gs.open_session() as s:
        for target in pos:
            info = s.func_info(target)
            name = info.get("function")
            if not name:
                out(f"{target}: no function defined")
                continue
            out(f"=== {target}  {name}  ({info.get('bytes')} bytes)")

            hits = {"write": {}, "read": {}}
            seen_fun, seen_addr = set(), set()
            frontier = [target]
            for level in range(depth):
                nxt = []
                for a in frontier:
                    if a in seen_addr:
                        continue
                    seen_addr.add(a)
                    try:
                        code = s.decompile(a)["code"]
                    except Exception as exc:
                        out(f"    [level {level}] {a}: decompile failed ({exc})")
                        continue
                    for ident in set(re.findall(r"[A-Za-z_][A-Za-z0-9_]{2,}", code)):
                        toks = _tokens(ident)
                        if toks & write_tokens:
                            hits["write"][ident] = hits["write"].get(ident, 0) + 1
                        if toks & read_tokens:
                            hits["read"][ident] = hits["read"].get(ident, 0) + 1
                    for m in re.finditer(r"FUN_([0-9a-fA-F]{6,})", code):
                        if m.group(1) not in seen_fun:
                            seen_fun.add(m.group(1))
                            nxt.append(m.group(1))
                frontier = nxt[:limit]

            w, r = hits["write"], hits["read"]
            if w and r:
                verdict = "MIXED - both write and read APIs reachable"
            elif w:
                verdict = "WRITER"
            elif r:
                verdict = "READER"
            else:
                verdict = "UNKNOWN - no read or write API name found"
            out(f"    ROLE: {verdict}")
            for label, bucket in (("write", w), ("read", r)):
                for ident, n in sorted(bucket.items(), key=lambda kv: -kv[1])[:8]:
                    out(f"    {label}: {ident}")
    return 0


def cmd_const(argv):
    """Decode a literal at an address as float / int / uint / half-width.

    Motivation: several constants were decoded by hand from a hex dump in this session
    (0x14550de70 = 256.0f, 0x14550d68c = 0.39347, 0x14550ded8 = 540.0).  Doing that by eye is a
    silent error source; this reads the bytes and decodes them.
    """
    import struct

    pos, _ = parse_flags(argv, {})
    if not pos:
        err("usage: const <addr...>")
        return 2
    with gs.open_session() as s:
        for a in pos:
            raw = s.bytes_at(a, 8)
            if not raw or len(raw) < 4:
                out(f"{a}: unreadable")
                continue
            u32 = struct.unpack_from("<I", raw, 0)[0]
            i32 = struct.unpack_from("<i", raw, 0)[0]
            f32 = struct.unpack_from("<f", raw, 0)[0]
            u16 = struct.unpack_from("<H", raw, 0)[0]
            i16 = struct.unpack_from("<h", raw, 0)[0]
            out(f"{a}: bytes {raw.hex(' ')}")
            out(f"    float32 {f32!r}   int32 {i32}   uint32 {u32} (0x{u32:08x})")
            out(f"    uint16  {u16}   int16 {i16}   first4 {raw[:4].hex(' ')}")
            if len(raw) >= 8:
                f64 = struct.unpack_from("<d", raw, 0)[0]
                out(f"    float64 {f64!r}")
    return 0


def _call_edges(s, func):
    """(from_addr, to_addr, callee_name) for every call instruction inside `func`.

    The project copies have no disassembly, so the function is disassembled first (one
    DisassembleCommand for entry..next entry) and the references are read from that listing.
    """
    rng = s.function_range(s.hex(func.getEntryPoint()))
    if rng is None:
        return []
    _f, lo, hi = rng
    s.disasm(s.hex(lo), s.hex(hi))
    edges = []
    cur = lo
    while cur.compareTo(hi) < 0:
        ins = s.listing.getInstructionAt(cur)
        if ins is None:
            cur = cur.add(1)
            continue
        for r in s.rm.getReferencesFrom(cur):
            try:
                if not r.getReferenceType().isCall():
                    continue
            except Exception:
                continue
            tgt = r.getToAddress()
            callee = s.fm.getFunctionAt(tgt) or s.fm.getFunctionContaining(tgt)
            edges.append((s.hex(cur), s.hex(tgt), callee.getName() if callee else None))
        cur = ins.getMaxAddress().add(1)
    return edges


def cmd_callees(argv):
    """Walk the call graph downward.  General navigation: one query instead of N."""
    pos, fl = parse_flags(argv, {"--depth": True, "--limit": True})
    if not pos:
        err("usage: callees <addr> [--depth N] [--limit N]")
        return 2
    depth = max(1, int(fl.get("--depth", 2) or 2))
    limit = int(fl.get("--limit", 200) or 200)
    with gs.open_session() as s:
        for target in pos:
            f = s.function_at(target)
            if f is None:
                out(f"{target}: no function")
                continue
            out(f"=== callees of {s.hex(f.getEntryPoint())} {f.getName()}")
            seen, frontier = {s.hex(f.getEntryPoint())}, [f]
            for level in range(depth):
                nxt = []
                for fn in frontier:
                    for frm, to, name in _call_edges(s, fn):
                        out(f"  {'  ' * level}{frm} -> {to}  {name or '(unresolved)'}")
                        if name and to not in seen and len(seen) < limit:
                            seen.add(to)
                            cf = s.function_at(to)
                            if cf is not None:
                                nxt.append(cf)
                frontier = nxt
                if not frontier:
                    break
    return 0


def cmd_callers(argv):
    """Walk the call graph upward."""
    pos, fl = parse_flags(argv, {"--depth": True, "--limit": True})
    if not pos:
        err("usage: callers <addr> [--depth N] [--limit N]")
        return 2
    depth = max(1, int(fl.get("--depth", 2) or 2))
    limit = int(fl.get("--limit", 200) or 200)
    with gs.open_session() as s:
        for target in pos:
            f = s.function_before(target)
            if f is None:
                out(f"{target}: no function")
                continue
            out(f"=== callers of {s.hex(f.getEntryPoint())} {f.getName()}")
            seen, frontier = {s.hex(f.getEntryPoint())}, [f]
            for level in range(depth):
                nxt = []
                for fn in frontier:
                    info = s.func_info(s.hex(fn.getEntryPoint()))
                    rows = [{"from": c["from"], "function": c["function"]}
                            for c in info.get("callers", [])]
                    if not rows:
                        # No listing instructions means no call references at all; fall back to the
                        # exact E8/E9 rel32 encoding in the PE bytes (see Session.scan_direct_calls).
                        hits = s.scan_direct_calls(s.hex(fn.getEntryPoint()), limit=limit)
                        for site, _kind in hits:
                            owner = s.function_before(site)
                            rows.append({"from": s.hex(site),
                                         "function": owner.getName() if owner else "?"})
                        note = "  (byte scan)" if hits else ""
                    else:
                        note = ""
                    for c in rows:
                        out(f"  {'  ' * level}{c['from']} <- {c['function']}{note}")
                        key = c["from"]
                        if key not in seen and len(seen) < limit:
                            seen.add(key)
                            cf = s.function_before(s.addr(c["from"]))
                            if cf is not None:
                                nxt.append(cf)
                frontier = nxt
                if not frontier:
                    break
    return 0


def cmd_fields(argv):
    """Extract struct-field accesses `*(type*)(base + 0xNN)` from decompiled code.

    General: turns "read the decompile and note the offsets by hand" into a table, which is how the
    CEngineSettings / node / level field tables were assembled.
    """
    pos, fl = parse_flags(argv, {"--depth": True})
    if not pos:
        err("usage: fields <addr...>")
        return 2
    pat = re.compile(
        r"\*\(\s*(?P<type>[A-Za-z_][A-Za-z0-9_ ]*?)\s*\*\s*\)\s*"
        r"\(\s*(?P<base>[A-Za-z_][A-Za-z0-9_]*)\s*\+\s*(?P<off>0x[0-9a-fA-F]+)\s*\)")
    with gs.open_session() as s:
        for target in pos:
            try:
                res = s.decompile(target)
            except Exception as exc:
                out(f"{target}: decompile failed ({exc})")
                continue
            code = res.get("code") or ""
            found = {}
            for m in pat.finditer(code):
                key = (m.group("off").lower(), m.group("type").strip())
                found[key] = found.get(key, 0) + 1
            out(f"=== {target} {res.get('name')}  ({len(found)} distinct offset/type pair(s))")
            for (off, typ), n in sorted(found.items(), key=lambda kv: int(kv[0][0], 16)):
                out(f"  +{off:<8} {typ:<28} x{n}")
    return 0


def cmd_verify(argv):
    """Show the instructions behind decompiled lines matching a regex.

    General answer to "the decompiler said X, is it true?": locate the matching C lines, then print
    the disassembly of the function so the instruction can be read directly.
    """
    pos, fl = parse_flags(argv, {"--context": True, "--limit": True})
    if len(pos) < 1:
        err("usage: verify <addr> [--context N] [--limit N]")
        return 2
    ctx = int(fl.get("--context", 2) or 2)
    limit = int(fl.get("--limit", 4000) or 4000)
    with gs.open_session() as s:
        for target in pos:
            rng = s.function_range(target)
            if rng is None:
                out(f"{target}: no function")
                continue
            f, lo, hi = rng
            stub = f.getBody().getNumAddresses() <= 1
            note = " (1-byte stub body: range is entry..next entry)" if stub else ""
            out(f"=== {target} {f.getName()}  {s.hex(lo)}..{s.hex(hi)}{note}")
            for addr, ins, fn in s.disasm(s.hex(lo), s.hex(hi), max_instructions=limit):
                out(f"  {addr}: {ins}")
    return 0


COMMANDS = {
    "run": cmd_run,
    "decomp": cmd_decomp,
    "xref": cmd_xref,
    "field-writers": cmd_field_writers,
    "vtable": cmd_vtable,
    "funcs": cmd_funcs,
    "grep": cmd_grep,
    "disasm": cmd_disasm,
    "hex": cmd_hex,
    "ptrstr": cmd_ptrstr,
    "role": cmd_role,
    "const": cmd_const,
    "callees": cmd_callees,
    "callers": cmd_callers,
    "fields": cmd_fields,
    "verify": cmd_verify,
    "info": cmd_info,
    "dumpall": cmd_dumpall,
    "corpus": cmd_corpus,
    "namescan": cmd_namescan,
    "symbolise": cmd_symbolise,
    "symbolize": cmd_symbolise,
}

# Deeper commands (recover / refs / callargs / stores / emu / fsearch) live in ghidra_power.py.
import ghidra_power as _power  # noqa: E402

COMMANDS.update(_power.COMMANDS)
USAGE = USAGE + chr(10) + _power.USAGE


def main(argv=None):
    argv = list(sys.argv[1:] if argv is None else argv)
    if not argv or argv[0] in ("-h", "--help", "help"):
        print(USAGE)
        return 0
    cmd = argv[0].lower()
    fn = COMMANDS.get(cmd)
    if fn is None:
        err(f"unknown command: {argv[0]}")
        print(USAGE, file=sys.stderr)
        return 2
    try:
        return fn(argv[1:])
    except KeyboardInterrupt:
        return 130
    except Exception as exc:
        if os.environ.get("ANNO_DEBUG"):
            raise
        err(f"{type(exc).__name__}: {exc}")
        return 1


if __name__ == "__main__":
    raise SystemExit(main())
