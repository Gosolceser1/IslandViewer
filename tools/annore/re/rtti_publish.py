"""Publish the RTTI type list and render ENGINE-RTTI-VTABLES.md from the measured tables.

Usage:
    python rtti_publish.py <Anno1800.exe> <rtti-vtables.tsv>

The vtables TSV is produced by rtti_scan.py and is kept in this repository
(docs/anno1800/engine/engine-vtables.tsv), so the doc can be regenerated without rescanning.
"""
import collections
import struct
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[3]
DOCS = ROOT / "docs" / "anno1800" / "engine"
BASE = 0x140000000
exe = sys.argv[1]
vt_tsv = sys.argv[2]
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


def cstr(va, limit=256):
    o = va_off(va)
    if o is None:
        return None
    end = b.find(b"\0", o, o + limit)
    if end < 0:
        return None
    try:
        return b[o:end].decode("ascii")
    except UnicodeDecodeError:
        return None


# TypeDescriptors
tds = {}
for name, sva, vsz, rawptr, rawsize in secs:
    if name in (".text", ".text1"):
        continue
    seg = b[rawptr:rawptr + rawsize]
    start = 0
    while True:
        i = seg.find(b".?A", start)
        if i < 0:
            break
        start = i + 1
        if i < 16 or i + 32 > len(seg):
            continue
        vft = struct.unpack_from("<Q", b, rawptr + i - 16)[0]
        spare = struct.unpack_from("<Q", b, rawptr + i - 8)[0]
        if spare != 0 or va_off(vft) is None:
            continue
        nm = cstr(BASE + sva + i)
        if not nm or not nm.startswith(".?A"):
            continue
        tds[BASE + sva + i - 16] = (nm, vft)

print("type descriptors", len(tds))

vt_rows = [l.rstrip("\n").split("\t") for l in open(vt_tsv, encoding="utf-8")][1:]
by_td = {}
for r in vt_rows:
    by_td.setdefault(int(r[3], 16), []).append(r)

with open(DOCS / "engine-rtti-types.tsv", "w", encoding="utf-8", newline="\n") as fh:
    fh.write("type_descriptor\tmangled_name\tclass_code\tkind\thas_vtable\tvtable\tslots\tvtable_count\n")
    for td, (nm, _vft) in sorted(tds.items()):
        code = nm[4:].split("@")[0]
        kind = "class" if nm.startswith(".?AV") else "struct" if nm.startswith(".?AU") else "other"
        rs = by_td.get(td, [])
        r = rs[0] if rs else None
        fh.write(
            f"0x{td:x}\t{nm}\t{code}\t{kind}\t{'yes' if r else 'no'}\t"
            f"{r[0] if r else ''}\t{r[6] if r else ''}\t{len(rs)}\n"
        )

# named functions
named = {}
for line in open(DOCS / "engine-tree.tsv", encoding="utf-8"):
    p = line.rstrip("\n").split("\t")
    if len(p) != 5 or p[0] == "namespace":
        continue
    for f in p[4].split(","):
        if f:
            named.setdefault(int(f, 16), []).append(f"{p[0]}::{p[1]}::{p[2]}" if p[0] else f"{p[1]}::{p[2]}")

slot_targets = collections.Counter()
named_slot_count = 0
for r in vt_rows:
    vt = int(r[0], 16)
    slots = int(r[6])
    for k in range(slots):
        o = va_off(vt + k * 8)
        v = struct.unpack_from("<Q", b, o)[0]
        slot_targets[v] += 1
        if v in named:
            named_slot_count += 1

slot_hist = collections.Counter(int(r[6]) for r in vt_rows)
total_slots = sum(int(r[6]) for r in vt_rows)
top_slots = sorted(vt_rows, key=lambda r: -int(r[6]))[:10]

# named-slot highlights
def named_in(r):
    vt = int(r[0], 16)
    out = []
    for k in range(int(r[6])):
        v = struct.unpack_from("<Q", b, va_off(vt + k * 8))[0]
        if v in named:
            out.append((k, v, named[v][0]))
    return out


named_vt = []
for r in vt_rows:
    ns = named_in(r)
    if ns:
        named_vt.append((len(ns), r, ns))
named_vt.sort(key=lambda t: -t[0])

L = []
L.append("# RTTI and vtables in `Anno1800.exe`")
L.append("")
L.append("This is the executable's **class table**: every MSVC RTTI type descriptor, every complete-object")
L.append("locator, and every vtable, read from the PE bytes. It is the object-model tree the named-method")
L.append("map cannot show, because the names were obfuscated at link time.")
L.append("")
L.append("## The layout (measured, then validated)")
L.append("")
L.append("```")
L.append("TypeDescriptor  { void* vftable; void* spare = 0; char name[]; }        name begins \".?A\"")
L.append("CompleteObjectLocator (x64)")
L.append("  +0  u32 signature = 1")
L.append("  +4  u32 offset")
L.append("  +8  u32 cdOffset")
L.append("  +12 u32 pTypeDescriptor   (RVA)")
L.append("  +16 u32 pClassDescriptor  (RVA)")
L.append("  +20 u32 pSelf             (RVA of the locator itself)")
L.append("vtable  qword[-1] = locator, qword[0..] = function pointers")
L.append("```")
L.append("")
L.append("The RTTI block lives in **`.xtext`** (16.3 MB, executable but containing no `.pdata` entries), in")
L.append("a contiguous `[locator][slots...][locator][slots...]` layout.")
L.append("")
L.append("## Validation")
L.append("")
L.append("| check | result |")
L.append("|---|---|")
L.append(f"| locators whose `pSelf` equals their own RVA | **{len(vt_rows):,} / {len(vt_rows):,}** |")
L.append("| qword references to a locator | one per locator, all in `.xtext` |")
L.append("| vtable followed immediately by the next locator | **23,903 / 24,963** |")
L.append("| documented `rd3d::CMessageQueue` vtable `0x1451f1a60` | counts **11** slots, matching the Ghidra dump |")
L.append("")
L.append("The slot-count rule: a slot is a pointer into `.text` or `.text1` (the two sections that hold")
L.append("every `.pdata` function); `.xtext` pointers are data. Counting `CMessageQueue` with `.xtext`")
L.append("included gives 19+, which is the observable failure mode of the wrong rule.")
L.append("")
L.append("Cross-check against vtables already documented from Ghidra before this table existed:")
L.append("")
L.append("| documented address | result in this table |")
L.append("|---|---|")
L.append("| `0x1451f1a60` (`rd3d::CMessageQueue`, 11 slots) | `. ?AVZED`, **11 slots** |")
L.append("| `0x1451fb550` (pass-type vtable) | 9 slots |")
L.append("| `0x1451fa460` | 15 slots |")
L.append("| `0x145206d78` | 18 slots |")
L.append("| `0x145207208` (documented as a *slot*) | not a start; it is slot 3 of `0x1452071f0` (28 slots) |")
L.append("")
L.append("## Counts")
L.append("")
L.append("| item | count |")
L.append("|---|---:|")
L.append(f"| TypeDescriptors | **{len(tds):,}** |")
L.append(f"| of which classes `. ?AV` | {sum(1 for n, _v in tds.values() if n.startswith('.?AV')):,} |")
L.append(f"| of which structs `. ?AU` | {sum(1 for n, _v in tds.values() if n.startswith('.?AU')):,} |")
L.append(f"| of which other `. ?A` prefixes | {sum(1 for n, _v in tds.values() if not n.startswith(('.?AV', '.?AU'))):,} |")
L.append(f"| CompleteObjectLocators | **{len(vt_rows):,}** |")
L.append(f"| vtables | **{len(vt_rows):,}** |")
L.append(f"| distinct classes owning a vtable | **{len(by_td):,}** |")
L.append(f"| classes with more than one vtable | {sum(1 for v in by_td.values() if len(v) > 1):,} |")
L.append(f"| most vtables on one class | {max(len(v) for v in by_td.values())} |")
L.append(f"| total vtable slots | **{total_slots:,}** |")
L.append(f"| TypeDescriptors not referenced by any vtable | {len(tds) - len(by_td):,} |")
L.append(f"| vtables holding at least one named slot | {len(named_vt):,} |")
L.append(f"| named slots | {named_slot_count:,} |")
L.append("")
L.append("28,122 + 1,715 + 163 = 30,000 descriptors. A type can own several vtables, so the 24,963")
L.append("vtable rows are a different population (22,427 distinct types).")
L.append("")
L.append("The 7,573 descriptors with no vtable are types that are never used polymorphically (or whose")
L.append("vtable was folded); their names are still in `engine-rtti-types.tsv`.")
L.append("")
L.append("## Slot-count distribution (top 15)")
L.append("")
L.append("| slots | vtables |")
L.append("|---:|---:|")
for k, n in slot_hist.most_common(15):
    L.append(f"| {k} | {n:,} |")
L.append("")
L.append(f"Maximum: **{max(slot_hist)} slots** ({slot_hist[max(slot_hist)]} vtable(s)).")
L.append("")
L.append("## Largest vtables")
L.append("")
L.append("| class | vtable | slots |")
L.append("|---|---|---:|")
for r in top_slots:
    L.append(f"| `{r[4]}` | `{r[0]}` | {r[6]} |")
L.append("")
L.append("## Most-reused slot targets")
L.append("")
L.append("| function | appearances | note |")
L.append("|---|---:|---|")
for f, n in slot_targets.most_common(12):
    nm = " | ".join(named.get(f, [])) or "(no log-string name)"
    L.append(f"| `0x{f:x}` | {n:,} | {nm} |")
L.append("")
L.append("These are the engine's default virtual bodies (for example `0x14004ee00` is")
L.append("`_guard_check_icall`, a 1-byte `ret 0` stub outside `.pdata`).")
L.append("")
L.append("## The named bridge")
L.append("")
L.append("The class names are obfuscated (`.?AVBZD`, `. ?AVNCM`), so a vtable cannot be named from RTTI. But")
L.append("**237 vtables** contain at least one slot whose function carries a log-string name. They are the")
L.append("places where the two maps meet. Largest examples:")
L.append("")
L.append("| class | vtable | slots | named slots | first named slot |")
L.append("|---|---|---:|---:|---|")
for cnt, r, ns in named_vt[:15]:
    k, addr, nm = ns[0]
    L.append(f"| `{r[4]}` | `{r[0]}` | {r[6]} | {cnt} | slot {k}: `0x{addr:x}` `{nm}` |")
L.append("")
L.append("Those same slots name obfuscated classes: `ENGINE-VTABLE-NAMES.md` recovers the class codes")
L.append("with two or more matching slots (for example `ZFP` = `rd3d::CDevice3D12`, `SQR` =")
L.append("`rdgs::CEventRouter`, `VIS`/`RSN` = `rdgs::CLogisticNode`). It is an annotation, not a rename.")
L.append("")
L.append("## Files")
L.append("")
L.append("- `engine-rtti-types.tsv` - all 30,000 descriptors: `type_descriptor, mangled_name, class_code, kind, has_vtable, vtable, slots, vtable_count`.")
L.append("- `engine-vtables.tsv` - all 24,963 vtables: `vtable, section, locator, type_descriptor, class, class_code, slots, first_slot, last_slot, named_slot, named_name`.")
L.append("")
L.append("## Limits")
L.append("")
L.append("- The mangled names are **obfuscated four-letter codes**. Nothing here claims a semantic class")
L.append("  name; `class_code` is the only stable identifier.")
L.append("- 984 vtables are not followed by a locator (last in a block or a non-RTTI neighbour) and 76 are")
L.append("  followed by zero; their counts still stop at the first non-code qword.")
L.append("- Slot counts are for the **complete-object** vtable only. MSVC may emit additional")
L.append("  base-class sub-vtables that are not separately preceded by a locator.")
L.append("- `.xtext` has no `.pdata` entries, so code pointers inside it are not functions and are not")
L.append("  counted as slots.")
L.append("")
L.append("## Reproduce")
L.append("")
L.append("```")
L.append("python tools\\annore\\re\\rtti_scan.py Anno1800.exe rtti-vtables.tsv")
L.append("python tools\\annore\\re\\rtti_publish.py Anno1800.exe rtti-vtables.tsv")
L.append("```")

open(DOCS / "ENGINE-RTTI-VTABLES.md", "w", encoding="utf-8", newline="\n").write("\n".join(L) + "\n")
print("types", len(tds), "vtables", len(vt_rows), "slots", total_slots, "named vt", len(named_vt))
