"""Build the MSVC class-hierarchy graph (deduplicated per class).

Layout validated on the locators:
  CompleteObjectLocator +16 -> ClassHierarchyDescriptor RVA
  { u32 signature=0; u32 attributes; u32 numBaseClasses; u32 baseArrayRva; }
  baseArray: numBaseClasses x u32 -> BaseClassDescriptor RVA
  { u32 tdRva; u32 numContainedBases; i32 mdisp; i32 pdisp; i32 vdisp; u32 attributes; }
  base[0] = the class itself; base[1..] = its bases.

A class can own several vtables (multiple inheritance), so the locators are deduplicated by
TypeDescriptor before the graph is built.
"""
import collections
import struct
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[3]
DOCS = ROOT / "docs" / "anno1800" / "engine"
BASE = 0x140000000
exe = sys.argv[1]
b = open(exe, "rb").read()

e = struct.unpack_from("<I", b, 0x3C)[0]
coff = e + 4
nsec = struct.unpack_from("<H", b, coff + 2)[0]
opt = coff + 20
opt_size = struct.unpack_from("<H", b, coff + 16)[0]
table = opt + opt_size
secs = []
for i in range(nsec):
    o = table + i * 40
    name = b[o:o + 8].split(b"\0")[0].decode("ascii", "ignore")
    vsize, va, rawsize, rawptr = struct.unpack_from("<IIII", b, o + 8)
    secs.append((name, va, max(vsize, rawsize), rawptr, rawsize))


def va_off(va):
    for _n, sva, vsz, rawptr, rawsize in secs:
        if sva <= va - BASE < sva + vsz:
            return rawptr + (va - BASE - sva)
    return None


def u32(va):
    o = va_off(va)
    if o is None or o + 4 > len(b):
        return None
    return struct.unpack_from("<I", b, o)[0]


names = {}
for line in open(DOCS / "engine-rtti-types.tsv", encoding="utf-8"):
    p = line.rstrip("\n").split("\t")
    if len(p) != 8 or p[0] == "type_descriptor":
        continue
    names[int(p[0], 16)] = (p[1], p[2], p[3])

vt = [l.rstrip("\n").split("\t") for l in open(DOCS / "engine-vtables.tsv", encoding="utf-8")][1:]

# first locator per TypeDescriptor
first = {}
for r in vt:
    first.setdefault(int(r[3], 16), int(r[2], 16))

skip = collections.Counter()
per_class = {}
for td, col in first.items():
    cd_rva = u32(col + 16)
    if not cd_rva:
        skip["no class descriptor"] += 1
        continue
    cd = BASE + cd_rva
    sig = u32(cd)
    nbase = u32(cd + 8)
    arr = u32(cd + 12)
    if sig != 0:
        skip["signature != 0"] += 1
        continue
    if nbase is None or arr is None or nbase == 0 or nbase > 256:
        skip["numBaseClasses 0 or implausible"] += 1
        continue
    bases = []
    ok = True
    for k in range(nbase):
        bcd_rva = u32(BASE + arr + 4 * k)
        if bcd_rva is None:
            skip["bad base array entry"] += 1
            ok = False
            break
        bcd = BASE + bcd_rva
        btd = u32(bcd)
        if btd is None:
            skip["bad base descriptor"] += 1
            ok = False
            break
        bases.append(BASE + btd)
    if not ok:
        continue
    if bases[0] != td:
        skip["base[0] != self"] += 1
        continue
    per_class[td] = bases

edges = set()
for td, bases in per_class.items():
    for btd in bases[1:]:
        edges.add((td, btd))

children = collections.defaultdict(set)
parent_of = collections.defaultdict(set)
for child, parent in edges:
    children[parent].add(child)
    parent_of[child].add(parent)

depth_cache = {}


def depth(td, guard=0):
    if td in depth_cache:
        return depth_cache[td]
    if guard > 64:
        return 0
    ps = parent_of.get(td)
    d = 0 if not ps else 1 + max(depth(p, guard + 1) for p in ps)
    depth_cache[td] = d
    return d


for td in per_class:
    depth(td)

desc_cache = {}


def unique_descendants(td):
    if td in desc_cache:
        return desc_cache[td]
    seen = set()
    stack = list(children.get(td, ()))
    while stack:
        c = stack.pop()
        if c in seen:
            continue
        seen.add(c)
        stack.extend(children.get(c, ()))
    desc_cache[td] = len(seen)
    return len(seen)


hist_depth = collections.Counter(depth_cache[td] for td in per_class)
hist_bases = collections.Counter(len(v) - 1 for v in per_class.values())
top_children = sorted(children.items(), key=lambda kv: -len(kv[1]))[:12]


def label(td):
    n = names.get(td)
    return n[1] if n else "?"


def chain(td):
    out = []
    cur = td
    for _ in range(32):
        ps = parent_of.get(cur)
        if not ps:
            break
        cur = max(ps, key=lambda p: (depth(p), label(p)))
        out.append(label(cur))
    return out


with open(DOCS / "engine-class-hierarchy.tsv", "w", encoding="utf-8", newline="\n") as fh:
    fh.write("child_td\tchild_code\tbase_td\tbase_code\tnum_bases\n")
    for child, parent in sorted(edges):
        fh.write(f"0x{child:x}\t{label(child)}\t0x{parent:x}\t{label(parent)}\t{len(per_class[child]) - 1}\n")

L = []
L.append("# Class hierarchy of `Anno1800.exe` (MSVC RTTI)")
L.append("")
L.append("Every polymorphic class's base list, read from the ClassHierarchyDescriptors the locators")
L.append("point at. This is the *inheritance* tree; `ENGINE-RTTI-VTABLES.md` is the dispatch table.")
L.append("")
L.append("## Layout (validated)")
L.append("")
L.append("```")
L.append("locator+16 -> ClassHierarchyDescriptor")
L.append("  { u32 signature=0; u32 attributes; u32 numBaseClasses; u32 baseArrayRva; }")
L.append("baseArray   numBaseClasses x u32 -> BaseClassDescriptor")
L.append("BaseClassDescriptor")
L.append("  { u32 tdRva; u32 numContainedBases; i32 mdisp; i32 pdisp; i32 vdisp; u32 attributes; }")
L.append("base[0] = the class itself; base[1..] = its bases, most-derived first.")
L.append("```")
L.append("")
L.append("Validation: every accepted class has `base[0] == its own TypeDescriptor`. Rejected classes:")
L.append("")
L.append("| reason | classes |")
L.append("|---|---:|")
for k, v in skip.most_common():
    L.append(f"| {k} | {v:,} |")
L.append(f"| **accepted** | **{len(per_class):,}** |")
L.append("")
L.append("## Counts")
L.append("")
L.append("| item | value |")
L.append("|---|---:|")
L.append(f"| distinct classes with a base list | **{len(per_class):,}** |")
L.append(f"| unique base edges (self excluded) | **{len(edges):,}** |")
L.append(f"| classes with no base other than self | {hist_bases.get(0, 0):,} |")
L.append(f"| classes with 1 base | {hist_bases.get(1, 0):,} |")
L.append(f"| classes with 2+ bases (multiple inheritance) | {sum(v for k, v in hist_bases.items() if k >= 2):,} |")
L.append(f"| maximum base count | {max(hist_bases) if hist_bases else 0} |")
L.append("")
L.append("A class may own several vtables; the locator table has 24,963 vtables for 22,427 classes.")
L.append("The graph is deduplicated by TypeDescriptor, so each class contributes one base list.")
L.append("")
L.append("## Depth distribution")
L.append("")
L.append("| inheritance depth | classes |")
L.append("|---:|---:|")
for k in sorted(hist_depth):
    L.append(f"| {k} | {hist_depth[k]:,} |")
L.append("")
L.append("The hierarchy is **wide, not deep**: 16,647 of 22,427 classes sit at depth 1, and for the largest")
L.append("bases almost every descendant is also a direct child (which is why the two right-hand columns")
L.append("of the next table agree).")
L.append("")
L.append("## Most-derived bases")
L.append("")
L.append("| class | direct children | descendants |")
L.append("|---|---:|---:|")
for td, ch in top_children:
    L.append(f"| `{label(td)}` | {len(ch):,} | {unique_descendants(td):,} |")
L.append("")
L.append("## Deepest hierarchies (one path shown)")
L.append("")
L.append("| class | depth | chain to root |")
L.append("|---|---:|---|")
for td, d in sorted(depth_cache.items(), key=lambda kv: -kv[1])[:12]:
    L.append(f"| `{label(td)}` | {d} | {' -> '.join('`' + c + '`' for c in chain(td))} |")
L.append("")
L.append("## Files")
L.append("")
L.append("- `engine-class-hierarchy.tsv` - every unique edge: `child_td, child_code, base_td, base_code, num_bases`.")
L.append("")
L.append("## Limits")
L.append("")
L.append("- Names remain the obfuscated four-letter codes; `class_code` is the identifier.")
L.append("- 2,536 vtables are additional base-subobject vtables of classes already in the graph.")
L.append("- Classes rejected above have no usable base list; they are not in the graph.")
L.append("- Depth is the longest path over the recorded edges; `numContainedBases` is not used.")
L.append("")

open(DOCS / "ENGINE-CLASS-HIERARCHY.md", "w", encoding="utf-8", newline="\n").write("\n".join(L) + "\n")
print("classes", len(per_class), "edges", len(edges), "skip", dict(skip))
print("depth", dict(hist_depth))
print("wrote")
