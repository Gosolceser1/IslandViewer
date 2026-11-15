"""Render the machine-read registry into the docs (TSV + Markdown), so no row is retyped by hand.

Usage:
    python render_registry_doc.py <phoenix-machine.tsv>

The input is produced by verify_phoenix_frame.py.
"""
import collections
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[3]
DOCS = ROOT / "docs" / "anno1800" / "engine"
src = sys.argv[1]
rows = [l.rstrip("\n").split("\t") for l in open(src, encoding="utf-8")][1:]


def family(name):
    if name.startswith("Phoenix::"):
        return "Phoenix"
    if name.startswith("Storm::"):
        return "Storm"
    return "root"


fam = collections.Counter(family(r[3]) for r in rows)
groups = collections.Counter()
for r in rows:
    if family(r[3]) == "Storm":
        groups[r[3].rsplit("_", 1)[0].replace("Storm::STORM_EAL_ID_", "")] += 1

with open(DOCS / "engine-phoenix-registry.tsv", "w", encoding="utf-8", newline="\n") as fh:
    fh.write("order\tframe_offset\tid\tname\tstring_address\tfamily\n")
    for r in rows:
        fh.write(f"{r[0]}\t{r[1]}\t{r[2]}\t{r[3]}\t{r[4]}\t{family(r[3])}\n")

L = []
L.append("# Storm / Phoenix module registry (name → id)")
L.append("")
L.append("The engine builds a **155-entry `{ u32 id; u32 pad; char* name }` table** during static")
L.append("initialisation and inserts every record into a hash map. Both the table and the bitmap are read")
L.append("from `Anno1800.exe`; nothing here comes from a naming convention.")
L.append("")
L.append("## Where it is built and consumed")
L.append("")
L.append("| | |")
L.append("|---|---|")
L.append("| builder | `FUN_1400010b0` — `0x1400010b0`, `.pdata` body `0x1400010b0..0x140001f74` (3,780 B) |")
L.append("| record array | 155 × 16 B at `rsp+0x20 … rsp+0x9c0` (frame: `push rbp`; `lea rbp,[rsp-0x8d0]`; `sub rsp,0x9d0`) |")
L.append("| consumer | `FUN_140073db0` — inserts each record into the map |")
L.append("| hash | **FNV-1a 64 on the 4-byte id**: `h = (h ^ b) * 0x100000001b3`, basis `0xcbf29ce484222325` |")
L.append("| map state | buckets `0x1462bd3a8`, sentinel `0x1462bd398`, bucket mask `0x1462bd3c0`, count `0x1462bd3a0` |")
L.append("")
L.append("The builder writes each record as **id first, name second**:")
L.append("")
L.append("```")
L.append("0x1400010c1  c7 44 24 20 00 00 20 41   mov dword [rsp+0x20], 0x41200000   ; id  = Storm")
L.append("0x1400010c9  48 8d 05 58 d6 04 05      lea rax, [rip+0x504d658]          ;     = 0x14504e728")
L.append("0x1400010d0  48 89 44 24 28            mov qword [rsp+0x28], rax          ; name= \"Storm\"")
L.append("```")
L.append("")
L.append("so the record at a frame offset `off` is `{ id @ off, name @ off+8 }`, 16-byte stride.")
L.append("")
L.append("## Verification — two independent methods")
L.append("")
L.append("| method | input | result |")
L.append("|---|---|---|")
L.append("| A. decompiler text | `session.decompile('1400010b0')`, pair each `uStack_<n> = 0x<id>` with the next `puStack_<n> = &UNK_<va>`, resolve the string bytes | 155 entries |")
L.append("| B. machine code | Capstone over the `.pdata` body: 4-byte immediate stores = ids, 8-byte stores from `lea reg,[rip+str]` = names, frame-relative offsets normalised (`[rbp+d]` → `d+0x100`) | 155 entries |")
L.append("")
L.append("**Agreement: 155/155 ids and 155/155 names.** (Method A initially mis-resolved the final")
L.append("name because that store uses `uStack_10`, not `puStack_10`; the raw byte read at `0x14504fe98` is")
L.append("`Storm::STORM_EAL_ID_DEBUG_DEFAULT`, which is what method B reports and what the TSV holds.)")
L.append("")
L.append("The first two machine checks attempted earlier failed for a now-understood reason and their")
L.append('apparent "shift by one" was an artefact: the stores are **RBP-relative**, not RSP-relative, and the')
L.append("record layout is id-then-name. Both facts are visible in the instruction dump above.")
L.append("")
L.append("## Composition")
L.append("")
L.append("| family | entries |")
L.append("|---|---:|")
for k in ("Phoenix", "Storm", "root"):
    L.append(f"| {k} | {fam[k]} |")
L.append("| **total** | **155** |")
L.append("")
L.append("The 132 Storm entries are the engine's **EAL (engine abstraction layer) ids**, grouped by")
L.append("id range:")
L.append("")
L.append("| id prefix | group | entries |")
L.append("|---|---|---:|")
order = [
    ("0x41201000", "GENERAL"), ("0x41202000", "ENGINE"), ("0x41203000", "OBJECT"),
    ("0x41204000", "SESSION"), ("0x41205000", "GROUP"), ("0x41206000", "PLAYER"),
    ("0x41207000", "PEER"), ("0x41208000", "VOICE"), ("0x41209000", "VIDEO"),
    ("0x4120a000", "TRANSPORT"), ("0x4120b000", "BANDWIDTH"), ("0x4120c000", "STREAMPACKER"),
    ("0x4120d000", "PUNCH"), ("0x4120e000", "RELAY"), ("0x4120f000", "CONTROLLERS"),
    ("0x41210000", "DOTNET"), ("0x41211000", "AAS"), ("0x41212000", "THREADPOOL"),
    ("0x41213000", "SERVERCOMMON"), ("0x41214000", "GRO"), ("0x412f8000", "TEST/SAMPLE/TOOL/DEBUG"),
]
counts = collections.Counter()
for r in rows:
    if family(r[3]) != "Storm":
        continue
    v = int(r[2], 16)
    for pref, label in order:
        base = int(pref, 16)
        # THREADPOOL has two ids in 0x41212xxx; TEST family starts at 0x412f80d3
        if label == "THREADPOOL":
            if 0x41212000 <= v <= 0x41212200:
                counts[label] += 1
                break
        elif label == "TEST/SAMPLE/TOOL/DEBUG":
            if v >= 0x412f0000:
                counts[label] += 1
                break
        elif base <= v < base + 0x1000:
            counts[label] += 1
            break
for pref, label in order:
    L.append(f"| `{pref}` | {label} | {counts[label]} |")
L.append("")
L.append("`Phoenix::Graffiti` appears twice (`0x41800800`, `0x41808000`) - both records exist, and the map")
L.append("keys on the id, so both survive. `0x41800300 Phoenix::Rendering` is the subtree the renderer sits")
L.append("under.")
L.append("")
L.append("## The full table")
L.append("")
L.append("`engine-phoenix-registry.tsv` holds the same data as columns")
L.append("`order, frame_offset, id, name, string_address, family`.")
L.append("")
L.append("| # | id | name |")
L.append("|---:|---|---|")
for r in rows:
    L.append(f"| {r[0]} | `{r[2]}` | `{r[3]}` |")
L.append("")
L.append("## Limits")
L.append("")
L.append("- The ids are opaque 32-bit registry keys. The `0x4120n00m` / `0x4180n00m` shape is an")
L.append("  observation, not a decoding rule; no consumer that interprets the bits has been read.")
L.append("- `Storm` here is the *name in the table*. That it is Ubisoft's networking/EAL middleware is")
L.append("  supported by the group names (`SESSION`, `PEER`, `TRANSPORT`, `RELAY`, `VOICE`, `VIDEO`), not by")
L.append("  an external symbol.")
L.append("- The builder is reached from static initialisation; nothing in this document depends on a")
L.append("  running game.")
L.append("")
L.append("## Reproduce")
L.append("")
L.append("```")
L.append("# A - decompiler text (needs the Ghidra project)")
L.append("ghidra.ps1 --project ghproj_fxo py-query --expr \"print(session.decompile('1400010b0')['code'])\"")
L.append("python tools\\annore\\re\\phoenix_table.py Anno1800.exe phoenix_reg.c phoenix-table.tsv")
L.append("")
L.append("# B - machine code (no Ghidra, reads the exe bytes)")
L.append("python tools\\annore\\re\\verify_phoenix_frame.py Anno1800.exe engine-phoenix-registry.tsv out.tsv")
L.append("python tools\\annore\\re\\render_registry_doc.py out.tsv")
L.append("```")

open(DOCS / "ENGINE-PHOENIX-MODULES.md", "w", encoding="utf-8", newline="\n").write("\n".join(L) + "\n")
print("rows", len(rows), "families", dict(fam), "groups", {k: counts[k] for _p, k in order})
