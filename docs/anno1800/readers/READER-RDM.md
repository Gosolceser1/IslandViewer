# `.rdm` — the prop mesh container

Game: 1800        Topic: readers
Status: current
Last verified: 2026-11-08 (mtime)
Supersedes: -        Superseded by: -

Scope: what `.rdm` is, the full address map of its read path, **which functions are readers and which
are writers**, the 20-byte header, the block framing, the root and `meta` records, the vertex
descriptors — and what the viewer currently does with all of it.

Companions (read them before re-deriving anything here):

- `docs/anno1800/engine/ENGINE-STREAMING.md` §2.3-§2.4 — the reader's validation code and the
  `.rdm` → GPU-mesh path.
- `docs/anno1800/audit/READER-AUDIT.md` §1 — the per-field proof table and the viewer's two defects.
- `docs/anno1800/readers/FORMAT-INVENTORY.md` — population.
- `docs/anno1800/readers/READER-UNREAD-FORMATS.md` §`.rdp` — where the `RDM` magic test lives.

This document adds the one thing those four do not have in one place: the **address map with a
direction verdict per function**, so nobody has to re-decide reader-versus-writer again.

Status: addresses are from the installed `Anno1800.exe` (`sha256 c323fd6b…50da1e7`, image base
`0x140000000`). The field-level claims are reproduced from the two companion documents, which cite
the corpus line for each. **No tool was run to write this file** — it consolidates recorded evidence
and adds the direction table.

---

## 1. What the format carries

| | |
|---|---|
| population | **23,790** files, **1,349,965,932** bytes, 1.68 % of `maindata` bytes (`FORMAT-INVENTORY.md:16`) |
| magic | `RDM` + version byte + `u32 0x14` header size — `52 44 4d 01 14 00 00 00` |
| version | `1` in **730/730** sampled files (`READER-AUDIT.md:69`) |
| root stride | 48 (508 files) or **52** (222 files) — the split is the `0x34` copy cap, §5 |
| `meta` stride | **92** (`0x5c`) in 730/730 |
| element type | `3` in 730/730 |
| descriptor storage types | `{5,6,7}`; interpretations `{0,2,4,6}` |
| `meshInfo` | one record per file, `(1,28)` in 708 files and `(2,28)` in 22 (`READER-AUDIT.md:70-71`); field order is `{start,count,material}` per §7 |

One `.rdm` serves static props, skinned props **and animation clips** — the shipped population
includes clips that are not meshes at all (§9).

## 2. Address map, with a direction verdict

Sizes and degrees are from `engine-functions.tsv` (`body_bytes`, `fan_in`, `fan_out`, direct calls
only).

| role | address | body | fan-in | fan-out | what proves it |
|---|---|---:|---:|---:|---|
| allocator / factory | `0x1442872F0` | 199 | 8 | 0 | called before the parse at `0x141edac80` (`READER-UNREAD-FORMATS.md:307`) |
| **parse entry** | `0x144287460` | 212 | 7 | 3 | copies the caller's bytes into a local vector, calls `0x144287560`, frees (`ENGINE-STREAMING.md:467-469`) |
| **reader** | `0x144287560` | 3,162 | 1 | 16 | `ParseRdm(obj, buffer, size, name)`; byte-wise `'R'`/`'D'`/`'M'` compares (`ENGINE-STREAMING.md:408-425`) |
| per-`meta` handler | `0x144288E80` | | | | called once per element of the `root+0x04` block (`ENGINE-STREAMING.md:457`) |
| blob→material handler | `0x144288F40` | | | | per element of the `root+0x08` block (`ENGINE-STREAMING.md:458`) |
| block framing helper | `0x144284610` | | | | reads **count at `payload-8`** and **stride at `payload-4`** (`READER-AUDIT.md:60`) |
| `meta` decoder | `0x144286700` | 1,246 | 1 | 9 | reads `param_3[0..5]` into `meta+0x44/+0x48/+0x40/+0x60` (`READER-AUDIT.md:59`) |
| descriptor-list reader | `0x144289E70` | | | | copies `count × 0x10` bytes into `meta+0x20` (`READER-AUDIT.md:61`) |
| descriptor size/count | `0x1423A4200`, `0x1423A4140` | | | | `sizeTable[rec+4] * rec+0xC` (`READER-AUDIT.md:61`) |
| semantic matcher | `0x1423A4330` | | | | matches `param_5[0]` against the shader declaration (`READER-AUDIT.md:62`) |
| bounds builder | `0x14239BD60` | | | | mins/maxes of `meta+0x7C…+0x90` (`READER-AUDIT.md:66`) |
| vertex size table | `.xtext 0x1454DAF50` | 10 × u32 | | | `[1,1,2,2,4,4,2,4,8,4]` for ids 0…9 (`READER-AUDIT.md:63`) |
| **root writer** | `0x144288360` | 2,004 | 1 | 9 | writes the container; first stores are the header (`ENGINE-STREAMING.md:50, 380, 586`) |
| **`meta` writer** | `0x144286BE0` | 1,183 | 1 | 6 | writes the same six fields in the same order (`READER-AUDIT.md:59`) |

Two of these are **writers**, and each has exactly **one caller** (`fan_in 1`), while the reader
`0x144287560` also has exactly one — the parse entry. A one-caller write path that produces the same
field set as the one-caller read path is the strongest independent check on the field order, and
`0x144288360` / `0x144286BE0` must never be cited as readers.

**Citation defect carried over from `READER-AUDIT.md:57`.** That line cites
`ENGINE-STREAMING.md:344-358` for the root writer; those lines are now `.tmc` vtable material, not the
`.rdm` writer. The writer's evidence is `ENGINE-STREAMING.md:50` (table row: "`.rdm` **writer** (proves
the container framing)", `*puVar2 = 0x14d4452`) and `:380` ("writes the container. The first four
stores are the header"). The address is right; the line range in the older document is stale.

## 3. Direction — how it was decided

There is **no `doc+0x40` predicate recorded for this chain** — unlike `.tmc`
(`READER-TMC-DIRECTION.md`), where one byte selects the arm. The compiler used separate functions, so
direction here is decided from the call tree and from what each function does to memory, not from a
gate:

- `0x144287460` is called by the prop mesh loader `0x141cd8a30` **immediately after** `FUN_14009deb0`
  returns the file's bytes (`ENGINE-STREAMING.md:473-477`). Bytes go in, an object comes out.
- `0x144287460` copies those bytes into a local vector before parsing
  (`FUN_14428a6e0(&vec, 0, bytes, bytes+size)`), so the parse cannot be writing the caller's buffer.
- `0x144288360` is described by its own stores: "writes the container. The first four stores are the
  header", the first being `*puVar2 = 0x14d4452` (`ENGINE-STREAMING.md:50, 380`).
- `0x144286BE0` stores the same six `meta` fields at `:5141, :5164, :5182` (`READER-AUDIT.md:59`).

**Reader: `0x144287460` → `0x144287560`.** **Writers: `0x144288360`, `0x144286BE0`.** This is a
call-tree classification, not an absence proof: the chain was not scanned for a `+0x40`-style gate, so
if a polymorphic function appears here it must be settled with the opposite-effects predicate, never
with a name.

## 4. Header (20 bytes)

```c
if ((uint)((int)param_2[1] - (int)*param_2) < 0x14) return 0;   // needs >= 20 bytes
uStack_f8 = *puVar4;                    // +0x00 magic + +0x04
uStack_f0 = puVar4[1];                  // +0x08, +0x0C
uStack_e8 = (uint)puVar4[2];            // first payload offset
FUN_144283da0(&uStack_f8, &DAT_145f2e1a0, uStack_f8 >> 0x18, 1);   // swap by the version byte
if ((char)uStack_f8 != 'R') return 0;
if (uStack_f8._1_1_ != 'D') return 0;
if (uStack_f8._2_1_ != 'M') return 0;
if (uStack_f8._4_4_ != 0x14) return 0;  // header size
if ((int)uStack_f0 != 0) return 0;      // +0x08 must be 0
if (uStack_f0._4_4_ != 4) return 0;     // +0x0C must be 4
if (uStack_e8 < 9) return 0;            // first payload offset
```

(`ENGINE-STREAMING.md:410-425`, from `0x144287560`.)

**The byte-order swap is decided by the version byte** (`uStack_f8 >> 0x18`), not by a flag: both
byte orders are legal and the reader handles both. A viewer that assumes little-endian will read a
big-endian file as garbage rather than reject it.

**The format is selected by content, not by extension.** At `0x141edac80` the first three bytes are
tested for `RDM`; anything else goes down the XML/`.rdp` path
(`READER-UNREAD-FORMATS.md:307, 330-333`).

## 5. Block framing

Every block in the file is preceded by two `u32`s:

| field | position | meaning |
|---|---|---|
| count | `payload - 8` | number of elements |
| stride | `payload - 4` | bytes per element |

```c
uVar9 = *(uint *)((ulonglong)(uStack_130._4_4_ - 8) + *param_2);   // count at offset-8
uVar9 = *(uint *)((ulonglong)((uint)uStack_130 - 4) + lVar11);    // stride at offset-4
uVar17 = 0x34;  if ((int)uVar9 < 0x34) uVar17 = uVar9;            // root record, cap 52
uVar17 = 0x48;  if ((int)uVar9 < 0x48) uVar17 = uVar9;            // root+0x00 block, cap 72
```

(`ENGINE-STREAMING.md:427-445`.)

Every read is bounds-checked against the buffer size before it happens, so a truncated file yields an
**empty block, not a crash** (`ENGINE-STREAMING.md:447-449`). A strict reader should prefer to
report the truncation rather than silently produce an empty mesh.

The `0x34` cap is why shipped root strides are 48 **or** 52: a 52-byte root loses nothing, a 48-byte
root is copied whole, and a larger declared stride is truncated to 52.

## 6. Root record and its six block fields

The root record itself is copied to `obj` with the `0x34` cap. Its `+0x00`…`+0x18` fields are
**payload offsets**, each naming a block whose elements are handled separately:

| root field | per element | destination |
|---|---|---|
| `+0x00` | one record, `0x48` cap | `FUN_144283ab0(obj + 0x20, …)` |
| `+0x04` | `FUN_144288E80` (one `meta` record) | parser-owned — this is the mesh list |
| `+0x08` | `FUN_144288F40` (one blob→material record) | parser-owned |
| `+0x0C` | `0x38`-byte record | vector at `obj + 0x90` |
| `+0x10` | `0x40`-byte record | vector at `obj + 0xa8` |
| `+0x14` | `0x38`-byte record | vector at `obj + 0xc0` |
| `+0x18` | `0x160`-byte record | vector at `obj + 0xd8` |

(`ENGINE-STREAMING.md:454-462`.)

Empty block = zero iterations, because the count comes from the block header.

All counts are taken from the block header, so a file with a legitimate zero-length skeleton still
parses.

## 7. The `meta` record (one per mesh)

`meta` is the mesh record. Six of its fields are read by `0x144286700`, and the same six are written,
in the same order, by `0x144286BE0` — which is why the order is trustworthy:

| `meta` field | per-file offset | lands at | engine reader |
|---|---|---|---|
| model name | `+0x00` | — | `param_3[0]` (corpus `:4904`) |
| vertex-id list | `+0x04` | `meta+0x20` (via `0x144289E70`) | `param_3[1]` (`:4940`) |
| index format | `+0x08` | `meta+0x40` (first dword of a 20-byte record) | `param_3[2]` (`:4976`) |
| vertex block | `+0x0C` | `meta+0x44` vertexCount | `param_3[3]` (`:4877-4887`) |
| index block | `+0x10` | `meta+0x48` indexCount | `param_3[4]` (`:4888-4898`) |
| `meshInfo` list | `+0x14` | `meta+0x60` (three dwords per `0xC`) | `param_3[5]` (`:5007`) |

The bounds at `meta+0x1C`/`meta+0x28` come from the record's `+0x1C…+0x30`
(`READER-AUDIT.md:66`), and `meshInfo` is `{start@+0, count@+4, material@+8}` per `0xC` element
(`READER-AUDIT.md:65`).

Full per-field proof, including the corpus line numbers: `READER-AUDIT.md` §1.1.

## 8. Vertex descriptors

The vertex-id list is a container of `count × 0x10` bytes; each 16-byte descriptor is

```
+0x00 u32 semantic      +0x04 u32 type      +0x08 u32 interpretation      +0x0C u32 count
```

and the vertex stride is `Σ sizeTable[type] × count` with

```
0x1454DAF50 = [1, 1, 2, 2, 4, 4, 2, 4, 8, 4]     // ids 0…9
```

so type `3` → 2 B, `5` → 4 B, `6` → 2 B, `7` → 4 B (`READER-AUDIT.md:61-63`).

**The `interpretation` field is not decoration.** `0x1423A4200` selects the per-component converter
from it (`READER-AUDIT.md:76`): interpretation `6` is the packed path, and it is the only one. A
reader that decodes "non-F32 means packed" is right for today's population and wrong for the first
`type 5, interp 2` normal — which already occurs on 129 meshes for the `C4b` colour channels.

## 9. What the viewer does, what it gets wrong, and what is not read

`src/IslandEditor.Viewer/Assets/RdmMesh.cs` (six partial files, from `docs/process/REFACTOR-SPLIT.md`) implements
this reader. The block walk and the field order are **correct**; the defects are in validation and
decode (`READER-AUDIT.md` §1.2):

1. **The packed-normal decode is not gated on `interpretation`.** Correct today (717 meshes are
   `type 5, interp 6`; 4 are `type 7, interp 0`), wrong for interp `2`.
2. **`2f/255f - 1f` has no instruction behind it.** The only packed-vector decoder recovered is
   `2x/127 - 1` (divisor `127.0f` at `0x14550de04`), and it belongs to the `LowPolyData` converter,
   not to this path. **UNKNOWN** — the divisor is a fit, not a fact.

Not read, and known to exist:

- `root+0x14` and `root+0x18`: which is `skin` and which is `metaAnim` is **not established**
  (`ENGINE-STREAMING.md:464-465`).
- **Animation-clip `.rdm`**: files whose `root+0x04` `meta` payload is null. The viewer reports these
  as "RDM not decoded: animation clip, not a mesh" — 17 of the 200 sampled files
  (`docs/anno1800/audit/file-survey-2026-11-07/file-survey.md:265`). Reading them needs the animation
  records decoded; the `0x160`-byte block at `root+0x18` is the candidate, **not proven**, and no
  reader in this project decodes it.
- Materials: the instance record is treated as `Materials[0]` when count/stride do not fit
  (`docs/anno1800/audit/ANNO1800-VIEWER-STANDIN-AUDIT-2026-11-07.md:240`).

## 10. Reproduction

The population numbers are from the shipped archive index:

```
RdaConsole list "<game>"            # 23,790 .rdm, 1,349,965,932 bytes
```

The per-file statistics (version, root stride, `meta` stride, descriptor types, `meshInfo`) were
measured over a **730-file sample** and are recorded in `READER-AUDIT.md:69-71`; they were taken in
an earlier session whose extractor is not in the repository. Re-measuring them needs one pass over
those files and is not part of the viewer's gates.

## 11. Open items

| item | state |
|---|---|
| `root+0x14` vs `root+0x18` = skin vs metaAnim | UNKNOWN |
| animation-clip `.rdm` (`0x160` record) | not decoded by anyone; the viewer rejects them by name |
| packed-normal divisor (255 vs 127) | UNKNOWN; `127` has an instruction, `255` does not |
| the interpretation→converter table for every id | only `6` proven; `1/2/4/5` share `LAB_1423adfd0` per `READER-AUDIT.md:76` |
| whether the engine ever reads an `.rdm` by extension | at `0x141edac80` the format is chosen by content magic; no extension test is recorded there |
