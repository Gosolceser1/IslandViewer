#!/usr/bin/env python3
"""Find writes to a struct displacement in address windows of an Anno executable (Capstone, no JVM).

    python -I tools/annore/re/exe_store_scan.py "<game>\\Bin\\Win64\\Anno1800.exe" ^
        --start 0x141d00000 --end 0x141dd0000 --disp 0x70

For every instruction in the window whose first operand is `[reg+disp]` with one of the requested
displacements, this prints the store, the instruction bytes and the `.pdata` function that contains it,
then a per-function summary. It is the read-only `stores` equivalent the Binary Ninja MCP does not
offer: it answers "who writes `[node+0x70]`?" without decompiling a whole window by hand.

Only executable sections whose name is in `--sections` are scanned (default `.text`). Stack-relative
stores (`rsp`/`rbp` bases) are filtered out unless `--include-stack` is given, because `[rsp+0x70]` is a
local, not a field. RIP-relative stores are always dropped: they write globals, not object fields.

The function boundary comes from the PE exception directory (`pe_unwind.Pe`), so a leaf function with
no unwind entry is reported as `no-pdata`; it is not silently attributed to its predecessor.
"""
import argparse
import os
import struct
import sys

sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
from pe_unwind import Pe  # noqa: E402

# capstone is not vendored; look in the two per-user dependency folders this checkout uses before
# failing, so `python -I` (which ignores PYTHONPATH) still works after an isolated install.
for _deps in (os.path.join(os.environ.get("TEMP", ""), "opencode", "pydeps"),
              os.path.join(os.environ.get("LOCALAPPDATA", ""), "IslandEditor", "pydeps")):
    if _deps and os.path.isdir(_deps) and _deps not in sys.path:
        sys.path.append(_deps)

try:
    from capstone import Cs, CS_ARCH_X86, CS_MODE_64
    from capstone.x86 import X86_OP_MEM, X86_OP_REG, X86_OP_IMM, X86_REG_RIP, X86_REG_RSP, X86_REG_RBP
except ImportError:  # pragma: no cover - capstone is a hard requirement here
    print("capstone is required (python -m pip install --target %TEMP%\\opencode\\pydeps capstone)",
          file=sys.stderr)
    raise SystemExit(2)

ROOT = os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", ".."))
DEFAULT_NAMES = os.path.join(ROOT, "docs", "anno1800", "engine", "engine-functions.tsv")


def load_names(path):
    """VA -> engine name from engine-functions.tsv (address, size, section, unwind, name, ...)."""
    names = {}
    if not path or not os.path.exists(path):
        return names
    with open(path, "r", encoding="utf-8") as fh:
        for line in fh:
            if line.startswith("#") or not line.strip():
                continue
            cells = line.rstrip("\n").split("\t")
            if len(cells) < 5:
                continue
            try:
                names[int(cells[0], 16)] = cells[4]
            except ValueError:
                continue
    return names


def parse_disps(text):
    out = set()
    for part in text.split(","):
        part = part.strip()
        if part:
            out.add(int(part, 0))
    return out


def is_store(insn):
    """True when the instruction writes its memory operand (mov family; push/pop excluded)."""
    m = insn.mnemonic
    return m.startswith("mov") or m.startswith("vmov") or m.startswith("stos")


def main(argv):
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("exe")
    ap.add_argument("--start", required=True, help="window start, VA or RVA")
    ap.add_argument("--end", required=True, help="window end (exclusive), VA or RVA")
    ap.add_argument("--disp", default="0x70", help="comma-separated displacements, e.g. 0x70,0x68,0x78")
    ap.add_argument("--sections", default=".text", help="comma-separated section names to scan")
    ap.add_argument("--include-stack", action="store_true", help="keep rsp/rbp-relative stores")
    ap.add_argument("--names", default=DEFAULT_NAMES, help="engine-functions.tsv for function names")
    ap.add_argument("--out", help="write the hit table to this TSV (also printed to stdout)")
    ap.add_argument("--max-hits", type=int, default=200000)
    args = ap.parse_args(argv)

    pe = Pe(args.exe)
    names = load_names(args.names)
    disps = parse_disps(args.disp)
    want_sections = {s.strip() for s in args.sections.split(",") if s.strip()}
    start_va, end_va = int(args.start, 0), int(args.end, 0)
    start_rva, end_rva = pe.rva_of(start_va), pe.rva_of(end_va)
    if end_rva <= start_rva:
        raise SystemExit("--end must be above --start")

    md = Cs(CS_ARCH_X86, CS_MODE_64)
    md.detail = True
    rows = []
    scanned = 0
    for name, srva, vsize, raw, rsize in pe.sections:
        if want_sections and name not in want_sections:
            continue
        seg_lo = max(start_rva, srva)
        seg_hi = min(end_rva, srva + min(vsize, rsize))
        if seg_hi <= seg_lo:
            continue
        code = pe.data[raw + (seg_lo - srva): raw + (seg_hi - srva)]
        va = pe.image_base + seg_lo
        off = 0
        while off < len(code) and len(rows) < args.max_hits:
            for insn in md.disasm(code[off:], va + off):
                scanned += 1
                off = insn.address + insn.size - va
                if len(insn.operands) < 2:
                    continue
                op0 = insn.operands[0]
                if op0.type != X86_OP_MEM or op0.mem.disp not in disps:
                    continue
                if op0.mem.base == X86_REG_RIP:
                    continue
                if not args.include_stack and op0.mem.base in (X86_REG_RSP, X86_REG_RBP):
                    continue
                op1 = insn.operands[1]
                if op1.type == X86_OP_MEM or not is_store(insn):
                    continue
                rva = insn.address - pe.image_base
                entry = pe.lookup(rva)
                if entry is None:
                    func_va, func_name = 0, "no-pdata"
                else:
                    func_va = pe.image_base + entry[0]
                    func_name = names.get(func_va, "")
                rows.append((
                    insn.address,
                    func_va,
                    func_name,
                    insn.mnemonic,
                    insn.op_str,
                    insn.bytes.hex(" "),
                ))
                if len(rows) >= args.max_hits:
                    break
            # Resynchronise one byte past whatever stopped the decoder (padding, data, a bad byte).
            # On a clean run to the end of the slice this is a no-op.
            off += 1
        if len(rows) >= args.max_hits:
            break

    rows.sort(key=lambda r: (r[1], r[0]))
    header = ["address", "function", "function_name", "mnemonic", "operands", "bytes"]
    lines = ["# Generated by tools/annore/re/exe_store_scan.py"]
    lines.append("# window 0x%x..0x%x  disp %s  sections %s" % (
        start_va, end_va, ",".join("0x%x" % d for d in sorted(disps)), ",".join(sorted(want_sections))))
    lines.append("\t".join(header))
    for va, func, name, mnemonic, operands, raw_bytes in rows:
        lines.append("0x%x\t0x%x\t%s\t%s\t%s\t%s" % (va, func, name, mnemonic, operands, raw_bytes))

    text = "\n".join(lines) + "\n"
    sys.stdout.write(text)
    if args.out:
        with open(args.out, "w", encoding="utf-8", newline="\n") as fh:
            fh.write(text)

    by_func = {}
    for row in rows:
        key = (row[1], row[2])
        by_func[key] = by_func.get(key, 0) + 1
    print("--- %d instruction(s) scanned, %d hit(s), %d function(s) ---" % (scanned, len(rows), len(by_func)),
          file=sys.stderr)
    for (func, name), count in sorted(by_func.items(), key=lambda kv: -kv[1])[:40]:
        print("  %3d  0x%x  %s" % (count, func, name), file=sys.stderr)
    return 0


if __name__ == "__main__":
    raise SystemExit(main(sys.argv[1:]))
