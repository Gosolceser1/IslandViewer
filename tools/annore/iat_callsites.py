"""Cross-reference IAT reference sites (from ptr_range.py) with the import inventory.

    python -I tools\\annore\\iat_callsites.py <imports.tsv> <sites.txt> [dll-filter] [symbol-filter]

`sites.txt` is the output of
    ghidra.ps1 --game 117 py-query tools\\annore\\ptr_range.py 1453a0000 1453b0000
which lists, for every executable section, each `lea/mov rip-rel`, `mov r64,imm64` and data qword
whose target lands in that 64 KiB page - i.e. every code site that touches an Anno117 import slot.

The import inventory keeps the provider DLL per slot, so the result says *which module's* function a
site reaches, not merely that some IAT slot was loaded.
"""
import sys
import collections

imports_path, sites_path = sys.argv[1], sys.argv[2]
want_dll = sys.argv[3].lower() if len(sys.argv) > 3 else ""
want_sym = sys.argv[4] if len(sys.argv) > 4 else ""

slot = {}
with open(imports_path, encoding="utf-8") as f:
    header = f.readline()
    for line in f:
        parts = line.rstrip("\n").split("\t")
        if len(parts) < 5:
            continue
        dll, symbol, _rva, va, kind = parts[:5]
        slot[int(va, 16)] = (dll, symbol, kind)

by_symbol = collections.defaultdict(list)
unmatched = 0
with open(sites_path, encoding="utf-8") as f:
    for line in f:
        line = line.strip()
        if not line.startswith("0x") or "->" not in line:
            continue
        left, rest = line.split("->", 1)
        site = int(left.strip(), 16)
        fields = rest.split()
        target = int(fields[0], 16)
        kind = fields[1] if len(fields) > 1 else "?"
        fn = ""
        if "[" in rest:
            fn = rest[rest.index("[") + 1:rest.rindex("]")].strip()
        info = slot.get(target)
        if info is None:
            unmatched += 1
            continue
        dll, symbol, _k = info
        if want_dll and dll.lower() != want_dll:
            continue
        if want_sym and want_sym.lower() not in symbol.lower():
            continue
        by_symbol[(dll, symbol)].append((site, kind, fn))

print(f"slots={len(slot)} unmatched_sites={unmatched} matched_symbols={len(by_symbol)}")
for (dll, symbol) in sorted(by_symbol, key=lambda k: (k[0], k[1])):
    sites = by_symbol[(dll, symbol)]
    print(f"\n{dll}!{symbol}   {len(sites)} site(s)")
    seen = collections.Counter()
    for site, kind, fn in sites:
        seen[fn] += 1
    for fn, n in seen.most_common():
        print(f"   x{n:<3} {fn}")
    for site, kind, fn in sites[:12]:
        print(f"      0x{site:x}  {kind}")
    if len(sites) > 12:
        print(f"      ... {len(sites) - 12} more")
