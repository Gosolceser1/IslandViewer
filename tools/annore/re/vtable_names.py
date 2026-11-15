"""Name obfuscated RTTI classes from the named functions that implement their virtual slots.

For every vtable in engine-vtables.tsv, read its slots from the exe, look each slot up in
engine-tree.tsv, and derive the owner class from the log-string name (`ns::Class::Method`).
The owner that appears in the most slots is the candidate semantic name of the class code.

Output: engine-vtable-names.tsv + a Markdown section appended to ENGINE-RTTI-VTABLES.md is NOT done
here (the doc is generated); this writes the TSV and prints the summary for the doc.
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


names = {}
for line in open(DOCS / "engine-tree.tsv", encoding="utf-8"):
    p = line.rstrip("\n").split("\t")
    if len(p) != 5 or p[0] == "namespace":
        continue
    for f in p[4].split(","):
        if f:
            names.setdefault(int(f, 16), []).append(f"{p[0]}::{p[1]}::{p[2]}" if p[0] else f"{p[1]}::{p[2]}")

vt = [l.rstrip("\n").split("\t") for l in open(DOCS / "engine-vtables.tsv", encoding="utf-8")][1:]


def owner(name):
    parts = name.split("::")
    return "::".join(parts[:-1]) if len(parts) > 1 else name


found = []
for r in vt:
    vtable = int(r[0], 16)
    slots = int(r[6])
    hits = []
    for k in range(slots):
        o = va_off(vtable + k * 8)
        v = struct.unpack_from("<Q", b, o)[0]
        ns = names.get(v)
        if ns:
            # one hit per SLOT: a shared function can carry several log names, and counting the
            # aliases would inflate both the named-slot count and the owner votes.
            hits.append((k, v, ns[0]))
    if not hits:
        continue
    owners = collections.Counter(owner(nm) for _k, _v, nm in hits)
    top_owner, top_n = owners.most_common(1)[0]
    found.append((r, hits, owners, top_owner, top_n))

with open(DOCS / "engine-vtable-names.tsv", "w", encoding="utf-8", newline="\n") as fh:
    fh.write("class_code\tvtable\tslots\tnamed_slots\tsemantic_name\towner_votes\tevidence\n")
    for r, hits, owners, top_owner, top_n in found:
        ev = "; ".join(f"slot {k}=0x{v:x} {nm}" for k, v, nm in hits[:4])
        fh.write(
            f"{r[5]}\t{r[0]}\t{r[6]}\t{len(hits)}\t{top_owner}\t{top_n}/{len(hits)}\t{ev}\n"
        )

print("vtables with named slots:", len(found))
print("with >=2 votes for one owner:", sum(1 for f in found if f[4] >= 2))
print("with 1 vote:", sum(1 for f in found if f[4] == 1))
print()

L = []
L.append("# Naming the obfuscated RTTI classes")
L.append("")
L.append("The RTTI class names in this binary are four-letter codes (`.?AVZED`), but a vtable's slots")
L.append("point at real functions, and many of those functions carry an engine log-string name of the form")
L.append("`namespace::Class::Method`. The owner of the most named slots is therefore a candidate name for")
L.append("the class behind the code.")
L.append("")
L.append("This is the bridge between `engine-vtables.tsv` and `engine-tree.tsv`. It names structure; it")
L.append("does not rename the binary.")
L.append("")
L.append("## Counts")
L.append("")
L.append("| item | value |")
L.append("|---|---:|")
L.append(f"| vtables holding at least one named slot | **{len(found)}** |")
L.append(f"| of which one owner has 2+ votes | **{sum(1 for f in found if f[4] >= 2)}** |")
L.append(f"| single-vote candidates | {sum(1 for f in found if f[4] == 1)} |")
L.append("")
L.append("## Classes with 2+ matching slots (strong)")
L.append("")
L.append("| class code | vtable | slots | named | semantic name | votes |")
L.append("|---|---|---:|---:|---|---:|")
for r, hits, owners, top_owner, top_n in sorted(found, key=lambda f: (-f[4], -len(f[1]))):
    if top_n < 2:
        continue
    L.append(f"| `{r[5]}` | `{r[0]}` | {r[6]} | {len(hits)} | `{top_owner}` | {top_n}/{len(hits)} |")
L.append("")
L.append("Single-vote candidates are in `engine-vtable-names.tsv` but are not listed here: an inherited")
L.append("base slot alone cannot identify the class.")
L.append("")
L.append("## Worked examples")
L.append("")
L.append("- `. ?AVZFP` at `0x1451f3b70` (31 slots) has three named slots, all `rd3d::CDevice3D12` - the")
L.append("  D3D12 device class.")
L.append("- `. ?AVSQR` at `0x14510a298` has six named slots, all `rdgs::CEventRouter`, so the class is an")
L.append("  event-router implementation.")
L.append("- `. ?AVVIS` / `. ?AVRSN` logistic-node vtables have 7/7 `rdgs::CLogisticNode` slots.")
L.append("")
L.append("## Limits")
L.append("")
L.append("- A vtable contains its base classes' slots too, so the majority owner can be a base class when")
L.append("  the derived class overrides little. The vote count is printed for exactly this reason.")
L.append("- The mapping is evidence from named virtuals, not from a symbol table. The code remains the")
L.append("  stable identifier; use the name as an annotation.")
L.append("- 175 of the 237 bridges are single-vote and should be treated as candidates.")
L.append("")
L.append("## Files")
L.append("")
L.append("- `engine-vtable-names.tsv` - every bridge: `class_code, vtable, slots, named_slots, semantic_name, owner_votes, evidence`.")
L.append("")

open(DOCS / "ENGINE-VTABLE-NAMES.md", "w", encoding="utf-8", newline="\n").write("\n".join(L) + "\n")
print("wrote ENGINE-VTABLE-NAMES.md and engine-vtable-names.tsv")
for r, hits, owners, top_owner, top_n in sorted(found, key=lambda f: (-f[4], -len(f[1])))[:25]:
    print(f"  {r[5]:>5}  vt={r[0]}  slots={r[6]:>3}  named={len(hits):>2}  {top_owner} ({top_n}/{len(hits)})")
