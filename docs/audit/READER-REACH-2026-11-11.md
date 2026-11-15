# Do the readers reach their data in the shipped files?

Game: both        Topic: audit
Status: current
Last verified: 2026-11-11 (doc)
Supersedes: -        Superseded by: -

Date: 2026-11-11. Two games, checked separately:
`C:\Program Files (x86)\Steam\steamapps\common\Anno 1800\maindata` and
`C:\Program Files (x86)\Steam\steamapps\common\Anno 117 - Pax Romana\maindata`.

This answers stage 1 and 2 of the delivery trace (`AGENTS.md`, "End-to-End Native
Data-to-Rendering"): *does the reader ever read the resource, and does it read all of it.* It does
not claim anything about rendering.

## 1. Verdict

| layer | Anno 1800 | Anno 117 |
|---|---|---|
| archive index (`file.db` / `file_h.db`) | **reaches** | **reaches** |
| `.rda` member reader | **442,067 / 442,067 files read OK, 0 failed, 80.6 GB** | **429,641 / 429,641 files read OK, 0 failed, 173.9 GB** |
| FileDB document reader (material sets, XML) | **20 sets / 527 materials** | **17 sets / 382 materials** |
| install/profile detection | **reaches** | **REFUSED — no 117 profile exists** |
| island reader (`.a7m`, `rd3d.data`, mesh/height/tint pages) | **reaches — 301/301 islands** | **never reached**: refused before the first read |
| terrain/prop/scene readers | **reach** (301/301 island audit) | **never reached** (same gate) |

The 117 archive and document layers work; every **island-level** reader is stopped by one line of
profile code, not by a format problem.

## 2. Why 117 is refused — the exact gate

`src/IslandEditor.Core/Games/GameProfiles.cs:43`:

```csharp
public static IReadOnlyList<GameProfile> All { get; } = new ReadOnlySingleElementList<GameProfile>(Anno1800);
```

So `GameInstall.TryDetect` (`GameInstall.cs:34-37`) can only ever match Anno 1800, and every caller
of `GameInstall.Detect` (island geometry/data/reference/scale/water audits, corpus, dump, packer,
port validator, linkage, sessions, manager/name catalogues, streaming, placement CSV, viewer
session, editor level audit — `EditorLevelAudit.cs`, `IslandCorpus.cs`, `IslandDataAudit.cs`,
`IslandDump.cs`, `IslandGeometryAudit.cs`, `IslandPacker.cs`, `IslandPortValidator.cs`,
`IslandReferenceAudit.cs`, `IslandScaleAudit.cs`, `IslandWaterAudit.cs`, `LinkageAudit.cs`,
`ManagerCatalog.cs`, `NameCatalog.cs`, `SessionAudit.cs`, `StreamingSequence.cs`,
`ViewerSession.cs`, `Program*.cs`) throws before reading a byte.

Measured, not inferred:

```
SequenceCore --island-audit "C:\...\Anno 117 - Pax Romana" <csv>
exit -532462766
Unhandled exception. System.IO.IOException: This folder does not hold the archives of any
supported game (Anno 1800).
   at IslandEditor.Core.Games.GameInstall.Detect(String folder) in .../GameInstall.cs:line 29
   at IslandEditor.Sequence.IslandGeometryAudit.Run(...) in .../IslandGeometryAudit.cs:line 130
```

There is no 117 `GameProfile`, no 117 `GameInstallEvidence`, and no 117 entry in `GameProfiles.All`.
The 117 data is reachable — `--find` and `--extract` open 117's `file_h.db` and read its `.rda`
members — but no island reader is wired to it.

## 3. Anno 1800 — measured

- `--verify-all` (index + every `.rda` member read and checksummed):
  **files 442,067  ok 442,067  failed 0  bytes 80,587,678,611** → `%TEMP%\opencode\readers\index-1800.csv`.
- `--island-audit` (all islands, no filter): **301/301, 300 PASS, 1 allowed `_benchmark` fixture** →
  `%TEMP%\opencode\terr\island-audit-gate1.csv` (recorded in `RUNTIME-DELIVERY.md`).
- material sets: **20 sets / 527 materials**, every `Repetition` and `AlphaSharpness` present,
  mine to cross-reference in `MATERIAL-SET-CROSS-REFERENCE.md`.

Reader-audit batch, all `exit 0` (`%TEMP%\opencode\readers\summary-1800.txt`):

| audit | measured |
|---|---|
| `--archive-files` | **PASS, every archive family is classified** (1 documented unknown) |
| `--island-refs` | 104 fields carry a game path; **98,318 occurrences have no reader** ← the real class-1/7 list |
| `--scale-audit` | 2,181,668 prop instances, 0 non-finite; 93,195 objects, 45,813 with a shipped scale, 0 unparsable |
| `--water-audit` | 521 River splines / 8,217 knots (500 with `WaterColor`), 2,010 other paths, 0 malformed |
| `--sessions` | 93 templates / 176 elements, 0 missing; 301 island infos, 0 missing |
| `--editor-level-audit` | 301 islands, dimensions vs `GridWidth*UnitScale` match on 301 |

The `98,318` figure is the one that matters for "does every reader reach its data": those are
references the shipped files make that no reader consumes. They are itemised in
`island-refs-1800.unresolved.csv` and must be classified one by one (stage 1 or stage 7), not
counted as delivered.

### 3.1 What the 98,318 are (parsed from the same census)

`250,907` reference occurrences are followed by a reader; `98,318` are not. The census already
carries the reason and the code line for every unfollowed field:

| family / ext | unfollowed fields | occurrences |
|---|---:|---:|
| `.cfg` → `.png` (AO, height, wind masks) | 10 | 29,506 |
| `.cfg` → `.rdm` (animation clips + cloth) | 2 | 22,446 |
| `.cfg` → `.psd` (model + decal materials) | 17 | 21,622 |
| `.prp` → `.psd` | 8 | 15,026 |
| `.prp` → `.png` | 8 | 5,899 |
| `.cfg` → `.prp` (decal detail templates) | 1 | 3,483 |
| `materialset.xml` → `.png` / `.psd` | 4 | 336 |

The five largest single gaps, each with its class:

| occurrences | field | class |
|---:|---|---|
| 21,459 | `Config/Models/Config/Animations/Config/FileName` `.rdm` | 5/8 — named, never drawn (`ObjectConfig.cs:74-81`) |
| 17,483 | `cSeparateAOTex` `.png` | 8 — model shader has no separate-AO input |
| 13,438 | `Prop/Materials/Material/cPropNormalTex` `.psd` | 7 — resolved for some types only, never bound by the model decode |
| 7,705 | `cHeightMap` `.png` | 8 — model shader has no parallax path |
| 7,665 | `cWindRippleTex` `.psd` | 8 — no wind pass |

And the material-set gaps measured here agree with the 20-set table in
`MATERIAL-SET-CROSS-REFERENCE.md`: `SlushDiffuseTexture` / `SlushNormalTexture` /
`SlushHeightTexture` at 101 occurrences each plus `SubSurfaceTexture` at 33 — **336 references with
no consumer**, which is class 8, not a missing file.

## 4. Anno 117 — the archive layer, measured

117 ships a different index (`file_h.db`, no `file.db`) and named `.rda` archives, and the reader
handles it: `GameFileDatabase.cs:46,247,372,445,476` records the 117-specific record shapes
(absent `Flags`, absent `ArchiveFileIndex`, absent `Position/CompressedSize/UncompressedSize`,
UTF-16 path keys).

Measured on the real install:

| query | result |
|---|---|
| `--find <117> "material_sets/"` | **17** sets, all extracted and parsed |
| `--find <117> ".a7m"` | **669** entries (contains `.a7m`, `.a7me`, `.a7minfo`) |
| `--find <117> "rd3d.data"` | **145** island bundles |
| `--verify-all <117>` | **PENDING** — `%TEMP%\opencode\readers\verify117.log` |

So 117's islands are the **same container family** as 1800's (`.a7m` + `rd3d.data` + `.a7minfo`),
which is why the refusal in §2 is a profile gap and not a reader gap.

## 5. Anno 117 — data and shader facts, established from 117 only

Nothing here is carried from 1800. Each line was read from 117's files or 117's shipped shader
source (`reference/shaders/117/data/shaders/`).

**Material sets: 17 sets / 382 materials.** `ShaderType` distribution: `0` × 10 sets (all
`roman_*` + `default`), `1` × 1 (`egypt_materialset_01`), `2` × 6 (all `celtic_*`).

Schema differences against 1800's material-set document:

| field | 1800 | 117 |
|---|---|---|
| `SubSurfaceTexture` / `SubSurfaceTiling` / `SubSurfaceDistortion` / `SubSurfaceDepth` | present | **absent from every 117 set** |
| `DisplacementAdd` / `DisplacementCeil` / `DisplacementFloor` | absent | **present (117 only)** |
| `ImportLabel` | absent | **present (117 only)** |
| `VegetateNormalTexture` / `VegetateTransitNormTexture` | absent | **present (117 only)** |
| `VegetateDiffuseTexture` | present | present |
| `Slush*`, `Cliff*`, `Grit*`, `Repetition`, `AlphaSharpness`, `<Type>` | present | present |

**Shader differences that would make a carried-over implementation wrong:**

| item | 117 | 1800 |
|---|---|---|
| bake alpha blend | `BlendSplatSmooth` (`functions.fxh:2299-2306`) = `smoothstep(BlendSplat(f))` = `3f² − 2f³` | `BlendSplat` only |
| where it is used | `terrain_baking.fx:579, 685, 819` | — |
| splat parameters | separate `cTrnRepetition`, `cTrnAlphaSharpness`, and a per-splat `splatInfo { Repetition, AlphaSharpness }` (`terrain_baking.fx:48-49,108-109`) | one `float4 cTrnBakeSplatData` (x=id, y=repetition, z=sharpness) |
| UV rule | `texCoord = PositionWS / repetition` (`terrain_baking.fx:559,664,785`) | same |
| `GetGritCoverage` | **identical** formula, `pow(saturate(1 - saturate(|d − N.y|) + t), 16)` (`functions_terrain_internal.fxh:299-306`) | same formula |
| slush layer | **no terrain shader references it** — the only `Slush` hit in 117's terrain source is a comment (`terrain.fx:25`) | material sets declare `Slush*` |

Terrain effect variants shipped by 117 (its own `fx/` directory): `terrain.fx`,
`terrain_britannia.fx` (`ENABLE_BRITANNIA_SHADING`), `terrain_dawn.fx` (`ENABLE_DAWN_SHADING`,
`ENABLE_ISLAND_BORDER_FIX`). Three effects, three `ShaderType` values — but **which value selects
which effect is NOT established** (§6).

## 6. Not established, with the exact next step

1. **117 `ShaderType` → effect mapping.** The 1800 table address is not evidence for 117. The 117
   project exists and opens —

   ```
   ghidra.ps1 --game 117 info
   project ghproj_117   program Anno117.exe   imagebase 140000000
   functions 208560  symbols 210173  strings 1359
   analysis none - the listing holds no instructions, so listing-derived xref/callers/callees are empty
   (xref and callers fall back to an exact PE byte scan; verify disassembles on demand)
   ```

   **Tested and failed, so far:** `searchbytes` for `terrain_britannia` / `terrain_dawn` in the 117
   program → 0 hits; a full-file ASCII scan of `Anno117.exe` → 0 hits; the same scan of
   `Anno1800.exe` for `terrain.fx` → **also 0**, although `ANNO1800-SHIPPED-TERRAIN-EFFECT.md:18`
   records that string at `0x1451f5d18`. The scanner itself is sound (it finds `kernel32` in the
   first 8 MB, and the file is a normal `MZ` PE). So **the effect-path strings are not stored as
   contiguous ASCII in either build** and a raw byte scan cannot find them. The recorded 1800
   result must have come from a decoded-string / pointer-table read, not from a byte search.

   Next step is therefore: find how this build stores/decodes its string table first, then re-run
   the table hunt — not another scan for the literal name.
2. **117 `--verify-all`** — running; the row in §1 stays "gate running" until it reports.
3. **117 island reader parity** — impossible until a 117 `GameProfile` exists; nothing has been
   read, so no claim is made about whether 117's `rd3d.data` matches 1800's field layout.

## 7. What this document does not say

It does not say the 117 renderer matches. The viewer cannot load 117 at all: `Program.RunSession`
accepts only `GameRendererKind.Forward1800` and exits 4 for anything else. 117 parity is currently
a data-layer claim only.
