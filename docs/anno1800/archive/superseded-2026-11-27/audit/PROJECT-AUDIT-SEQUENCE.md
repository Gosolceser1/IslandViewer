# Audit — `src\IslandEditor.Sequence`

Game: 1800        Topic: audit
Status: current
Last verified: 2026-11-07 (mtime)
Supersedes: -        Superseded by: -

Read-only audit of the 47 `.cs` files in `src\IslandEditor.Sequence` (plus the two project
references it depends on: `src\IslandEditor.Core\Data\*` and
`src\IslandEditor.Formats\FileDb\*`). Nothing under `src\` was modified; no depended-on tool was
touched; no debugger was attached.

Scope, as requested: hardcoded game data, invented parsing, and deviations from the decompiled
engine, with priority on **silent mis-parses** and **typed game values**.

---

## 0. Evidence and provenance

Every finding below carries one of these tags:

| tag | meaning |
|---|---|
| **[bin]** | verified in this session against Ghidra output that is on disk: `annore\corpus\named.c` (45 MB, `dumpall … named`) |
| **[shipped]** | verified in this session against a file that ships with the game or is embedded in the project (shader `.fxh`, FileDB schema XML) — read directly |
| **[run]** | verified against a recorded run output quoted in `docs\` or `docs\reference\testings\` |
| **[doc]** | taken from a project note that cites an address I did **not** re-decompile in this session (`.text1` functions are absent from the corpus dump) |

I did not run headless Ghidra or PyGhidra for this audit. Where a claim rests only on a `docs\`
address I say so, so the next agent knows exactly what is second-hand. Addresses in `.text1`
(`0x14f9…`) could not be checked here at all.

### What the binary says about the boot order (first-hand)

`corpus\named.c`, function `boot_load_filedb_and_config` (`0x1400e0db0`, header at line 9827),
body order:

```
9873  FUN_140051850(&uStack_a0,L"maindata/file.db");      CFileTree_Load   -> abort if 0
9887  FUN_140051850(&uStack_a0,L"maindata/checksum.db");  rdgc__CGameClient__CheckFileIntegrity
9890  …asset/assets.xml          LoadXmlByPath
9893  …asset/properties.xml      LoadXmlByPath
9896  …asset/templates.xml       LoadXmlByPath
9899  FUN_140052fe0(&sStack_80,L"maindata/benchmark.rda");
```

**assets → properties → templates is the call order**, and `benchmark.rda` is read after all three.
There is no `engine.ini` read in this function.

---

## 1. Findings

### 1.1 Checks that cannot fail, or test something else

**S-06 · MEDIUM · `StreamingSequence.cs:29` + `:137`** — the 8 MiB page budget does not match the
engine, and the difference is not printed. The engine's residency budget is a hard immediate
`0x5000000` = **80 MiB** on a byte counter that sums **chunk vertex/index/record buffers**
(`0x141ddc1a0`), not decoded document bytes; the eviction is LRU **with a level-aware skip**.
*Source:* **[doc]** `docs\anno1800\engine\ENGINE-STREAMING.md:252-259` (`0x14f993842 CMP dword ptr [RDI+0x24],
0x5000000`), `:244-250` (page size = chunk buffers), `:261-286` (level-aware eviction),
`:539-545` (the note itself calls our 8 MiB "a different number … the *accounting* should match").
*Fix:* the 8 MiB is correctly declared as a **Budget** (not a game value) via
`RenderProvenance.DeclareBudget`, which is the right mechanism — but also declare
`engine.pageCacheBytes = 83886080` so the difference appears in the provenance report, and count
chunk-buffer bytes so the two numbers are comparable.

**S-07 · MEDIUM · `PageResidency.cs:52-83`** — plain LRU. The engine evicts only pages whose level
fails `(baseRes << L) * scale + 0.5 >= 128` and is not the last level, i.e. it *keeps* required
pages under pressure where this cache evicts them.
*Source:* **[doc]** `docs\anno1800\engine\ENGINE-STREAMING.md:261-286`. Acknowledged in `:543-545` but not in the
class comment, which presents plain LRU as "the test stand-in".
*Fix:* state the deviation in the class comment, or implement the level-aware skip from
`Terrain/Levels` + the two island fields.

**S-08 · MEDIUM · `LinkageAudit.cs:109-113`** — a reference that starts with `scene.PageFolder` is
counted "island-local" **without checking that it exists**, so a missing island-local page is never
counted as missing. The audit's exit code (`:179`) only fails on `missing`/`failed`.
*Fix:* `index.TryFind` first; count `local`, `local-missing` and `shared` separately.

**S-10 · MEDIUM · `SessionAudit.cs:178-221`** — `ReadTemplate` reads `MapTemplate/ElementCount`
(line 181) and reports it beside `elements.Count` in the table, but never fails the template when
the two disagree. If the node path `MapTemplate/TemplateElement/Element` were wrong, the audit
would report `elements 0`, `missing 0`, and return 0. No schema covers `MapTemplate`, so nothing
else would catch it either.
*Fix:* fail the template when `elements.Count != ElementCount`.

**S-13 · LOW · `HeightFieldCheck.cs:80-84`, `:231`** — when the engine's size formula disagrees with
the shipped map, the run prints `MISMATCH` and still returns 0 (`samplerOk` only covers the
arithmetic self-test). *Fix:* include the size match in the exit condition.

### 1.2 Silent omissions and silent substitutions

**S-16 · MEDIUM · `IslandSceneLoader.cs:230-232`** — when the `Color` array is shorter than the
instance count, the instance silently gets `Vector4.One`. AGENTS.md: "every omission the viewer
prints must stay labelled `RenderOmission`" — this one is not labelled anywhere.
*Fix:* emit a diagnostic/`RenderOmission` once per document.

**S-17 · MEDIUM · `IslandSceneLoader.cs:226`** — `count = Math.Min(...)` silently truncates the
instance list when the parallel arrays disagree. The comment says "a document inconsistency, not a
value to invent", but the inconsistency itself is never reported by the loader.
*Fix:* record the mismatch (counts + first divergence) before truncating.

**S-18 · MEDIUM · `IslandSceneLoader.cs:485-495` + `IslandAmbient.cs`** — the ambient record exposes
only the local file. Every local ambient document names its parent global ambient
(`<GlobalName>Moderate_Global_03</>`, verified in
`annore\Moderate_01.xml:2`), which the engine loads from
`ambientsettings/global/<GlobalName>.xml`.
*Source:* **[doc]** `docs\anno1800\engine\ENGINE-ATMOSPHERE.md:263-266` and `:621-623`; the path table already has
`AmbientGlobalFolder` and `GameBootSequence.cs:58-61` reads it.
*Fix:* add `GlobalName`/`GlobalPath` to `IslandAmbient`; otherwise no consumer of `IslandScene` can
reach the global ambient document.

**S-20 · LOW · `IslandSceneLoader.cs:591`** — vegetation "Listed" is
`text.Contains(name, OrdinalIgnoreCase)` on `prop_sets.xml`: a substring test, not set membership
(`grass_moderate_01` matches `grass_moderate_011`). *Fix:* parse the document's set names.

**S-21 · LOW · `IslandSceneLoader.cs:720-732`** — `Floats()` drops a trailing non-multiple-of-4
fragment without a word. Same family as S-17.

### 1.3 Typed game values that belong in the profile

**S-28 · LOW · the `.a7m` bundle extension** is typed in eight places: `GameIsland.cs:15`,
`IslandCorpus.cs:31`, `LinkageAudit.cs:32`, `ManagerCatalog.cs:42`, `IslandPacker.cs:34`,
`Program.cs:86,641`. *Fix:* one profile field (`IslandBundleExtension`).

**S-30 · LOW · `IslandSceneLoader.cs:405`** — `RegionOf` hardcodes four content folders
(`graphics|config|shaders|sessions`) as the region marker. It is one candidate in a fallback chain,
so it degrades, but it is a convention with no cited source.

### 1.4 Dead code and duplicated rules

**S-34 · LOW · the `.prp → .brp` fallback** is written three times:
`IslandSceneLoader.cs:316`, `LinkageAudit.cs:120-127`, `IslandPacker.cs:117`. One rule, one place.

**S-37 · LOW · `IslandSceneHeader.cs:5-6`** — "The field names and offsets are the ones the **shipped**
schema declares". The schema it means
(**[shipped]** `src\IslandEditor.Formats\IslandEditor.Formats.FileDb.Schemas.Anno1800Island.Rd3d.xml:2-4`)
says it was *generated by the editor* from the alignment of 93 decoded islands. Field **names** are
game data (they come from the documents' own dictionaries); the **types** are fitted. *Fix:* correct
the wording — AGENTS.md requires the source to be named correctly.

**S-38 · LOW · `IslandPageStreamer.cs:20-29`** — returns the cached `byte[]` by reference (a caller
can mutate the cache), and each decoded page is parsed twice (`IslandPages.cs:110-111` parses for
`Info`, the caller parses again). Correctness is unaffected; cost and aliasing are.

---

## 2. Verified correct — do not re-litigate

These were checked against a shipped file or the binary in this session and are right:

| item | evidence |
|---|---|
| boot read order **assets → properties → templates** | **[bin]** `corpus\named.c:9890,9893,9896`; `GameBootSequence.cs:53-55` uses the *named* fields, so the catalogue order in `GamePathTable` (`templates` before `properties`) does not leak in. |
| 5 bits per material id / alpha, six per u32 | **[shipped]** `include\functions_terrain_internal.fxh:61-68` (mask 31, shifts 0/5/10/15/20/25) and `:79-86` (alphas `/31`). `TerrainMaterialColors.GetCell` and `Dx12Viewer.cs:5458-5466` unpack with the same rule. |
| `MaterialIDs2` = one u32 per ID **block**, `MaterialAlphas2` = one u32 per **texel** | **[shipped]** `functions_terrain_internal.fxh:56` (`texelPos /= matIDBlockSize` before the ID fetch) vs `:77` (alpha fetch at the unscaled position). `TerrainMaterialMap` reads both at those dimensions (`TerrainMaterialColors.cs:15-30`). |
| `.ctt` = `_CTT` + u32 uncompressed size + zlib, `.tmc` = plain FileDB | **[doc]** `docs\anno1800\island\ISLAND-PAGES.md:26-40, 79-84`, all 63 + 26 pages. `IslandPages.cs:39-46, 262-286` matches, including the size assertion. |
| `Vertices`/`Indices` element count = bytes/2 | **[shipped]** `…Anno1800Island.MeshPage.xml:12,14` (`Type="Int16" List="true"`). |
| prop instance arity 3/4/3/4 (Position/Rotation/Scale/Color) and quaternion (x,y,z,w) | **[doc]** `docs\anno1800\island\PROP-MODELS.md:455-471`. Inferred from the documents, not from the binary — say so if it is ever quoted as proof. |
| `Terrain/Levels/None/NodeSizeWS` read as `Int32` | **[shipped]** `…Rd3d.xml:45` (`Type="Int32"`), so `HeightFieldCheck.cs:263` is schema-consistent. |
| default material set `terra_01.xml` when the island names none | **[shipped]** `GameProfiles.cs` last ctor argument; **[doc]** `docs\anno1800\reference\testings\HEIGHT-PAGE-PROOF.md:80` — the engine's `SerializeBinary` default is `L"data/config/engine/material_sets/terra_01.xml"`. `IslandSceneLoader.ReadMaterialSet` also labels the source (`profile default`) in the report. |
| `.ctt`/`.tmc`/`tintmaps` folder names and `<x>x<y>` naming | **[doc]** `docs\anno1800\engine\ENGINE-STREAMING.md:62-71` (the engine's own format strings) — `GameIsland.cs:15` and `IslandSceneLoader.cs:573-595` match. |
| material-set XML dialect `<Name>value</>` | `IslandSceneLoader.Leaf` reads the same dialect byte-for-byte as the extracted ambient **[shipped]** `annore\Moderate_01.xml:1-25`; all 20 shipped material sets parse with it (`docs\anno1800\audit\AUDIT-MATERIALS.md` §4). |
| `HeightPageReader` / `MeshPageReader` reject wrong magic and size mismatches loudly | `IslandPages.cs:262-286`, `:92-112` — no silent fallback. |

---

## 3. Suggested order of work

1. **S-16, S-17, S-18** — silent omissions that reach the viewer today (`Color` default, truncated
   instances, the global ambient the record cannot expose).
2. **S-06, S-07, S-08, S-10, S-13** — make the audits able to fail: the 8 MiB page budget versus the
   engine's 80 MiB, the level-aware eviction, an island-local reference that is never checked, a
   template count that is reported but not enforced, a `MISMATCH` that still exits 0.
3. **S-20, S-21, S-28, S-30** — replace the substring/typed rules with parsed set names, a counted
   fragment, one `IslandBundleExtension` field and a cited region convention.
4. **S-34, S-37, S-38** — one `.prp → .brp` rule, correct the `IslandSceneHeader` wording, and stop
   handing out the cached page array.

No file under `src\` was changed to produce this document.
