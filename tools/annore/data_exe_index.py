"""Data -> exe index: where every name the game data uses appears in the executable (Anno 1800 / 117).

    python -I tools/annore/data_exe_index.py <exe> <out.tsv> <census.tsv> [<census.tsv> ...]
    python -I tools/annore/data_exe_index.py --find <exe> <text> [<text> ...]
    python -I tools/annore/data_exe_index.py --func <exe> <addr> [<addr> ...]
    python -I tools/annore/data_exe_index.py --names <exe> <names.tsv> <out.tsv>

Why: a field, element or key the reader finds in the shipped data is read by engine code that names it.
Finding that code in Ghidra costs a session per question; this answers it from the file in one pass,
without a JVM, so it can run while other heavy jobs run.

Index mode, from the bytes only:
  1. names = the leaf of every path in the census files (`SequenceCore --read-all`), any format;
  2. every NUL-terminated ASCII and UTF-16 string in the image (a NUL before and after, as lookarounds,
     so "Name" is not taken from inside "FileName" and back-to-back strings share their NUL);
  3. every `LEA r64,[rip+disp32]` in the executable sections whose target is one of those strings;
  4. per site, the LEA's register and the first direct CALL within the next 12 instructions (capstone).
     When the register is RDX the call is usually the typed field reader (name = 2nd argument).
Output columns: name, kind (census formats it occurs in), encoding, string_va, sites, rdx_calls, examples
(up to 6 `site:reg:callee`). A name with no string has string_va "-" (the engine may hash or build it).

Find mode (`--find`, used by `ghidra.ps1 whereis --raw`): every string in the image that CONTAINS one of
the texts (case-insensitive), ASCII or UTF-16 - engine paths, format strings and log text that no data
file names - with the same LEA sites and calls.

Function mode (`--func`, used by `ghidra.ps1 whereis --func`): every string a function loads with a
RIP-relative LEA/MOV, in order over all of its .pdata chunks (chained entries included, pe_unwind.py),
with the register and the next call. For a serializer this is its field list with the reader per field.

Names mode (`--names`): every `name` of a `kind<TAB>name` table (docs/anno1800/readers/data/ENGINE-NAMES.tsv,
the engine's log-string class/method names and source paths) resolved to its exact string(s), the LEA sites that
load it and the .pdata function holding each site - so a name points at code, not only at text.

All four are finding aids, not proof of what the code does: confirm a site on its instructions.
"""
import collections
import csv
import re
import struct
import sys

import capstone
import pefile

# Lookarounds, so the NUL between two back-to-back strings ("HasMesh\0MaxY\0") serves both.
ASCII_RE = re.compile(rb"(?<=\x00)([\x20-\x7e]{3,200})(?=\x00)")
# One NUL before, not two: a UTF-16 string packed right after an ASCII one follows that string's single
# terminator ("%d\t\0" then u"%ls_%u.dds" at 0x14520d238 in Anno1800.exe); the even-offset check in
# Image.strings keeps the match on a character boundary.
UTF16_RE = re.compile(rb"(?<=\x00)((?:[\x20-\x7e]\x00){3,200})(?=\x00\x00)")
LEA_RE = re.compile(rb"[\x48\x4c]\x8d[\x05\x0d\x15\x1d\x25\x2d\x35\x3d]", re.S)


class Image:
    def __init__(self, path):
        pe = pefile.PE(path, fast_load=True)
        self.base = pe.OPTIONAL_HEADER.ImageBase
        self.data = pe.__data__
        self.sections = []  # (va, raw, size, executable)
        for sec in pe.sections:
            self.sections.append((self.base + sec.VirtualAddress, sec.PointerToRawData, sec.SizeOfRawData,
                                  bool(sec.Characteristics & 0x20000000)))
        self.md = capstone.Cs(capstone.CS_ARCH_X86, capstone.CS_MODE_64)

    def strings(self, accept):
        """{va: (text, encoding)} for every string `accept(text)` keeps."""
        found = {}
        for va, raw, size, _exe in self.sections:
            blob = self.data[raw:raw + size]
            for m in ASCII_RE.finditer(blob):
                text = m.group(1).decode("ascii")
                if accept(text):
                    found[va + m.start(1)] = (text, "ascii")
            for m in UTF16_RE.finditer(blob):
                if (raw + m.start(1)) % 2:
                    continue
                text = m.group(1).decode("utf-16-le")
                if accept(text):
                    found[va + m.start(1)] = (text, "utf16")
        return found

    def lea_sites(self, targets):
        """{string va: [site va, ...]} for every RIP-relative LEA in executable sections."""
        sites = collections.defaultdict(list)
        for va, raw, size, is_exec in self.sections:
            if not is_exec:
                continue
            blob = self.data[raw:raw + size]
            for m in LEA_RE.finditer(blob):
                i = m.start()
                if i + 7 > len(blob):
                    continue
                target = va + i + 7 + struct.unpack_from("<i", blob, i + 3)[0]
                if target in targets:
                    sites[target].append(va + i)
        return sites

    def _raw_of(self, va):
        for sva, raw, size, _e in self.sections:
            if sva <= va < sva + size:
                return raw + (va - sva)
        return None

    def site_info(self, site):
        """(register the LEA writes, first direct call target after it or '')."""
        off = self._raw_of(site)
        if off is None:
            return "?", ""
        reg, callee = "?", ""
        for n, ins in enumerate(self.md.disasm(self.data[off:off + 96], site)):
            if n == 0:
                reg = ins.op_str.split(",")[0].strip()
                continue
            if ins.mnemonic == "call":
                callee = ins.op_str
                break
            if ins.mnemonic in ("ret", "jmp") or n > 12:
                break
            if ins.op_str.startswith(reg + ",") and ins.mnemonic in ("mov", "lea", "xor", "pop"):
                break
        return reg, callee


def find_mode(exe_path, texts):
    img = Image(exe_path)
    needles = [t.lower() for t in texts]
    found = img.strings(lambda s: any(n in s.lower() for n in needles))
    sites = img.lea_sites(found)
    if not found:
        print("no string in the image contains: " + ", ".join(texts))
        return 1
    for va, (text, enc) in sorted(found.items()):
        info = [(s, *img.site_info(s)) for s in sites.get(va, [])]
        print(f"{va:#x}  {enc:5}  {len(info)} site(s)  {text}")
        for s, r, c in info[:12]:
            print(f"    {s:x}:{r}:{c or '-'}")
    return 0


def func_mode(exe_path, addrs):
    import pe_unwind
    pe = pe_unwind.Pe(exe_path)
    img = Image(exe_path)
    md = capstone.Cs(capstone.CS_ARCH_X86, capstone.CS_MODE_64)
    md.detail = True

    def text_at(va):
        off = pe.file_offset(pe.rva_of(va))
        if off is None:
            return None
        raw = bytes(pe.data[off:off + 200])
        a = raw.split(b"\0", 1)[0]
        if len(a) >= 3 and all(32 <= c < 127 for c in a):
            return a.decode()
        chars = []
        for i in range(0, len(raw) - 1, 2):
            c = raw[i] | raw[i + 1] << 8
            if c == 0:
                break
            chars.append(c)
        if len(chars) >= 3 and all(32 <= c < 127 for c in chars):
            return "u'" + "".join(map(chr, chars)) + "'"
        return None

    rc = 0
    for arg in addrs:
        hit = pe.entry(pe.rva_of(int(arg, 16)))
        if hit is None:
            print(f"== {arg}: no .pdata function")
            rc = 1
            continue
        entry = hit[0]
        print(f"== function {pe.va_of(entry):#x}")
        chunks = sorted(b_e for b_e in ((b, e) for b, e, _u in pe.runtime_functions())
                        if (pe.entry(b_e[0]) or (None,))[0] == entry)
        for b, e in chunks:
            off = pe.file_offset(b)
            pending = None
            for ins in md.disasm(bytes(pe.data[off:off + (e - b)]), pe.va_of(b)):
                if ins.mnemonic in ("lea", "mov") and "rip" in ins.op_str:
                    for op in ins.operands:
                        if op.type == capstone.x86.X86_OP_MEM and op.mem.base == capstone.x86.X86_REG_RIP:
                            t = text_at(ins.address + ins.size + op.mem.disp)
                            if t:
                                if pending:
                                    print(f"  {pending[0]:#x} {pending[1]:4} {pending[2]}")
                                pending = (ins.address, ins.op_str.split(",")[0], t)
                elif ins.mnemonic == "call" and pending:
                    print(f"  {pending[0]:#x} {pending[1]:4} {pending[2]:50} -> call {ins.op_str}")
                    pending = None
            if pending:
                print(f"  {pending[0]:#x} {pending[1]:4} {pending[2]}")
    return rc


def names_mode(exe_path, names_path, out_path):
    import pe_unwind
    pe = pe_unwind.Pe(exe_path)
    with open(names_path, encoding="utf-8") as fh:
        reader = csv.reader(fh, delimiter="\t")
        next(reader)
        rows = [(r[0], r[1]) for r in reader if len(r) >= 2]
    wanted = {name for _k, name in rows}
    img = Image(exe_path)
    strings = img.strings(lambda t: t in wanted)
    sites = img.lea_sites(strings)
    by_name = collections.defaultdict(list)
    for va, (text, enc) in strings.items():
        by_name[text].append((va, enc))
    found = with_sites = 0
    with open(out_path, "w", encoding="utf-8", newline="\n") as f:
        f.write("kind\tname\tencoding\tstring_va\tsites\tfunctions\texamples\n")
        for kind, name in rows:
            locs = by_name.get(name, [])
            if not locs:
                f.write(f"{kind}\t{name}\t-\t-\t0\t\t\n")
                continue
            found += 1
            any_site = False
            for va, enc in sorted(locs):
                ss = sites.get(va, [])
                any_site |= bool(ss)
                funcs = []
                for site in ss:
                    hit = pe.entry(pe.rva_of(site))
                    fva = f"{pe.va_of(hit[0]):x}" if hit else "?"
                    if fva not in funcs:
                        funcs.append(fva)
                examples = " ".join(f"{s_:x}:{r}:{c or '-'}" for s_, r, c in ((s_, *img.site_info(s_)) for s_ in ss[:4]))
                f.write(f"{kind}\t{name}\t{enc}\t{va:x}\t{len(ss)}\t{','.join(funcs)}\t{examples}\n")
            with_sites += any_site
    print(f"{len(rows):,} name(s): {found:,} found as an exact string, {with_sites:,} with at least one LEA site, "
          f"{len(rows) - found:,} with no exact string (written with string_va '-')")
    print(f"-> {out_path}")
    return 0


def index_mode(exe_path, out_path, census_paths):
    csv.field_size_limit(10**9)
    kinds = collections.defaultdict(set)
    skipped = collections.Counter()
    for path in census_paths:
        with open(path, encoding="utf-8", errors="replace") as fh:
            reader = csv.reader(fh, delimiter="\t")
            next(reader)
            for row in reader:
                leaf = row[1].split("/")[-1].split("@")[-1]
                # Searchable names only; every skip is counted and printed, never dropped silently.
                if leaf in ("None", "item"):
                    skipped["FileDB unnamed node / JSON array placeholder (None, item)"] += 1
                elif not leaf.isascii():
                    skipped["non-ASCII name"] += 1
                elif len(leaf) < 3:
                    skipped["shorter than 3 characters (matches too many exe strings to locate)"] += 1
                elif not re.fullmatch(r"[A-Za-z_][A-Za-z0-9_.]*", leaf):
                    skipped["not an identifier (free text, numbers, paths)"] += 1
                else:
                    kinds[leaf].add(row[0].split(":")[0])
    print(f"{len(kinds):,} distinct names from {len(census_paths)} census file(s)")
    for reason, n in skipped.most_common():
        print(f"  skipped {n:,} census row(s): {reason}")
    img = Image(exe_path)
    strings = img.strings(lambda s: s in kinds)
    print(f"{len(strings):,} string location(s) for {len({t for t, _ in strings.values()}):,} name(s)")
    sites = img.lea_sites(strings)
    print(f"{sum(len(v) for v in sites.values()):,} LEA site(s)")
    by_name = collections.defaultdict(list)
    for va, (text, enc) in strings.items():
        by_name[text].append((va, enc))
    callee_count = collections.Counter()
    with open(out_path, "w", encoding="utf-8", newline="\n") as f:
        f.write("name\tkind\tencoding\tstring_va\tsites\trdx_calls\texamples\n")
        for name in sorted(kinds):
            locs = by_name.get(name, [])
            if not locs:
                f.write(f"{name}\t{','.join(sorted(kinds[name]))}\t-\t-\t0\t0\t\n")
                continue
            for va, enc in locs:
                info = [(s, *img.site_info(s)) for s in sites.get(va, [])]
                rdx = [i for i in info if i[1] == "rdx" and i[2]]
                for i in rdx:
                    callee_count[i[2]] += 1
                examples = " ".join(f"{s:x}:{r}:{c or '-'}" for s, r, c in info[:6])
                f.write(f"{name}\t{','.join(sorted(kinds[name]))}\t{enc}\t{va:x}\t{len(info)}\t{len(rdx)}\t{examples}\n")
    print("most called with the name in RDX:")
    for callee, n in callee_count.most_common(25):
        print(f"  {callee:>14} {n}")
    print(f"-> {out_path}")
    return 0


if __name__ == "__main__":
    if len(sys.argv) >= 4 and sys.argv[1] == "--func":
        sys.path.insert(0, __import__("os").path.dirname(__import__("os").path.abspath(__file__)))
        sys.exit(func_mode(sys.argv[2], sys.argv[3:]))
    if len(sys.argv) == 5 and sys.argv[1] == "--names":
        sys.path.insert(0, __import__("os").path.dirname(__import__("os").path.abspath(__file__)))
        sys.exit(names_mode(sys.argv[2], sys.argv[3], sys.argv[4]))
    if len(sys.argv) >= 4 and sys.argv[1] == "--find":
        sys.exit(find_mode(sys.argv[2], sys.argv[3:]))
    if len(sys.argv) < 4:
        print(__doc__)
        sys.exit(2)
    sys.exit(index_mode(sys.argv[1], sys.argv[2], sys.argv[3:]))
