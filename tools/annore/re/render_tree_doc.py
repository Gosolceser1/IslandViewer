"""Render ENGINE-TREE.md and engine-tree.tsv from the inventory and the mapped symbols.

Usage:
    python render_tree_doc.py <inventory-dir> <mapped.tsv> <callgraph.tsv> <callgraph-summary.txt>
"""
import collections
import os
import shutil
import sys
from pathlib import Path

root = sys.argv[1]
mapped = sys.argv[2]
callgraph_src = sys.argv[3]
callgraph_summary = sys.argv[4]
docs = Path(__file__).resolve().parents[3] / "docs" / "anno1800" / "engine"
out_md = docs / "ENGINE-TREE.md"
out_tsv = docs / "engine-tree.tsv"
out_cg = docs / "engine-callgraph.tsv"


def tsv(name):
    return [line.rstrip("\n").split("\t") for line in open(os.path.join(root, name), encoding="utf-8", errors="replace")]


sections = tsv("sections.tsv")[1:]
datadirs = tsv("datadirs.tsv")[1:]
imports = tsv("imports.tsv")[1:]
by_dll = collections.Counter(r[0] for r in imports if r)

rows = []
for line in open(mapped, encoding="utf-8"):
    p = line.rstrip("\n").split("\t")
    if len(p) != 5 or p[0] == "namespace":
        continue
    fns = [f for f in p[4].split(",") if f]
    rows.append((p[0], p[1], p[2], p[3], fns))

fn_names = collections.defaultdict(set)
for ns, cls, meth, _a, fns in rows:
    full = f"{ns}::{cls}::{meth}" if ns else f"{cls}::{meth}"
    for f in fns:
        fn_names[int(f, 16)].add(full)

by_ns = collections.defaultdict(lambda: collections.defaultdict(list))
for ns, cls, meth, addr, fns in rows:
    by_ns[ns][cls].append((meth, addr, fns))

L = []
L.append("# Anno1800.exe - the tree of what the binary holds")
L.append("")
L.append("Measured from `Anno1800.exe` (SHA-256 `c323fd6be31bef2cfd30a80cc6585818ba01e99799dc48e47862ab5a150da1e7`).")
L.append("Section/import tables come from `annore/inventory`; each method's function address is derived by")
L.append("scanning the executable sections once for RIP-relative operands whose target is that method's log")
L.append("string, then mapping the reference through the `.pdata` function table. The call graph is the")
L.append("same idea for `E8 rel32` calls whose target lands exactly on a function start.")
L.append("")
L.append("Independent check: `rd3d::CTerrainIsland::SerializeBinary` maps to `0x141dd6890`, the reader")
L.append("address already established in `docs/anno1800/readers/READER-RD3D-HEADER.md`.")
L.append("")
L.append("## 1. Section layout")
L.append("")
L.append("| section | start | end | bytes | perm |")
L.append("|---|---|---|---:|---|")
for r in sections:
    if len(r) < 5:
        continue
    L.append(f"| `{r[0]}` | `0x{r[1]}` | `0x{r[2]}` | {int(r[3]):,} | `{r[4]}` |")
L.append("")
L.append("## 2. PE data directories")
L.append("")
L.append("| # | directory | start | end | bytes |")
L.append("|---|---|---|---|---:|")
for r in datadirs:
    if len(r) < 5:
        continue
    L.append(f"| {r[0]} | {r[1]} | `{r[2]}` | `{r[3]}` | {int(r[4]):,} |")
L.append("")
L.append(f"## 3. Imports - {len(imports):,} entries over {len(by_dll)} DLLs")
L.append("")
L.append("| DLL | functions |")
L.append("|---|---:|")
for dll, n in by_dll.most_common(25):
    L.append(f"| `{dll}` | {n} |")
L.append("")
mapped_count = sum(1 for _ns, _c, _m, _a, f in rows if f)
L.append("## 4. Engine class tree")
L.append("")
L.append(f"**{len(rows):,} symbols**, **{sum(len(c) for c in by_ns.values()):,} classes**, **{len(by_ns)} namespaces**;")
L.append(f"**{mapped_count:,}** symbols resolve to at least one `.pdata` function.")
L.append("")
L.append("A function that references several different log strings is not a method body (registration")
L.append(f"helpers and ICF-folded code do this). **{sum(1 for n in fn_names.values() if len(n) > 1):,}** functions carry more than one name;")
L.append(f"**{sum(1 for n in fn_names.values() if len(n) == 1):,}** carry exactly one and are the reliable rows. Shared functions are")
L.append("marked `shared(N names)` below.")
L.append("")
L.append("| namespace | classes | methods |")
L.append("|---|---:|---:|")
for ns in sorted(by_ns, key=lambda n: (-sum(len(v) for v in by_ns[n].values()), n)):
    L.append(f"| `{ns or '(global)'}` | {len(by_ns[ns])} | {sum(len(v) for v in by_ns[ns].values())} |")
L.append("")
for ns in sorted(by_ns, key=lambda n: (-sum(len(v) for v in by_ns[n].values()), n)):
    L.append(f"### {ns or '(global)'}")
    L.append("")
    for cls in sorted(by_ns[ns], key=lambda c: (-len(by_ns[ns][c]), c)):
        ms = by_ns[ns][cls]
        L.append(f"- **{cls}** ({len(ms)})")
        for meth, addr, fns in sorted(ms):
            if not fns:
                L.append(f"  - {meth} - `{addr}` -> no .pdata function reference")
                continue
            parts = []
            for f in fns:
                k = len(fn_names[int(f, 16)])
                parts.append(f"`{f}`" + (f" (shared, {k}&nbsp;names)" if k > 1 else ""))
            L.append(f"  - {meth} - `{addr}` -> {', '.join(parts)}")
    L.append("")

L.append("## 5. Limits")
L.append("")
L.append("- A row is a **log string**, not every function: 2,866 named methods against 279,568 `.pdata`")
L.append("  functions. Methods that never log are absent.")
L.append("- The address is the `.pdata` function that references the string. A reference can be data, and a")
L.append("  shared function can reference many strings; the `shared(N names)` marker flags those.")
L.append("- `(global)` holds classes whose log strings carry no namespace (e.g. `CToolOneManager`).")

L.append("")
L.append("## 6. Language runtimes and the Python bridge (export table)")
L.append("")
L.append("The PE export directory (RVA `0x19a45920`, 24,496 B) holds **374 exports**. Among them are the six")
L.append("CPython 3.5 modules the engine registers - the C++/Python boundary:")
L.append("")
L.append("| export | address |")
L.append("|---|---|")
L.append("| `PyInit_Anno6` | `0x1415ec250` |")
L.append("| `PyInit_TextSources` | `0x14120de80` |")
L.append("| `PyInit_anno7` | `0x1415f0b30` |")
L.append("| `PyInit_rdmath` | `0x1415f06c0` |")
L.append("| `PyInit_scriptengine` | `0x1415f0e30` |")
L.append("| `PyInit_uiscenes` | `0x14295c460` |")
L.append("")
L.append("`PyInit_rdmath` also appears in the named-symbol list, which corroborates the export parse. Some")
L.append("exports are ICF-folded (`??1CAkGameObject@@UEAA@XZ`, `?WriteBytesCount@AK@@...` resolve onto 3-byte")
L.append("bodies), so an export name is not proof of a body.")
L.append("")
L.append("Runtimes present: C++/MSVC (engine), C (CRT, zlib, OpenSSL, libcurl, ANTLR3), Python 3.5")
L.append("(`python35.dll`, 141 imports), Lua 5.3 (`Lua 5.3` string plus shipped `.lua` scripts),")
L.append("JavaScript/V8 via CEF (`libcef` 100, `CEF` 371, `V8` 24 strings).")
L.append("")
if os.path.exists(callgraph_summary):
    L.append("## 7. Direct call graph")
    L.append("")
    L.append("`engine-callgraph.tsv` lists every direct `E8 rel32` call whose caller and callee are both")
    L.append("`.pdata` functions that carry a log-string name. Summary:")
    L.append("")
    for line in open(callgraph_summary, encoding="utf-8"):
        L.append("    " + line.rstrip("\n"))
    L.append("")

open(out_md, "w", encoding="utf-8", newline="\n").write("\n".join(L))
with open(out_tsv, "w", encoding="utf-8", newline="\n") as fh:
    fh.write("namespace\tclass\tmethod\tstring_address\tfunction_addresses\n")
    for ns, cls, meth, addr, fns in sorted(rows):
        fh.write(f"{ns}\t{cls}\t{meth}\t{addr}\t{','.join(fns)}\n")
if os.path.exists(callgraph_src) and os.path.abspath(callgraph_src) != os.path.abspath(out_cg):
    shutil.copyfile(callgraph_src, out_cg)
print("doc", os.path.getsize(out_md), "tsv", os.path.getsize(out_tsv), "callgraph", os.path.getsize(out_cg) if os.path.exists(out_cg) else 0)
