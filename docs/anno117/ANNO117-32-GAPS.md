# Anno 117 — gap register

Game: 117        Topic: audit
Status: current
Last verified: 2026-11-07 (mtime)
Supersedes: -        Superseded by: -
Everything still unknown after the survey, with what would settle it. A gap is not a defect in the
documents: it is a question the shipped files did not answer, recorded so it is not filled in by
guesswork later.

Status key: **OPEN** (no attempt yet), **PARTIAL** (some evidence, not enough), **BLOCKED** (needs
something that does not exist yet).

## Index and checksums

The index now reads: `file_h.db v3 live=429,641 deleted=22,836 archives=42` (see
[READER-PLAN.md](ANNO117-33-READER-PLAN.md)). The gaps below are schema details, not blockers.

| # | gap | status | what would settle it |
|---|---|---|---|
| 1 | What does `ifo_checksum.db` (`3368597954`, 10 ASCII bytes) cover? | PARTIAL | the exe says `[IFO] Failed to find ifo checksum in ifo_checksum.db` (`0x145791570`, referenced at `0x14338b04a` in `FUN_14338a4e0`) — so it is a **keyed lookup**, not a digest of the index. Still unknown: the key. Decompile `FUN_14338a4e0` with types, or xref `maindata/ifo_checksum.db` (`0x145791660`). See [10-GHIDRA.md](ANNO117-10-GHIDRA.md) §3.2 |
| 2 | Why is `file_h.db` 4× smaller than `file.db` while the install is 2× larger? | OPEN | compare record counts per archive and the resident-buffer sections of both indexes |
| 3 | Is the FNV-1a64 path key case-sensitive? | OPEN | no shipped 117 path contains an uppercase character, so the input cannot be varied from data |
| 4 | Does 117 ever emit a record without `Flags`? | **ANSWERED** | yes — `Flags` is absent in 429,300 of 452,477 records and means 0; six distinct attribute sets cover the whole file ([02-INDEX.md](ANNO117-02-INDEX.md) §4) |

### Index details still open (02-INDEX §13)

| # | gap | status | what would settle it |
|---|---|---|---|
| 32 | Why `FileTree` and `PathMap` ship as empty stubs at `0x08D5BDF8` | OPEN | the 117 writer; the reader ignores them |
| 33 | The 1-byte second `0x8000` in each `ArchiveFiles` entry (all `0x00`) | OPEN | one entry's full bytes vs the 1800 shape |
| 34 | Footer word at `-8` is `8`; its meaning | OPEN | the footer reader, once the image is dumped |
| 35 | Is "absent `ArchiveFileIndex` ⇒ archive 0" the **117** engine's rule? | PARTIAL | proven by path prefix + archive bounds on 1,389/1,389; not decompiled |
| 36 | The one live record with `FileName` + `ArchiveFileIndex` + `ModificationTime` and no `Position` (`…/activemapimage.png`) | OPEN | the writer path for generated map images |
| 37 | Why the 12 `benchmark*.a8s\|*` records omit `ModificationTime` and `Flags` | OPEN | same writer path |
| 38 | `Flags & 2` — 0 records, meaning unknown | OPEN | a shipped record with the bit, or the flag reader |
| 39 | What orders `ArchiveFiles` (not alphabetical; `file_browse_patterns` last) | OPEN | the writer; the reader uses document order |
| 40 | Whether the `0x8000` key is a runtime lookup key or only a writer-side hash | OPEN | the reader of the record |
| 41 | Why Σ `UncompressedSize` exceeds an archive's on-disk size (index 40: 18.73 vs 18.07 GB) when only 341 records are flagged compressed | OPEN | the 341 compressed records' inner blocks |

## Formats

| # | gap | status | what would settle it |
|---|---|---|---|
| 5 | Island family (`.a7m`, `.a7minfo`, `rd3d.data`, `gamedata.data`) — does 117 use the 1800 layout? | **ANSWERED** | yes: 145/145 islands load, `SCENE OK` 35/35, the header is 1800's with `TintMapWidth`/`TintMapHeight` absent. [04-ISLANDS.md](ANNO117-04-ISLANDS.md) |
| 6 | `ifo_checksum.db` aside, are there formats with no 1800 counterpart? | **ANSWERED** | 51 extensions; `.prp` is absent, `.lua`/`.a8s` are new, 4,824 extension-less `PHX` files remain unexplained. [03-FORMATS.md](ANNO117-03-FORMATS.md) |
| 7 | `.fxo` container and `GlobalDefines` — same as 1800? | **ANSWERED** | same FileDB v3 effect document, rewritten DX12 schema (42 tags / 48 attributes), all DXIL. [06-SHADERS.md](ANNO117-06-SHADERS.md) |

### Island details still open (04-ISLANDS)

| # | gap | status | what would settle it |
|---|---|---|---|
| 42 | Why 117 is uniformly FileDB v3 while 1800 mixes v1/v2/v3; what 1800's v2 (16-byte footer, `-2`) variant is | OPEN | the 1800 writer; the reader accepts all three |
| 43 | Is 117's `.cfg` prop descriptor a renamed `.prp`? The element sets were not compared field by field | OPEN | parse one 117 `.cfg` against an 1800 `.prp` |
| 44 | 56 Egypt islands name an `.a7me` in `SourceMap` but ship none (dangling reference) | OPEN | the 117 writer, or a shipped island that carries it |
| 45 | `HasMeshArray` / `ActiveMapGrid` bit semantics — the length rules are proven on 1,385 and 145 bitmaps, the meaning is INFERRED | PARTIAL | the reader in the dumped image |
| 46 | Does a 117 island render? Decoding and scene loading are proven; no DX12 run was made | BLOCKED | the unpacking boundary, then the 117 render path |
| 47 | The 28-file `.ctt` difference between `03-FORMATS` (50,576) and `FORMAT-SURVEY` (50,548) with identical totals | PARTIAL | a re-run of the earlier classification pass; artifact, not data |

## Engine

| # | gap | status | what would settle it |
|---|---|---|---|
| 8 | The 117 engine's own FileDB parser (`rdgc::CGameClient::InitRDAFileSystem`) | BLOCKED | a Ghidra project on `Anno117.exe`; no project exists |
| 9 | 117 render path: constant buffers, pass order, shipped constants | BLOCKED | same |
| 10 | 117 island sequencer / load order | BLOCKED | same |
| 11 | Do the 1800 addresses in `tools/annore/apply_types.py` have 117 counterparts? | BLOCKED | recover the 117 types from `Anno117.exe` |
| 12 | The 117 **splat order**: which material composites over which, and the CPU rule that fills `cSplatsBuffer` | **ANSWERED** | material-set **file order**, partitioned `Type==0 && GritEnabled==0` first, then `Type==0 && GritEnabled==1`; `Type!=0` is drawn in neither pass. Decided in `CTerrainTextureBaker` `FUN_1423f2e60` at `0x1423f3214`–`0x1423f33a3` (two walks, stride `0x120`, no sort). `cSplatsBuffer` is only bound by name at `0x1423f249e`; `TerrainBaking_SplatBuffer` has 0 references. Blend state INFERRED. [22-SPLAT-ORDER-117.md](ANNO117-22-SPLAT-ORDER.md) §1 |
| 13 | When does 117 use its built-in default material set `data/base/graphics/library/environment/material_sets/default_materialset.xml`? | **ANSWERED** | it is the **default value** of the `MaterialSetFileName` field key `0x587613a5`, seeded by the header reader `FUN_1423e1c30` (`0x1423e1e57`–`0x1423e1ed8`) and applied by the get-with-default at `0x14820dc93`–`0x14820dca7` when the document lacks the field. `LoadMaterialSet` `FUN_1425fb200` has no fallback of its own. No region/province path exists (NOT FOUND). [22-SPLAT-ORDER-117.md](ANNO117-22-SPLAT-ORDER.md) §2 |

## Shaders

From [06-SHADERS.md](ANNO117-06-SHADERS.md) §9-§11.

| # | gap | status | what would settle it |
|---|---|---|---|
| 24 | The `.fxo` cache-key hashes (`c1`–`c4`, `SourceHash`, `ByteCodeHash`) — none match FNV-1a64 / md5 / sha1 of the path, the source or the bytecode | OPEN | find the producer in `Anno117.exe`; the name block gives no key function |
| 25 | Where the 15 unregistered `posteffect_*` effects are bound (not in the exe literals, not in `enginesettings/*.xml`) | OPEN | the effect-selection path, once unpacked |
| 26 | The full `Type` enum — a mesh-shader slot is inferred from `prototype_mesh_shader.fx`, not proven | PARTIAL | a document with a mesh stage, plus the enum's reader |
| 27 | Population-wide `LocalDefines` distribution | PARTIAL | 60/34,619 full walks (0.17 %); a full walk is 34,619 documents |
| 28 | Why 1800's footer node count exceeds `tags + attrs + 1` in 3 of 5 samples | OPEN | the 1800 writer; 117 is exact on all 60 walks |
| 29 | How the engine selects an `.fxo` for a draw | BLOCKED | Ghidra on `Anno117.exe` |
| 30 | Five `#include`s cannot be resolved from the archive (`ffx_a.h`, `ffx_fsr1.h`, `ffx_cas.h`, `ffx_core_glsl.fxh`, `intrinsics_gl.fxh`) | OPEN | the AMD FidelityFX SDK versions the build used |
| 31 | `windx12` occurs 0 times in the exe (ASCII and UTF-16) — the cache directory name is composed at run time | OPEN | the string builder once unpacked |

## Mods

| # | gap | status | what would settle it |
|---|---|---|---|
| 12 | The exact enabled/disabled predicate (dash prefix?) | PARTIAL | decompile `rdsdk::CModArchive::Init` |
| 13 | Load order across `<game>\mods`, `.ubi`, Documents, mod.io | PARTIAL | the loader log states the paths; the merge order is not proven |

### Blocking everything below it: unpacking

From [07-EXECUTABLE.md](ANNO117-07-EXECUTABLE.md) §10-§11. The binary is protected: entry `0x14C413B60` sits
inside a 265 MB RWX `.didata`, the module/PDB name is `Anno117_prot`, two import layers exist (one
imports `NtMapViewOfSection`, `GetVolumeInformationW`, `ws2_32` by ordinal), and the PE section table
does not match the directories (exception table in `.tls`, imports in `.nidata`, resources in
`.code`).

**What is not blocked:** the literal pool is referenced from real code and functions decompile
([10-GHIDRA.md](ANNO117-10-GHIDRA.md)). `maindata/file_h.db` is loaded at `0x140468ea6`, and
`FUN_14338a4e0` (the `ifo_checksum.db` check) decompiles to 382 lines. **What is blocked:** the call
graph — some `E8 rel32` targets are patched at load, so `xref`/`callees` are empty and a target read
from disk can point outside the image. Until the image is dumped after the TLS callbacks, work is
string-anchored only.

| # | gap | status | what would settle it |
|---|---|---|---|
| 14 | Is `.didata` self-decrypting? Six TLS callbacks sit at `0x1576C7000` | OPEN | dump the image after the TLS callbacks run (or emulate them) and compare the section table |
| 15 | Which import layer is the protection wrapper, and which is the game's? | OPEN | resolve both IATs; the ordinal `ws2_32` layer is not MSVC's |
| 16 | Is `.sdata` packed too? | OPEN | same dump comparison |
| 17 | Where did `CTerrainIsland` and `CMessageQueue` go? 0 occurrences in 117 vs the 1800 anchors | OPEN | once unpacked, BSim against `ghproj_anim`; 918 of 3,435 scope names are shared |
| 18 | What does the `FS` scope prefix mean, and are the 7-8 character `cb*` names truncations? | OPEN | the name block at `0x53AB400..0x6C17400`; compare against 1800's untruncated names |
| 19 | Is `cbTerrainNodeShadowCulled` the 60-byte b1 block (`cbTerrainNode` in 1800)? | OPEN | a live `ReadProcessMemory` of the constant buffer once the offsets are recovered |
| 20 | `cbPerFrame` is absent (0 hits, both encodings) — is it renamed or folded into another block? | OPEN | same live read |
| 21 | Are `.fx`/`.fxm` parsed at runtime by the exported ANTLR3 grammars (`ANTLREffectFileLexerNew`, `ANTLRMaterialParserNew`)? | OPEN | [06-SHADERS.md](ANNO117-06-SHADERS.md) + the export table (562 names) |
| 22 | What fills `maindata/{}{}.rda`, and who reads `ifo_checksum.db`? | OPEN | xref the format string and the `ifo_checksum` name once unpacked |
| 23 | Is `ResidentBufferIndex` still written by 117's index writer? | OPEN | the record walk shows it absent from the dictionary; the writer is not reached |

## Rules for filling a gap

1. Measure it, cite the file and offset, and state the sample size.
2. If the measurement is indirect, mark it `INFERRED` and say what would make it `PROVEN`.
3. Never replace a gap with a plausible number: a value no shipped file states is `NOT FOUND`.
