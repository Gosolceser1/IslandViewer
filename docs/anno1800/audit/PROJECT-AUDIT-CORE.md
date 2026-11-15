# Audit — `src\IslandEditor.Core` and `src\IslandEditor.Formats`

Game: 1800        Topic: audit
Status: current
Last verified: 2026-11-07 (mtime)
Supersedes: -        Superseded by: -

Read-only audit of invented code, typed-in game data and assumptions that no engine address or
shipped file backs. `src\` was **not** modified; nothing here is a patch. No debugger was attached.

Rule applied (`AGENTS.md`, "Engine code vs game data"): a value may come from a shipped file field, a
shipped shader `file:line`, or a decompiled `address + line`. Anything else is `NOT FOUND` and must be
a neutral default (0 / 1 / identity) plus a `RenderOmission` — never a plausible number.

Finding format, as required:

```
file:line — what it is — engine code (allowed) / game data (must be read) — source or UNKNOWN
```

---

## 0. Evidence actually used

| evidence | how obtained | what it proves |
|---|---|---|
| shipped RDA bytes | `RdaConsole gameindex` / `read` / `find` / `filedb` / `filedb-roundtrip` over `C:\Program Files (x86)\Steam\steamapps\common\Anno 1800` | PROVEN items below |
| raw hex of archive headers | `[System.IO.File]` reads in PowerShell over `maindata\data0.rda`, `data8.rda`, all 38 archives | block/entry layout, block-flag census |
| a shipped island bundle | `data/dlc01/sessions/islands/pool/moderate_3rdparty06_01/moderate_3rdparty06_01.a7m` → `rd3d.data`, `gamedata.data` | rd3d header/block sizes, gameplay block names, FileDB round-trip |
| decompiled corpus | `%TEMP%\opencode\annore\corpus\named.c` + `.index.tsv` (5,121 named functions) | three address→symbol checks in §5.1 |
| repo docs that carry addresses | `docs/anno1800/island/HEIGHT-PAGE.md`, `docs/anno1800/engine/ENGINE-BOOT-ORDER.md`, `docs/anno1800/engine/ARCHIVE-ORDER.md`, `docs/anno1800/audit/AUDIT-MATERIALS.md` | **CITED** only — not re-decompiled in this pass |

**Not done in this pass, stated so it is not assumed:** no Ghidra project was opened, no function was
decompiled. Every engine address quoted below is therefore **CITED** from a repo doc or the corpus
comment, and marked as such. Three addresses *were* checked against the corpus index (§5.1).

---

## 1. Verdict summary

| area | verdict |
|---|---|
| `Formats\Archive` container (RDA V2.2, `file.db`, checksum) | **sound** — every structural constant checked against the shipped bytes; `checksum.db` verifies |
| `Formats\FileDb` (BBDom + schema application) | **sound** — byte-identical round-trip on shipped island documents; schema *types* are inferred from data, not from the engine (§4.1) |
| `Formats\Collections`, `Core\Collections` | **sound** — `[CompilerGenerated]` read-only wrappers (`ReadOnlyArray`/`ReadOnlyList`/`ReadOnlySingleElementList`), no game values |
| `Core\Games` profile tables | **mostly sourced** — the two paths in §2.1 resolve, the unknown profile values are `null` (NOT FOUND), and `DeclareLiterals` puts the remaining literals in the ledger (§2.7). Three comments still cite docs that do not exist (§5.2) |
| `Core\Data` terrain encodings | **mostly proven** (1/256 scale, 5-bit material packing, 16-byte vertex, 8/4/4 block words); two typed scales and two heuristics are not (§3.2–§3.5) |
| provenance ledger | **mechanism is right, coverage is ~0** — 10 declarations in the whole repo, none for the profile values that need it (§2.7) |

Findings by section: §2 has 4 (game data typed in), §3 has 5 (typed values in `Core\Data`),
§4 has 3 (mis-parse risk), §5 has 5 (comments/claims), §6 has 1 (unexercised decoders), §7 has 7
UNKNOWN.

---

## 2. Game data typed in — findings that can change a path or a number

### 2.1 The two profile paths resolve

`UnderwaterHeightMap` is the shipped `…_quarter_0.dds` (the `_0` level of the split-mip ladder),
and `PostEffectsFile` is the shipped `config/engine/posteffects/post/default.pfx` (4,629 B).
`data/config/engine/underwater/underwater.xml` (1,788 B) names the source as
`…underwater_heightmap_quarter.png`; the resolver's `_0.dds` form is the shipped file.

The shader half of the `GameEngineTextureSet` comment is PROVEN:
`data/shaders/fx/water_ocean.fx:117-120` (`SAMPLETEXTURE2D_LOD(cUnderwaterHeightMap, …)`,
`underwaterHeight = underwaterSample.r`, `blurredIslandBorderMask = underwaterSample.b`).

Note the three other engine texture names (`foam01.psd`, `noise_tex_3_16.png`, `noise01.png`) are
**correct as written**: they are the engine's *source* names and the resolvers map them to
`<stem>_0.dds` (`src\IslandEditor.Sequence\IslandSceneLoader.cs:209`,
`src\IslandEditor.Viewer\PropModels.cs:157-166`), which exists for all three. `noise_3d.dds` is
shipped as a `.dds` and exists as written.

### 2.2 `GamePathTable.MaterialSetFile` accepts a full path

`MaterialSetFile` returns a complete path unchanged and prefixes only a bare file name
(`src/IslandEditor.Core/Games/GamePathTable.cs:108-112`), so the 203 islands that store
`Terrain/MaterialSetFileName` as `data/config/engine/material_sets/<set>.xml` resolve. The field is
declared by the shipped schema (`…Anno1800Island.Rd3d.xml:52`).

### 2.3 FileDB accepted versions

```
src\IslandEditor.Core\Games\GameProfiles.cs:12 — AcceptedVersions { 1, 2, 3 } — engine code (a format gate) — shipped instance is v3 only
```

`RdaConsole gameindex` prints `file.db v3` for this install. No v1 or v2 island document was
observed, so accepting 1 and 2 is permissive rather than proven: a v1/v2 document would be decoded
with a schema set derived from v3 documents. Cheap to tighten; no evidence of harm today.

### 2.4 `GameIslandFormats(2, 1)`

```
src\IslandEditor.Core\Games\GameProfiles.cs:23 — new GameIslandFormats(2, 1) — 2 is the shipped magic, 1 is the editor's re-encode level
```

PROVEN for `2`: an island bundle is itself an RDA whose header reads `Resource File V2.2`
(`moderate_3rdparty06_01.a7m`, first 23 bytes). `ArchiveMemberZlibLevel = 1` is **UNKNOWN and
unfalsifiable from bytes**: zlib streams do not record the level used. Its only reader is
`tools\RdaConsole\Program.cs` (`EncodeCtt`), i.e. a re-encode choice, not an engine value; the
comment and the provenance ledger say so (`GameProfiles.DeclareLiterals`).

### 2.5 The provenance ledger covers the profile

`RenderProvenance` is the mechanism (`src\IslandEditor.Core\Data\RenderProvenance.cs:35`,
`DeclareGame`/`DeclareProfile`/`DeclareBudget`/`DeclareConstant`, collision detection). Measured
coverage: **36** `RenderProvenance.Declare*` calls in the repo. `GameProfiles.DeclareLiterals`
(`GameProfiles.cs:48-91`) declares the rd3d word counts, sea level, `TERRAIN_BAKED_TEX_SIZE`, the
re-encode level and every `ShaderID → family` entry, so those literals appear in `provenance.md`.

### 2.6 `ShaderID → family` table: honest about itself, still typed

```
src\IslandEditor.Core\Games\GameProfiles.cs:16-27 — 11 entries {0,1,2,6,7,8,9,14,16,17,18} → ObjectShaderFamily — game data — UNKNOWN
```

The class comment is accurate and should be kept
(`src\IslandEditor.Core\Games\GameObjectShaders.cs:5-8`: "No shipped file contains this table … every
entry below is this project's decoding of the `<ShaderID>` values found in the `.cfg` files, NOT a
value read from the install"), and an unknown id stays `null` → `UnknownShader`. That is the correct
shape. The ids themselves remain unproven; the comment is the only thing standing between this and a
silent invention, so it must not be deleted.

### 2.7 `GameWaterFieldNames`

```
src\IslandEditor.Core\Games\GameProfiles.cs:30 — 5 "engine no file" field names + "cScatteringSunColor" — game data — CITED, not re-verified here
```

The names are shaped like cbuffer members, which is plausible, but the classification
("EngineNoFileFields") is a claim that the *ambient XML* has no field for them. Not re-verified in
this pass. Note that the viewer audit already cites `ENGINE-WATER.md §8.7` for the water cbuffer gaps
(`docs/anno1800/audit/INVENTED-AUDIT.md` §5), and that section does not exist in `docs/anno1800/engine/ENGINE-WATER.md` (grep for
`8.7`: 0 hits) — so neither project currently states where these five names come from. Treat as
**UNKNOWN**, not CITED.

---

## 3. Typed values in `Core\Data` (encodings, strides, enums)

### 3.1 PROVEN — do not re-audit

| item | proof |
|---|---|
| `TerrainHeightEncoding.cs:9` `MeshAndNormalUnitsPerRawStep = 0.00390625` (= 1/256) | `docs/anno1800/island/HEIGHT-PAGE.md:33` — the engine constant `DAT_14550d480 == 0x3b800000` = 1/256; `CoarseHeightSampler.cs:44` asserts it in `HeightFieldCheck.cs:200` |
| `TerrainHeightEncoding.cs:13` `MeshAndNormalRawWorldZero = 32768` | `docs/anno1800/island/HEIGHT-PAGE.md:132` `world = heightRaw/256 − 128` → raw 32768 is world 0 |
| `TerrainMaterialPackEncoding.cs:11-15` 6 slots / 5 bits / 31 | `docs/anno1800/audit/AUDIT-MATERIALS.md` §4 unpacked `MaterialIDs2` independently (6×5-bit per u32) and matched the editor on 301/301 islands; measured here: `MaterialIDs2` = 16,384 u32 = 65,536 B for a 256×256 map at `MaterialIDBlockSize = 2` |
| `NuggetVertexCodec.cs:14` `Stride = 16` | class comment records the proof (30,554-vertex page decodes to unit normals); consistent with `docs/anno1800/island/HEIGHT-PAGE.md` LOD-2 vertex count for the same island |
| `Rd3dBlockMapFormat` 8 / 4 / 4 words per block | **measured here** on `moderate_3rdparty06_01`: `GritMap2` 64×64×8 = 32,768 int16, `SlushMap` 64×64×4 = 16,384, `TintsMap` 128×128×4 = 65,536 — each exactly the decoded attribute length |
| `GameIslandValidation.RequiredGameplayBlocks` (6 names) | **measured here**: all six are direct children of `GameSessionManager` in a shipped `gamedata.data` |
| `ActiveMapGridMaskCodec` 32 cells/word | **measured here**: `Terrain/ActiveMap` 16×16 with `bits` = 64 B = `y · ceil(x/32)` u32 words |

### 3.2 `RootUnitsPerCell = 8` — corroborated, but the name and the parameter names disagree

```
src\IslandEditor.Core\Data\ActiveMapGridMaskCodec.cs:10 — RootUnitsPerCell = 8 — game data (a derived scale) — INFERRED, corroborated
```

Measured: island grid `4096` steps × `UnitScale 0.03125` = **128 world units**; the shipped
`ActiveMap` is **16×16** cells → **8 world units per cell**. So 8 is consistent with the shipped
island. But `IsRootPointActive`/`IsWorldPointActive` take parameters called `rootX`/`rootY` and divide
by 8 — if a caller passes *grid steps* (0…4096) instead of world units (0…128), every point clamps
into the last cell and the mask silently becomes wrong. The class has **0 callers in `src\`**
(grep), so nothing is broken today; the naming is the hazard.

### 3.3 `GameDataUnitsPerRawStep = 1/128` — no source

```
src\IslandEditor.Core\Data\TerrainHeightEncoding.cs:11 — GameDataUnitsPerRawStep = 1f / 128f — game data — UNKNOWN
```

Searched and found nothing: `rg` over `docs\*.md` for `1/128`, `0.0078125`, `GameDataRaw`,
`gamedata raw` (one unrelated hit, `ENGINE-ATMOSPHERE.md:441` blue-noise dither); `docs/anno1800/island/HEIGHT-PAGE.md`
documents only 1/256 for the coarse map and the mesh. The only proven scale in this file is the
1/256 above. `GameDataRawToWorldHeight(0) == 0` is used as an argument in
`src\IslandEditor.Core\Games\GameEngineConstants.cs:7-9` to justify `SeaLevelWorldMetres = 0`; that
argument holds for **any** scale, so it does not corroborate 1/128.

### 3.4 Two encoding heuristics that guess instead of reporting

```
src\IslandEditor.Core\Data\TerrainHeightEncoding.cs:178-214 — InferSampleEncoding — engine code, but it invents thresholds — the typed numbers 49152, 8192, -0.5 have no source
```

`InferSampleEncoding` decides a sample encoding from value ranges (`> 49152`, `<= 8192`, `< -0.5`) and
then has a dead branch: the last two returns are both `GameDataRawUInt16`
(`:209-213`), so the `num4 > 0` test changes nothing. Per `AGENTS.md` the correct behaviour is
`Unknown` + an omission line, not a guess between two scales — a wrong guess here silently changes
every height on the island. `SampleToWorldHeight` and `ResolveCoarseHeightMapEncoding` both fall
through to it.

### 3.5 Typed defaults for shipped fields

```
src\IslandEditor.Formats\FileDb\HeightPageTerrain.cs:169,171 — DefaultScaleFactor = 1f, DefaultQuantBits = 8 — game data with an invented fallback — 1 is the allowed neutral, 8 is not
```

Both fields are shipped (`HeightMap/Deltas/None/ScaleFactor`, `QuantBits`, declared in
`…Anno1800Island.HeightPage.xml`). If absent, `1` is the neutral multiplicative identity (allowed);
`8` is a plausible bit count, i.e. exactly the kind of number `AGENTS.md` forbids. It should be
`NOT FOUND` + omission, or 0 with the omission. (`HeightPageTerrain.Reconstruct` is already honestly
labelled "plausible" at `:96` and `docs/anno1800/island/HEIGHT-PAGE.md:127-128` withdraws the formula — keep that.)

```
src\IslandEditor.Core\Data\TerrainVertexAttributeCodec.cs:10 — DefaultRawUnitScale = 1f / 32f — engine code (a derived unit) — INFERRED, consistent
```

1/32 = `UnitScale` of the shipped island (`0.03125`), i.e. world units per grid step. Consistent, but
it is a *default* for a value the document carries (`Terrain/UnitScale`); a document with a different
`UnitScale` would get normals computed at the wrong scale. Callers should pass the document's value.

### 3.6 Editor-only defaults presented as if they were content

```
src\IslandEditor.Core\Data\RockSurfaceOptions.cs:4 — Strength 0.6, Frequency 8, Angle 90, Seed 1 — invented editor defaults — NOT FOUND
src\IslandEditor.Core\Data\TintDetailOptions.cs:4 — Strength 0.65, Scale 8.0, Seed 1, WhitenSummits — invented editor defaults — NOT FOUND
```

Neither record carries a comment saying it is an editor feature; both are reached from
`Models\SurfaceDetailMaterial.cs:11` and `Models\SurfaceDetailState.cs:32`. If either is ever applied
to a rendered island, it is game content typed in. Either label them "editor-only, never applied to
shipped content" or delete them.

### 3.7 Enums that are pure viewer vocabulary (allowed)

`FileKind`, `GroundObjectKind`, `MeshPageWriteKind`, `GroundSplatCurve`, `GroundCoverageFilter`,
`TerrainHeightSampleEncoding`, `MaterialMapStorageKind`, `GameRendererKind`, `GameId`,
`ObjectShaderFamily`, `FileDbValueType`, `FileDbDocumentKind` — no ordinal is written to a game file,
so the values are engine code. Exception: `FileDbValueType` **is** matched by name in the schema XML
(`Type="Int32"`), so its member names are an interface with the schema files, not with the game.

---

## 4. Silent mis-parse risk

### 4.1 Schema *types* are inferred from data, and the round-trip guard does not validate them

```
src\IslandEditor.Formats\IslandEditor.Formats.FileDb.Schemas.Anno1800Island.*.xml:2-4 — "Generated from the editor's own alignment, over the 93 vanilla islands decoded earlier … (workspace/filedb-port/infer-1800.txt)" — format knowledge — INFERRED from shipped documents, not from the engine
```

The provenance note is honest, but the file it cites **does not exist in this repo**
(`workspace\filedb-port\infer-1800.txt` → absent; `workspace\` holds only `diagnostics\`), so the
derivation is not reproducible from the tree.

What the guard *does* prove (and it is strong): `FileDbDocument.Read` re-serialises every document and
refuses it unless the bytes are identical (`src\IslandEditor.Formats\FileDb\FileDbDocument.cs:63`),
and `FileDbField.Format` refuses a float/text whose text form does not reproduce the original bytes
(`FileDbField.cs:151` for text, `:213` and `:223` for Single/Double). Measured in this pass:

```
OK    gamedata.data: 685,240 bytes, 2,128,411 XML chars, 0 changed, 0 structural, content-identical True, byte-identical True
OK    rd3d.data:   1,334,376 bytes, 2,614,890 XML chars, 0 changed, 0 structural, content-identical True, byte-identical True
2 document(s) decoded, encoded and compared; 0 mismatch(es)
```

What it does **not** prove: that the declared *type* is right. Any byte string round-trips through a
bijective text mapping, so `Int16`-list vs `UInt16`-list, or `UInt8`-list vs `Int8`-list, both pass.
A wrong type is therefore silent in exactly the way `AGENTS.md` cares about — it changes every value
while the guard stays green. Mitigations that would make this provable: cross-check the type against a
shipped consumer (e.g. `Terrain/CoarseHeightMap/map` is `Int16` because the engine's sampler at
`0x141dd8730` reads signed 16-bit — CITED `docs/anno1800/island/HEIGHT-PAGE.md:29-35`), and record the alignment file
in `docs\`.

### 4.2 `FileDbNames.NoneTagId = 1` / `NoneAttributeId = 32768`

```
src\IslandEditor.Formats\FileDb\FileDbNames.cs:7,9 and FileDbDocument.cs:158-166 — a node named "None" is written with tag id 1 / attribute id 32768 — engine code — UNKNOWN
```

`1` is the value `GameFileDatabase` calls `ListId` (`GameFileDatabase.cs:43`) and `32768` is its
`FirstAttributeId`/`StringId` (`:44-45`). So the writer maps a tag literally named `None` onto the id
the *container* uses for "list", and an attribute named `None` onto the id used for "string". No
shipped island document was found that writes a node named `None`, so this is unexercised; if one
appears, the id collision would corrupt the document on write. Needs a comment saying which document
(if any) defines this mapping, or removal.

### 4.3 `GameFileDatabase` resident-record interpretation

```
src\IslandEditor.Formats\Archive\GameFileDatabase.cs:310-316 — memory-resident records: Offset = Position, StoredSize = Size = UncompressedSize, Flags = None, absent ResidentBufferIndex means buffer 0 — engine code — PROVEN
```

Two independent checks: `docs/anno1800/engine/ENGINE-BOOT-ORDER.md:304-310` states the same rules with addresses
(`Flags` bit 2 = resident, absent `ArchiveFileIndex` = 0, absent `ResidentBufferIndex` = 0), and the
RDA-side resident blocks confirm the offset space: `data8.rda` block `flags=4` has entries with
`offset = 0, 5801, …` and `stored = size`, i.e. offsets **into the decoded buffer**, exactly as the
code slices them (`RdaFileSystemReader.cs:60-92`).

### 4.4 8 unidentified bytes in every 560-byte RDA directory record

```
src\IslandEditor.Formats\Archive\RdaDirectory.cs:22,24 and :113-121 — EntrySize 560 = path[520] + 4×int64; bytes 552..559 are never read — engine code — field UNKNOWN, no data lost in what was sampled
```

Measured: bytes 552–559 are `00 ×8` in every record sampled (data0.rda records 0–3, data8.rda
records 0–1 in a `flags=4` block and 0–1 in a `flags=0` block). The 8 bytes are either padding or a
field this install never sets; nothing observed is dropped, but the field is not identified.

### 4.5 Entry path scan stops at the first zero *word*

```
src\IslandEditor.Formats\Archive\RdaDirectory.cs:115-120 — path length = first index where (b[i] | b[i+1]) == 0, stepping 2 — engine code — sound, worth a note
```

A UTF-16 path cannot contain U+0000, so the scan is correct for the shipped encoding, and it matches
the terminator the writer leaves (`ReadEntry` re-derives the same length the writer used, which is why
the round-trip in §4.1 is byte-identical).

---

## 5. Comments and docs that assert more than the code proves

### 5.1 One wrong symbol name in an address citation

```
src\IslandEditor.Formats\Archive\GameFileDatabase.cs:147,179 — "CFileIO_LoadAndHash (0x14009c4b0)" — comment — the address is right, the name is not
```

Corpus check (`%TEMP%\opencode\annore\corpus\named.c.index.tsv`):

```
14007db50  CFileTree_ReadSections          <- GameFileDatabase.cs:182  ✓
140099120  FileDb_ParseFooter              <- GameFileDatabase.cs:182  ✓
14009c4b0  rdsdk__CInOutBinary__ReadFromFile  <- cited as "CFileIO_LoadAndHash"  ✗
```

The **behaviour** the comment claims is corroborated: the corpus header for that function carries the
annotation `/* Loads a file (14009deb0) and computes its MD5. */`. So "the engine hashes `file.db`
while it opens it" stands (CITED); only the symbol name is wrong and should be replaced.

### 5.2 Three citations of documents that do not exist in the repo

```
src\IslandEditor.Core\Games\GameEngineConstants.cs:9 — "docs/GAME-WATER-REGIONS.md §6" — missing file
src\IslandEditor.Core\Games\GameEngineConstants.cs:16 — "docs/GAME-RENDER-INVENTORY.md gap 9" — missing file
src\IslandEditor.Core\Games\GameObjectShaders.cs:5 — "docs/GAME-RENDER-INVENTORY.md gap 5" — missing file
```

`docs\` holds 94 other `.md` files; neither name is among them (checked by listing and by
`Select-String` over `docs\*.md`, 0 hits). The rest of `GameEngineConstants.cs` is a model of the
required behaviour — it marks `SeaLevelWorldMetres`, `ShadowDepthBias*`, `TerrainBakedTexSize`,
`MaxRiverFlowSpeed` as NOT FOUND and uses 0/null — so the three dangling citations are the only defect
there, and they undermine the strongest file in the folder. Either write the two docs or point at the
docs that do carry the addresses (`ENGINE-WATER.md`, `ENGINE-TERRAIN-SURFACE.md`).

### 5.3 `GamePathTable` is largely unread

```
src\IslandEditor.Core\Games\GamePathTable.cs:6 — a 23-field record — engine code — 8 of the 10 fields tested have 0 readers in src\
```

Measured (grep for `.<Member>` outside `GamePathTable.cs`): `PostEffectsFile`, `PostEffectsPattern`,
`ColorGradingPattern`, `SkyCubeFolder`, `TerrainMaterialsFolder`, `EngineGlobalsFile`, `SharedFolder`,
`EngineTextures` = **0 uses**; `ModdedIslandPoolFolder` = 1, `AmbientGlobalFolder` = 2. A field that
nothing reads cannot be validated by running the editor, which is how the two dead paths in §2.1
survived. Unread fields are where invented game data hides.

### 5.4 Fallback index drops the four locale archives

```
src\IslandEditor.Core\Games\GameInstall.cs:15-21 (Archives()) + GameProfiles.cs:12 pattern "^data(?<order>\d+)\.rda$" — engine code — divergence from the engine's 38-archive order
```

The pattern matches `data0…data33` only; the install ships 38 archives (`data0…data33` plus
`de_de0`, `en_us0`, `fr_fr0`, `ru_ru0`) and `file.db`'s `ArchiveFiles` lists all 38 (measured).
`GameArchiveFiles.cs:73` uses `install.Archives()` only when `file.db` is absent, so the normal path
is unaffected; the fallback index is missing every localised file. The pattern is otherwise correct
(it does **not** match `de_de0.rda`, which is the point of anchoring it).

### 5.5 Unused constant

```
src\IslandEditor.Formats\FileDb\FileDbField.cs:62 — private const int ElementChars = 32 — dead — harmless
```

---

## 6. Decoders that the shipped data never exercises

```
src\IslandEditor.Formats\Archive\RdaStoredBytes.cs:9-32 (zlib inflate + decrypt branch) and RdaKeyStream.cs:9-13 (seed 1908874353 = 0x71C71C71, MSVC rand LCG) — engine code — UNPROVEN against bytes
```

Measured census of **every** directory block in all 38 archives (612,148 blocks walked):

| block flags | blocks |
|---|---:|
| `0` (plain) | 5,163 |
| `4` (memory-resident) | 4 |
| `8` (deleted) | 606,981 |
| `1` (compressed) | **0** |
| `2` (encrypted) | **0** |

So on this install the zlib and key-stream paths are never taken by an archive read, and the key
stream's seed cannot be falsified from these files. The only remaining route for those flags is a
`file.db` record whose `Flags` carry bit 0/1 (not enumerated in this pass). Two consequences:

1. `RdaKeyStream` is a hand-rolled `rand()` stream with a magic seed — exactly the shape of code that
   must be labelled unproven. Add the "not exercised by the shipped install; seed unverified" note.
2. The compression branch is the one that would break first on a modded or re-packed archive; a
   round-trip test that *creates* a compressed block would prove it.

`ZipArchiveReader` is fine on this count: it uses the platform `System.IO.Compression.ZipArchive`
(`ZipArchiveReader.cs:47`) rather than a hand-written decoder, and it declares its four pipeline
budgets into the ledger (`:27-30`) — the correct pattern.

---

## 7. UNKNOWN — do not fill in

| question | what was tried | state |
|---|---|---|
| `TerrainHeightEncoding.GameDataUnitsPerRawStep = 1/128` | grep `docs\*.md` for `1/128`, `0.0078125`, `GameDataRaw`; read `docs/anno1800/island/HEIGHT-PAGE.md` end to end (only 1/256 documented) | **UNKNOWN** |
| `NormalMapMeshLodLimit = 5` | counted `AllNormalMapLevels` (base + 4) and `Terrain/Levels` (8) in a shipped rd3d; read `docs/anno1800/island/HEIGHT-PAGE.md` LOD table (5 rows) | **UNKNOWN**, two consistent readings |
| `ModInfoGameVersion = 7`, `IslandContainerGuid = "112140"` | the 34 shipped `modinfo.json` files; `docs\*.md`; grep `src\` for the literal | **UNKNOWN** |
| `ArchiveMemberZlibLevel = 1` | argued from the format: zlib does not record the level | **UNKNOWN, unfalsifiable from bytes** |
| `FileDbNames.NoneTagId = 1` / `NoneAttributeId = 32768` | searched for a shipped document containing a node named `None` | **UNKNOWN**, unexercised |
| the 8 unused bytes of a 560-byte RDA directory record | hex-dumped 8 records across two archives and both flag classes; all zero | **UNKNOWN** field, no data lost |
| the salt heuristic in `GameFileChecksum` (32 hex chars within 4,096 B before wide `checksum.db`) | end-to-end verification (§1) | **works on this install**, generalisation unproven |

---

## 8. What this audit did **not** change

`src\` is untouched. The following are explicitly cleared as engine code, not inventions:

- `Formats\Archive\RdaDirectory.cs:14-24` — 784 / 792 / 32 / 16 / 560 / 520, all re-measured
  against `data0.rda` and `data8.rda` (magic `Resource File V2.2` at 0, first block offset int64 at
  784, block header = flags u32, count u32, stored size i64, entry-array size i64 = count·560, next
  i64).
- `Formats\Archive\GameFileChecksum.cs:46-47,51-140` — the salt scan and the two-stage MD5 formula
  (`md5(hex(md5(file.db)) + "\r\n" + salt)`, `Verify` at `:51`, `Compute` at `:84`, `FindSalt` at
  `:104`), verified against the shipped pair:
  `checksum.db Verified  salt=5443083368c9be33b50e3fdb3a8fa287  expected=5c95022cd1c0dc28055f03187bc14774`.
- `Formats\Archive\RdaFileSystem.cs:47-110` and `GameFileDatabase.cs` — index from `file.db`
  (442,067 live, 606,849 tombstones, 5,278 resident, 38 archives, md5 `4e72cc88…`), and the
  independent archive-directory merge agreeing exactly: 436,789 archive-backed + 5,278 resident =
  442,067 with `stale 0  missing 0` (`docs\anno1800\engine\ARCHIVE-ORDER.md:38-58`).
- `Formats\FileDb\FileDbDocument.cs:63` — the refuse-if-not-byte-identical guard; this is the single
  best defence in either project and should not be relaxed.
- `Formats\Collections\*`, `Core\Collections\*` — `[CompilerGenerated]` read-only wrappers, no game
  values.
- `Core\Common\*`, `Core\Validation\*`, `Core\Performance\*` — not in scope, no game constants seen.
- `Games\GameInstall.cs`, `SteamLibraryGames.cs` — filesystem/Steam discovery; the one game value
  (`SteamAppId 916440`) is corroborated by the shipped `steamapps\appmanifest_916440.acf`, and
  `Bin/Win64/Anno1800.exe` + `maindata` + `data0.rda` all exist as the evidence record says.

---

## 9. Reproduction

```powershell
$game = "C:\Program Files (x86)\Steam\steamapps\common\Anno 1800"
$rda  = "tools\RdaConsole\bin\x64\Release\net10.0\RdaConsole.exe"
$out  = "$env:TEMP\opencode\core-audit"

# install identity, file.db, checksum.db  (v3 / 442,067 / 5,278 / 38 / Verified)
& $rda gameindex $game

# profile paths: which resolve
& $rda gameindex $game data/config/export/main/asset/assets.xml data/config/engine/material_sets/terra_01.xml `
    data/graphics/effects/water/foam01.psd data/graphics/effects/underwater/underwater_heightmap_quarter.dds `
    data/graphics/effects/underwater/underwater_heightmap_quarter_0.dds data/posteffects/default.pfx

# island bundle: rd3d header, block sizes, schema round-trip, gameplay blocks
& $rda filedb           $game "data/dlc01/sessions/islands/pool/moderate_3rdparty06_01/moderate_3rdparty06_01.a7m" $out\isl
& $rda filedb-roundtrip $game "data/dlc01/sessions/islands/pool/moderate_3rdparty06_01/moderate_3rdparty06_01.a7m"
& $rda read             $game "data/config/engine/underwater/underwater.xml" $out\underwater.xml
& $rda read             $game "data/shaders/fx/water_ocean.fx"              $out\water_ocean.fx

# block-flag census and the RDA header constants (PowerShell, read-only)
#   walk int64@784 -> block header (flags u32, count u32, stored i64, array i64, next i64)
#   over every maindata\*.rda  ->  0:5163  4:4  8:606981  1:0  2:0
```

No file under `src\`, no depended-on tool, and no file under `docs\` other than this one was
modified. Extracted documents stay in `%TEMP%`.
