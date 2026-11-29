# Anno 1800 — what we have, what is missing (living ledger)

Game: 1800        Topic: ledger
Status: current
Last verified: 2026-11-29
Supersedes: -        Superseded by: -

Rows from the 2026-11-27 doc consolidation folded in (subsystem index: `../ANNO1800-00-INDEX.md`).

Game: **Anno 1800** only. One table per layer; every row names its evidence or its owner. Update the row, do not
append a new document. Owners: **DS** = the deepseek agent (exe side, `ghidra`), **VW** = viewer work in this
repository (data side and rendering). Last update: 2026-11-29.

## 1. Containers and readers (engine side)

| item | state | evidence / doc | owner |
|---|---|---|---|
| `file.db` → `.rda` (792-byte header, 560-byte members, nested by content) | **HAVE** — proven | `ENGINE-READERS-CATALOG.md` §2, E1–E3; `ANNO1800-01-CONTAINERS-FILEDB.md` §Z (§2, §3.6; 442,067/442,067 `--verify-all`) | DS |
| FileDB v2/v3 (dialect A: `{u32 len,u16 tag,u16 0}`, trailer `-2`/`-3`) | **HAVE** — proven, 3,621 records byte-exact | catalogue §8; `ANNO1800-01-CONTAINERS-FILEDB.md` §Z (§5) | DS |
| FileDB v1 (dialect B: `u16 tag`, LEB128 len, two name tables, `u32` at end-4) | **HAVE** — proven 6/6 samples, both name tables | catalogue §9.1–9.2; `ANNO1800-01-CONTAINERS-FILEDB.md` §Z (§5) | DS |
| root `gamedata.data` opener `0x14072f230` | **HAVE** | catalogue §8 | DS |
| island document `CTerrainIsland::SerializeBinary` `0x141dd6890` | **HAVE** | catalogue | DS |
| typed field readers (string `0x140077b40`, file `0x140077c70`, int `0x1400903e0`, float `0x140090960`, bool `0x140077d90`, float-with-default `0x140099ae0` incl. fixed-point ×1/4096 and `Direction`/`LastDirLogic` deg→rad, child `0x14008c250`) | **HAVE** | `ANNO1800-CFG-CONFIG-DISPATCH-2026-11-27.md` §2, this ledger | DS/VW |
| PseudoXML tag walker (`.cfg` `.prp` `.ifo` `.rdp` `.fc`) | **PARTIAL** — CDATA arm `0x14008dfe0`, escape table `0x14005cee0` (`& < > [ ]` → `&#38; &#60; &#62; &#91; &#93;`), string accessor `0x14008a830` (`+0x91` direction) proven; walker leads in the viewer: tree builder `FUN_14008c860`, tokenizer `FUN_14008eb40` (`PropDescriptor.cs:510-528`), CDATA test `0x14008f00c CMP R15D,0x6` (`GameDocumentReader.cs:479`) | catalogue §10 | DS |
| PseudoXML entity unescaping in the viewer | **NOT NEEDED (data)** — 0 of 7,927 `.cfg`, 3,405 `.prp`, 10,206 `.ifo`, 2,017 `.fc` contain `&#` (`SequenceCore --archive-grep`, 2026-11-27) | this ledger | VW |
| `.rdm` reader | **MISSING (exe)** — reader in obfuscated `.text1`; viewer decodes the format from data (`RdmMesh*.cs`, `RdmSkeleton.cs`) | `READER-RDM.md` | DS |
| PHX record grammar, PNG decoders | **PARTIAL** — PNG path **HAVE**: generic CPU decoder `0x141fa3710` (PNG magic `0x474e5089`, PSB `0x38425053`; refuses DDS), non-DDS path `0x141fa3650` (not decompiled), header reader `0x141fcd480`; PHX **reference/string records HAVE** (§6 template reference CONFIRMED, §9.1 string record CONFIRMED), **property grammar after `0x64`/`0x65` still OPEN**, class descriptor layout **HAVE** (GUID + vtable + classId + size + align, §5.1; `0x145F265D8`/`0x145F2AAB8`); class vtables `0x145F27D10`/`0x145F266F0` are ctor/dtor only and descriptors carry no field table, so the grammar is data-side (INFERRED), header parser `0x1441034c0` confirmed (§4.1) | `ANNO1800-05-TEXTURES-DDS-PNG.md` §3.3; `ANNO1800-21-PHX-UI.md` §4, §6, §9.1 | DS |
| session `vtable+0x68` callback (island document reader) | **HAVE** (2026-11-28) — `CGameSessionLoader` vtable `0x1450bcf80` slot 13 (`0x1450bcfe8`) = `FUN_140709480`; if `+0x250` set, calls slot 49 (`+0x188`, `0x1450bd108`) = `FUN_140709f20`, which iterates serializers `+0x30..+0x38` (each `vtable+0x10`) and handles TLS/`+0x208`. This is the island-document reader driver | `ANNO1800-08-LOAD-SEQUENCE-STREAMING.md` §3.5 | DS |
| `.bfg` version per file | **HAVE** — 7,839 v2/v3 (302.9 MiB) + 46 v1 (0.2 MiB) by trailer; content = baked voxel lighting (`Occlusion`, `Irradiance*`, `Voxel*`, `DamageImpacts`) + `LowPolyData` (mesh, materials, texture sets, pre-packed atlas) per file; `.cfg` holds the object config, `.bfg` the baked data (7,848 pairs) | catalogue §15, this ledger | DS |
| `file.db` index + override (newest copy) | **HAVE** | `ANNO1800-01-CONTAINERS-FILEDB.md` §Z (§4, `--latest-audit` stale 0) | DS |
| `file.db` entry per-field decoder in the exe | **HAVE** (2026-11-28) — `CArchive_ReadDirectory` `FUN_14007e480` builds the 0x38 entry at stack base `rbp-8`: field writes `0x14007e806` (+0x00 `ArchiveFileIndex`), `0x14007e809` (+0x08 `Position`), `0x14007e80d` (+0x10 `CompressedSize`), `0x14007e811` (+0x18 `UncompressedSize`), `0x14007e815` (+0x20 auxiliary), `0x14007e819` (+0x28 `Flags`), `0x14007e821` (+0x2c), `0x14007e81d`/`0x14007e82c` (+0x30); consumed via `lea r8,[rbp-8]` → `call 0x14009f700`; format/index/reader also HAVE | `ANNO1800-01-CONTAINERS-FILEDB.md` §3.2, §3.4 | DS |
| `checksum.db` layout | **HAVE** (2026-11-28) — `checksum.db = lower_hex(md5(lower_hex(md5(file.db)) + "\r\n" + SALT))`, SALT `5443083368c9be33b50e3fdb3a8fa287` (exe file offset `0x5054758`); shipped check: inner `4e72cc883480ea26b719089537dd6981`, outer `5c95022cd1c0dc28055f03187bc14774` = the 32-byte file. `file.db` is the loose 589,185,296-byte file; loader `0x1400e0db0`; verifier `FUN_1400e0450` (salt `0x145055158`, MD5 init/update/final, compare `FUN_14004e920`) | `ANNO1800-01-CONTAINERS-FILEDB.md` §8 | DS |
| imageinfos.dat key names | **HAVE (key) / mapping boundary** (2026-11-28) — key = **FNV-1a64(full shipped path, forward slashes, extension preserved)**; all 442,067 shipped paths × 10 spellings matched **422 of 9,558 IDs** exactly (e.g. `.../_gamedata/.../mapimage.png`, `data/ui/credits/logo_bink.png`). The other **9,136** have no match under any tested spelling (no file-backed path; runtime/generated or other variant, INFERRED); they are **valid metadata** (tag `0x404001`, formats 28/88, non-zero sizes — not placeholders); size is exactly `w*h*4` (format 28) or `w*h*3` (format 88), base level only, on all 9,558 records. Viewer maps the 422 and must report the rest `NOT FOUND`; no fallback | `ANNO1800-01-CONTAINERS-FILEDB.md` §8.5 | DS |
| `2052503.sp` | **NOT FOUND** (unknown container; 2026-11-28) — 409 B, 12-byte header (`0x18d`, `0`, `0x732f`), 397-byte high-entropy payload with zero tail; zlib, raw deflate, LZMA, bzip2 and raw LZ4 at offsets 0–19 all failed; no reader string | `ANNO1800-01-CONTAINERS-FILEDB.md` §8.2 | DS |
| per-extension loader for `.dds`/`.rdp`/`.ifo` | **HAVE readers** — `.dds` `0x141db9090` (DDS path); `.ifo`/`.rdp` are PseudoXML families parsed by the shared reader (24,262/24,643 = 98.5 %, `.ifo`/`.cfg`/`.prp` 21,538/21,538; 381 failures are binary/HTML); remaining gaps are downstream consumers, not the extensions | `ANNO1800-05-TEXTURES-DDS-PNG.md` §6.5; `ANNO1800-02-PSEUDOXML.md` §0 | DS |

## 2. `.cfg` object configs

| item | state | evidence | owner |
|---|---|---|---|
| ConfigType table (31) `0x145f047c0`, list reader `0x141c98090`, factory `0x141e5a9f0`, base serializer `0x141c96fc0` | **HAVE** | dispatch doc §1 | VW |
| per-type serializers | **HAVE 21 proven + 6 inferred** (DECAL added 2026-11-28); field lists cover every shipped tag for 20 types (7,927 files, 261,955 nodes) | dispatch doc §2, §2a | VW |
| viewer loads `.cfg` through the engine table | **HAVE** — 7,927/7,927 output-identical, frame identical | dispatch doc §2a | VW |
| MODEL, CLOTH, BILLBOARD serializers | **HAVE** (2026-11-28) — MODEL derived `0x141cb04b0` + base `0x141c99d40`; CLOTH `0x141c931b0` (vtable `0x1451efdf0` slot `+0x38`, fields `Name`/`FileName` + `AdaptTerrainHeight`/`UniqueSimulation`/`AllowLocalWind`/`LocalWindDirection`/`WindStrength`/`Gravity`/`LineSize`/`CollisionIndex`); BILLBOARD `0x141c8ea80` (vtable `0x1451f0258` slot `+0x38`, `Name +0x78`, `Points` `+0x98`/count `+0xa0` with `Pos%d.x/.y/.z`/`Size%d`/`Tex%d.xyzw`, `Colors` `+0xd0`/count `+0xd8`); both **live engine-side** (ctors `0x141c92fb0` / `0x141c8e680`, pools `0x141f155b0` / `0x141f14ca0`), so the viewer omission is a **delivery gap**, not an unused serializer | `ANNO1800-31-CFG-CONFIG-DISPATCH.md` §3 | DS |
| DECAL (7) serializer `FUN_141c9f530` | **HAVE** (2026-11-28) — vtable `0x1451ef298` slot `+0x38` (`0x1451ef2d0`), ConfigType getter `0x1407c6580` `MOV EAX,7; RET`; field map incl. `Type` (4 names), `Extents`, `TexCoords`, `OnStreets`, `FadeDuration`, detail fields; `Transformer` (2,154) not read | `ANNO1800-03-CFG-OBJECT-CONFIG.md` §6.1a; dispatch doc §2/§3a | DS |
| `cbDecal` per-instance row (colour/alpha/clamp/height-fade + world matrix) | **HAVE** (decode, 2026-11-28) — writer `0x141cd0a70`; lanes and constants proven; viewer wiring still `RO-DECAL decal.instance` | `ANNO1800-03-CFG-OBJECT-CONFIG.md` §6.6 | VW (wire) / DS (decode done) |
| MATERIAL shader parameters (209 tags: `TerrainAdaption`, `ADJUST_TO_TERRAIN_HEIGHT`, `VERTEX_COLORED_TERRAIN_ADAPTION`, `*_ENABLED`, `cModel*Tex`, …) | **HAVE (binding rule, 2026-11-28)** — a tag is a *material parameter*, not a serializer field: the compiled variant's RDEF names it, the viewer writes it by RDEF name, and when the material omits it the value is the shipped schema default (`data/shaders/include/model_materials.fxh`: `define X {default=true|false}` for defines, `float X {default=<n>}` for scalars), then the RDEF default bytes. Implemented in `Rendering/MaterialSchema.cs` + `ShippedModelLocals`/`WriteModelWaterBlock`; `NF-*: material constant` now fires only when neither the material nor either default carries a value. Serializer `0x141ca8e70` still reads only `Name`/`ShaderID`/`ShaderIndex`/`VertexFormat`/`NumBonesPerVertex` — that is correct for a parameter block | this ledger, `ANNO1800-06-SHADERS-FXO.md` §3.4 | VW |
| `ShaderID` 2 under MODEL = `model_glass` (98 materials) | **DELIVERED (2026-11-29)** — the compiled `model_glass` variant runs (`Rendering/Dx12Viewer.ShippedModelGlass.cs`, `sbModelGlassAlpha`, premultiplied blend) and is drawn at `Rendering/Dx12Viewer.Frame.cs:1002`; the engine's pass position and transparent sort are still `RO-MODEL-GLASS modelglass.order` | `ANNO1800-16-RENDERER-CORE.md` §5; this ledger | VW |
| `ShaderID` → effect table (which `.fx` a MODEL material uses) | **HAVE** — complete for every id in the data (owner node measured over 7,927 `.cfg`): 0 cloth (CLOTH 1,258 + BILLBOARD 5), 1 `decal_pbr` (DECAL), 2 `decal_terrain` (DECAL 67) / `model_glass` (MODEL 98) selected by owner, 4/5 cut-outs, 6 decal, 7 water, 8 pbr, 9 frame cycle, 14 icon, 16 planet, 17 planet water, 18 low-poly; earlier detail: — engine records `{u64 id, char* name, wchar_t* path}` stride 0x18 at `0x145f246d0` (accessors `0x141c9f480`, `0x141c9f4a0`; catalogue §14). Data + table agree, no offset: 1 `decal_pbr` (materials sit under DECAL nodes, e.g. `irrigation_channel_ground.cfg`), 4 `model_volume_cutout`, 5 `model_cutout`, 6 `model_decal`, 7 `model_water`, 8 `model_pbr`, 9 `model_frame_cycle`, 16 `model_planet`, 17 `model_planet_water`. OPEN: 0 (1,263 cloth materials, no record), 2 (`decal_terrain` vs `Glass` both read id 2), 14 `Icon` / 18 `Low-Poly` not confirmed by material keys | dispatch doc §5, catalogue §14.1–14.2 | DS (table) / VW (data) |
| SEQUENCE `Track` / `TrackElement` + Type enum | **HAVE** (2026-11-28) — `FUN_141cc8f30` (Track/TrackID), `FUN_141cc93d0` (TrackElement/Type), factory `FUN_141e5d2a0`: Type 0 ModelID/AnimationID, 1 ParticleID, 2 Condition, 3 GUID/Looped/ModelID/SkeletonID/BoneID | `ANNO1800-03-CFG-OBJECT-CONFIG.md` §4.4a; dispatch doc §2/§2a | DS |
| MAIN `AdditionalData` | **NOT READ** (2026-11-28) — `0x141cc5e30` does not read it; the exact string has no occurrence in the exe (raw scan; only `C_AdditionalDataConsole` contains the substring); dead serialized data, no viewer action | dispatch doc §2a; `ANNO1800-03` §4.3 | DS (closed) |
| LIGHT `Width/Height/NoFog/DoubleSided` | **NOT READ** (2026-11-28) — no name-based reader: `NoFog`/`DoubleSided` 0 ASCII/UTF-16 occurrences in the exe, `Width`/`Height` used by unrelated readers; dead serialized fields, no viewer action | dispatch doc §2a; `ANNO1800-03` §4.4b | DS (closed) |
| `.cfg` + `.bfg` merge (`ProbeGrid`, `LowPolyData`) | **OUT OF RUNTIME RENDERER SCOPE (bake optimization)** (2026-11-28) — `OptimizeFileConfig 0x141df5130` + `CLowPolyData::Add 0x141cd9050` merge `.cfg` `ProbeGrid`/`.bfg` `LowPolyData` at bake time; the viewer's full-mesh path does not need the merge; the distance-cluster pass is the separate renderer-LOD row | dispatch doc §3 | DS |
| BONELINK placement | **HAVE** — `.rdm` joints are the bone rest pose `T(−R(q)·t)·R(q)` (rotation as stored, translation rotated then negated; two shipped pairs reproduce the mesh exactly), parts at the bone rest pose; prologue held 402 → 15; 4K frames show hats on heads | dispatch doc §4, `RdmSkeleton.cs` | VW |
| BONELINK mirrored joints | **HAVE (convention; no separate mirror)** (2026-11-28) — the "mirrored biped" was the older inverse-rest reading; with rest `T(-R(q)t)·R(q)`, frame `T(t)·R(x,y,z,-w)` (engine sampler `0x142399210`, nlerp `0x141420b10`), palette `pose · inverse(rest)` (the order matters: the left product stretches hierarchical rigs to 1.5×0.7×1.6 m where the right one keeps 0.14×0.63×0.23 m inside a 0.64×0.635×0.115 m mesh, both at the same rotation angle), the rig is not mirrored. No mirror field: `PortraitType` `Mirrored` is not the bone flag; `.cfg` BONELINK reader `0x14f914ad0` has no mirror and its class is data-only (vtable `0x1451efc80`, 0 refs); root-skin record `+0x00` joints offset, other 28 bytes byte-swapped per `0x145f2e410`. GPU wiring is the separate `skinned animation` row | dispatch doc §4; `ANNO1800-03` §4.4d/§4.4g; `ANNO1800-04` §7.4/§7.4a | VW |
| VISIBILITY / DAMAGE run-time condition bits | **CLOSED (not a viewer gap)** — creation-time mask: `0x141064f09` → `OBJECT_SET_CONDITIONS` (0x50) poster `0x141c58f00`, mask `0xffffffff`, which the viewer applies from `Mesh/Conditions`; post-creation gameplay producers `0x140ad76c0` (full mask, call `0x140ad782d`) and `0x140ad7b60` (single bit `1<<cl`, call `0x140ad7d7c`; its other arm posts `OBJECT_DELETE` 0x4a) — gameplay during play, not simulated by a loaded-island viewer | `ANNO1800-PLACEMENT-GATES-2026-11-26.md`, catalogue §19.1 | DS |
| volume-line particle variants (`fire_explosion/*_vl_loop.rdp`, `heavy_prod_*`; 4 islands in the 2026-11-27 gate) | **VIEWER BUG** — the shipped `.fxo` variant is found, but building it throws "the technique's root signature lacks one of the eight parameters vsVolumeLine/psParticle bind"; the viewer required a fixed 8-parameter set instead of binding the technique's declared parameters; falls back to the quad pass. **FIX BUILT** (`Dx12Viewer.WaterfallVolumeLines.cs`: every role optional, bound only when declared, missing roles printed per variant); GPU verification pending | `%TEMP%\claude\gate-2026-11-27\render\colony02_settlement_01.log` | VW |
| open sea outside the island grid | **NOT A DATA GAP** — the engine samples the one per-island `cWaterInfoMap`/`cWaterFlowMap` with `cLinearClampSampler` at `positionWS.xz * cWaterInfoCoord` (`functions_water.fxh:45-63`), so outside the grid it repeats the edge texel; what spans the world is the FFT field (`positionWS.xz * cUVScale`, wrap) and the `cWaveHeightsFFT` chain
(`water_ocean.fx:963-1027`), which **is implemented** in `ShippedOceanFftChain` (water doc A/B, dispatches confirmed). Reconciled: the viewer samples clamped and maps only all-zero cells to (1,1,0,0) (`Water.hlsl` WaterInfo, `PhysicalWaves.hlsl`), mirroring the engine's session grid (fill `0x0000ffff`, island cells copied through the per-cell mask `0x141d9610` @ `0x141d19126`); the 2,289 shipped all-zero cells (0.049 % of 4,660,224 over 301 islands, catalogue §20.1) are exactly those; border texel (255,255,0,0) on 298/301; ocean surface is still the port of `water_ocean.fx` (`WaterPass.cs:26`, `WaterPS`), while the FFT chain is the shipped one (`ShippedOceanFftChain`) | catalogue §20 | VW |
| `cUnderwaterHeightMap` (ocean depth adjust, `water_ocean.fx:117-125`) | **HAVE engine effect / viewer build OPEN** (2026-11-28) — per-island grid-resolution texture in WaterInfos space (`positionWS.xz * cWaterInfoCoord`), channels R = underwater terrain height, G = island chunk mask, B = blurred chunk mask (`constants_water.fxh:75`); bound by name in `0x141d1bc80` (`param_1+0x20`); class 9 derived from island data the viewer reads; not the `underwater.xml` PNGs (those feed `cUnderwaterHeightTex`, props). `underwater.fx` bounds from LocalDefines 96/96: MIN −8.0, MAX −1.0, CHUNK 8, NODE CONSTANTS 512. `cPropBlurredVisibilityTex` producer: `prop_visibility.fx`, `FUN_141e93760` Build rule shipped: `underwater_builder.fx` techniques `csUnderwaterInit` (R = LinearStep(MIN, MAX, chunk-weighted height), G = B = 4-tap chunk mask), `csUnderwaterDilate` (radius-2 nearest fill), `csUnderwaterBlur` (σ 3, island texels excluded, B = blurred G), `csUnderwaterNoise` (perlin). To build: run the shipped compiled `underwater_builder` variant like the `prop_generate` scatter. The engine builder effect is loaded by `FUN_141ded750` (`data/shaders/fx/underwater_builder.fx` `0x1452026a0`) with defines `UNDERWATER_MIN_HEIGHT/CHUNK_SIZE/NODE_CONSTANTS/MAX_HEIGHT` (`0x145200270/288/2a0/320`); run `FUN_141dedaa0` identified (950-line function; string/vector setup, not the dispatch; setup thunk `.data2` `0x14f9b9890` → `FUN_141ded750`, slot 0 of water-renderer vtable `0x145206690`, which has no dispatch slot); dispatch **NOT FOUND (bounded)** — effect created, refs 1/1/1, no `141cdd*` technique call in the 950-line setup; the engine may not generate the map; `RTT_UNDERWATER_BUILDER` is name-table only. The viewer prints the omission at `WaterPass.cs:421` and falls back to the `WaterInfos.r` channel | catalogue §20.2-20.4 | VW |
| DAYNIGHT_TRANSFORM effect | **DATA-ONLY / INACTIVE** (2026-11-28) — reader `0x14f91acf0` (`Conditions/FadeTime/ApplyRandomOffset/TimeSlice`); class vtable `0x1451eeda0` (serializer slot 7, getter slot 9, destructor slot 13, object `0x70`); constructor `FUN_141c9c6d0` has **0 refs outside `.pdata`**, base ctor `FUN_141d010d0` only a qword slot → no object instantiated; 4,796 blocks are data; no apply/consumer; viewer omission correct | `ANNO1800-03-CFG-OBJECT-CONFIG.md` §4.4c | DS |
| `.cfg` self-closing tags (`<Name/>`) drop FILE/MODEL nodes | **FIXED** — `PropNode.Parse` treats a trailing `/` as a completed leaf; test `SelfClosingTagDoesNotSwallowFollowingSiblings` | `ANNO1800-03-CFG-OBJECT-CONFIG.md` §5.6.4; `PropDescriptor.cs:570-578` | VW |
| `.prp` `cAlignToTerrainNormal` vertex alignment | **NOT AN ENGINE GAP (shader/data; viewer task)** (2026-11-28) — neither string is in the exe (raw scan); the tag is `.prp` data and the offset rule is `prop_terrain_object.fxh:200-207`; applying it is a viewer task | `ANNO1800-03-CFG-OBJECT-CONFIG.md` §5.6.1 | VW |
| `.prp` `DIFFUSE_ENABLED` | **FIXED (2026-11-28)** — `PropMaterial.DiffuseEnabled` from the tag; `PrpLoad` binds no texture when 0 and multiplies `cDiffuseColor` by 0.5; test `Diffuse_is_on_when_DIFFUSE_ENABLED_is_absent_and_off_when_zero` | `ANNO1800-03-CFG-OBJECT-CONFIG.md` §5.6.2; `PropDescriptor.cs`, `PropModels.PrpLoad.cs` | VW |
| `.prp` `cGlossinessFactor` assignment | **FIXED (2026-11-28)** — exe decode HAVE (`0x141cda33d`/`FUN_141cd6220`, default 1.0); the viewer now assigns the authored value in `PropDescriptor.ReadMaterial` and `PropGlossEncoding` keeps 1.0 only when absent; test `Glossiness_factor_is_read_from_the_prp_and_absent_stays_null`. `cGlossiness` (125 tags) remains dead data | `ANNO1800-03-CFG-OBJECT-CONFIG.md` §5.6.3 | VW |
| `PROP_TINT_ENABLED` second tint | **NOT AN ENGINE GAP (shader define/data; viewer task)** (2026-11-28) — no exe string; it is a shader define (`prop_plant.fx:165-171`) carried by the effect path and the `.prp` material flag; applying it is a viewer task | `ANNO1800-03-CFG-OBJECT-CONFIG.md` §5.3 | VW |
| `<Colors>` palette → instance colour rule | **NOT A GAP (authoring data)** (2026-11-28) — `FUN_14008c250(doc,"Colors")` stores the palette in the descriptor and nothing reads it back; instance colour is `data3.x` → `UnpackPropColor` → albedo; viewer parses/reports it, does not apply it | `ANNO1800-03-CFG-OBJECT-CONFIG.md` §5.8 | DS |
| Decal mesh `0x141e6a490` grid rule | **HAVE** (exe) / viewer use not checked | `ANNO1800-03-CFG-OBJECT-CONFIG.md` §Z (§6.5) | VW |
| `Terrain` decal pass (`decal_pbr.fx`) | **HAVE — DELIVERED (2026-11-28)** — drawn with the compiled `decal_pbr` variant (`TerrainDecal`/`psDecal`/`sbDecal`) since 2026-11-27; the variant lookup now derives the local define set from the material **plus the shipped schema defaults** (`PARALLAX_MAPPING_ENABLED`, `cUseLocalEnvironmentBox`, `GLOW_ENABLED` are `default = true`), and the `<VertexFormat>` gate was removed because the grid is engine-generated (`FUN_141e6a490`, 14 floats, the pass binds that layout whatever the material declares). `moderate_c_01`: 3/16 → **16/16** parts; frame diff 77/14,400 pixels | `docs/evidence/ANNO1800-MATERIAL-SCHEMA-DEFAULTS-2026-11-28.md` | VW |

## 3. Island documents (`gamedata.data`, `rd3d.data`)

| item | state | evidence | owner |
|---|---|---|---|
| decode of every section, all 301 islands | **HAVE** | `--map-census` 301/301 | VW |
| consumed by the viewer | **PARTIAL** — SessionSettings, TerrainManager, WorldManager, AreaManagerData; rd3d header, Levels, materials, heights, normals, tints, grit, water, PropGrid | `IslandDataCoverage.cs` | VW |
| unconsumed: `TintsMap`, `SlushMap`, `ActiveMap` | **NO CONTENT TO DRAW** — TintsMap one value on 301/301; SlushMap varies on 4 but no shipped terrain shader samples it; ActiveMap path not found raw | `--map-census` CSV; `ANNO1800-07-ISLAND-DOCUMENTS.md` §Z (§9.2, §8.2); `ANNO1800-10-TERRAIN-MATERIALS-BAKE-TINT.md` §Z (§10 R3/R4, R8, §5.2 step 10) | VW |
| unconsumed: CameraSequence, Animal, SpawnArea, Regrow, Sound, editor camera slots | **OUT OF RENDERER SCOPE (gameplay/audio/editor)** (2026-11-28) — the session serializer list is dynamic (`ANNO1800-08` §3.5); these managers carry no renderer resource and the viewer does not need them | — | DS |
| per-manager serializer table (gamedata, like the `.cfg` table) | **DYNAMIC (no static table)** (2026-11-28) — driver `FUN_140709f20` iterates the runtime vector `CGameSessionLoader+0x30..+0x38` (each entry `vtable+0x10`); entries are session-registered manager serializers; known methods `TreeMap` `0x1408d37ef`, `HerdAreas` `0x1409260ef`; no static table found, so the list is not statically enumerable | `ANNO1800-08-LOAD-SEQUENCE-STREAMING.md` §3.5 | DS |
| island root serializer `vtable[0xa8]` of `*(TLS_app+0x208)` | **OUT OF RENDERER SCOPE (engine session serializer)** (2026-11-28) — the engine session root is not a renderer resource; the viewer's island reader covers the renderer data | `ANNO1800-07-ISLAND-DOCUMENTS.md` §Z (§O1) | DS |
| `Terrain/Version` gate in the viewer | **HAVE** (2026-11-08) | `ANNO1800-07-ISLAND-DOCUMENTS.md` §Z (`0x141dd6f79`; `TerrainHeader`); `ANNO1800-24-PORT-1800-117.md` §Z (`0x141dd6f79 CMP R14D,0x2 / JNZ`) | VW |
| header defaults printed as `RenderOmission` (`MaxMeshLevel` 8, `MaterialIDBlockSize` 4, `MaterialSetFileName` `0x1451f5710`) | **PARTIAL** | `ANNO1800-07-ISLAND-DOCUMENTS.md` §Z (§5.9) | VW |
| `NodesPerMeshCluster` absent → refuse (engine `#DE`) | **MISSING** | `ANNO1800-07-ISLAND-DOCUMENTS.md` §Z (`0x141de2e00`; `IslandSceneLoader.cs:701-704`) | VW |
| `CoarseHeightMap` regeneration rule when absent | **NOT A GAP** (2026-11-28) — present 301/301; no absent case, so no rule is needed; if a future file lacks it, refuse | `ANNO1800-07-ISLAND-DOCUMENTS.md` §Z (§5.3) | VW |
| `.a7minfo` `MapSize` decode disagreement | **VIEWER/DATA TASK (not an engine gap)** (2026-11-28) — a data-reader disagreement; the engine's rule is not missing | `ANNO1800-07-ISLAND-DOCUMENTS.md` §Z (§C7 / §O19) | DS |
| `.a7minfo` `ObjectMetaInfo/SlotObjects`, `ActiveMapGrid/bits`, `SourceLayerGrid*` | **PARTIAL** (2026-11-28) — fields documented §9.3 (`SlotObjects` 5,809 + 417, `ActiveMapGrid/bits`); `SlotObjects` reader `FUN_141197fb0` (tag `0x145150ce8`, count `field+0x28 >> 1`, per-element `FUN_14118e920`); `ObjectMetaInfo` container is writer-side `0x14117100d` (`FileDb_WriteTag`) | `ANNO1800-07-ISLAND-DOCUMENTS.md` §9.3 | DS |
| `WaterFlow` bind or omission | **HAVE** (2026-11-28) — engine binds `cWaterFlowMap` at `0x141d1bccc` in `FUN_141d1bc80` to `+0x18` (water object `[0x1462bc658+0x30]`); same binder binds `cUnderwaterHeightMap` `+0x20`, `cReflectionColorMap` `+0x28`, `cReflectionDepthMap` `+0x30`, `cPerlinNoiseTex` `+0x38`, `cWaveHeightsFFT` `+0x40`; viewer parses the grid (`IslandWater.cs` `Flow`), binds `cWaterFlowMap` (`Dx12Viewer.ShippedTerrainDraw.cs:257` → `WaterPass.FlowSrvSlot`) and the shader samples it (`water_ocean.fx:92`) | `ANNO1800-13-WATER.md` §2 | VW |
| planar-reflection content (models/props/cloth/particles) | **NOT IMPLEMENTED — 2026-11-28 attempt reverted.** Capture 100367 draws only terrain into 774; the pass content list names model→prop→terrain→cloth→particle, but no capture shows a prop/model draw there. A test adding `DrawProps` a second time into 774 with reflection-depth PSOs caused d3d12:614/616 (MSAA mismatch) and a 5 fps report; the change was reverted and the 4K frame hash returned to the terrain-only baseline. Do not re-add without a capture or engine line proving the per-frame content, and without a single-sampled pipeline plan | `ANNO1800-13-WATER.md` §A15; `ReflectionPass.cs` | VW |
| Bezier `d`/`u0`/`TangentScale`/`Minimum`/`Maximum`/`PathColor` carried verbatim | **VIEWER/DATA TASK (not an engine gap)** (2026-11-28) — the viewer carries the fields verbatim; no engine decode is missing | `ANNO1800-07-ISLAND-DOCUMENTS.md` §Z (§9.4) | DS |
| object-field census over 301 islands (descend `AreaManagerData/None/Data`) | **VIEWER/DATA AUDIT (not an engine gap)** (2026-11-28) — a viewer census, not an engine decode | `ANNO1800-07-ISLAND-DOCUMENTS.md` §Z (§8 next action) | DS |
| object fields `SequenceData`/`DyeColor`/`Mesh/Flags`/`QuestObject`/`ParticipantID` read sites | **HAVE** (2026-11-28) — `Mesh/DyeColor` + `Mesh/Flags` `FUN_141067810`; `Mesh/SequenceData` `FUN_1410af0c0`/`FUN_14106a1c0` (`CurrentSequenceID` `0x145144078` @ `0x14106a1f1`, `IdleSequenceID` `0x145144168` @ `0x14106a770`); `QuestObject/QuestIDs` `FUN_140e03e00` (tag `0x145127c20`, 4-byte IDs); `ParticipantID` `0x14021acf3` (`FUN_140238070`); `OverwriteVisualParticipant` **read site** `0x140d94c67` (tail `JMP 0x140238070`, target `+0x10`); `ObjectWasVisible` **no valid code site** (`0x140d94c2e` JMP-rel32 false positive, data-only) | `ANNO1800-07-ISLAND-DOCUMENTS.md` §9.1 | DS |
| placement gates (`Mesh/Conditions`, `CurrentSequenceID`) | **HAVE** (2026-11-26) | `ANNO1800-07-ISLAND-DOCUMENTS.md` §Z (§11, `ParticleGate.cs`) | VW |
| `DAYNIGHT_TRANSFORM`, BONELINK pose | **PARTIAL** (2026-11-28) — DAYNIGHT **data-only/inactive** (`ANNO1800-03` §4.4c: vtable `0x1451eeda0`, dead constructor); `.cfg` BONELINK also data-only (vtable `0x1451efc80`, 0 refs); `.rdm` BONELINK **pose convention HAVE** (rest/frame/palette, sampler `0x142399210`, `RdmPose.cs`); GPU wiring remains open in `skinned animation`; no separate mirror | `ANNO1800-07-ISLAND-DOCUMENTS.md` §Z (§O26) | DS |
| file-reference rule (field-level, `DisabledByFlag`) | **HAVE** | `ANNO1800-07-ISLAND-DOCUMENTS.md` §Z (§7.1) | VW |
| implicit loads (`_gamedata`, `/meshes/`, `.tmc` format, `.a7minfo`) | **HAVE** | `ANNO1800-07-ISLAND-DOCUMENTS.md` §Z (§7.2) | VW |
| legacy `PropGrid/Props` (0x58) and legacy `Levels/None/Nodes` readers | **NOT A GAP** (2026-11-28) — 0 / 1 shipped users; legacy paths are unused in the shipped population | `ANNO1800-07-ISLAND-DOCUMENTS.md` §Z (§3, §9.2) | VW |
| `.a7t` session HeightMap consumer | **MISSING** | `ANNO1800-01-CONTAINERS-FILEDB.md` §Z (§7.3, water §S) | VW |
| `ActiveMapRect` read + framing | **PARTIAL** (2026-11-29) — `IslandCatalog.Entry.ActiveMapRect` reads the 16-byte root attribute (`x0 y0 x1 y1`) and prints it in `--list-islands` and the session line; the camera/shadow framing that uses it is still open | `ANNO1800-20-EXE-MAP-TOOLING.md` §Z (§4 C15, 252/301 smaller rect) | VW |

## 4. Vegetation (grass)

| item | state | evidence | owner |
|---|---|---|---|
| `cbPropGenerate` CPU side, density MRT, `cMaterials` | **HAVE** (recovered 2026-11-12) | `CBPROPGENERATE-RECOVERY-2026-11-12.md`; `ANNO1800-11-VEGETATION.md` §Z (§4.2) | DS |
| post-GPU placement (TeaRand×4 hash, pick, (1,s,1) scale, yaw −t·2π, palette `hash&0xf`) | **HAVE** — `GeneratedPropPlacement.cs`, 6/6 tests | `GENERATED-PROP-PLACEMENT-2026-11-27.md`; `ANNO1800-11-VEGETATION.md` §Z (`FUN_141f02fa0`, §5 `hash & 0xf`) | VW |
| free-cell grid producer (`this+0x1b8`) | **MISSING** | same doc | DS |
| GPU pass (shipped `prop_generate` per chunk) + draw | **HAVE (viewer)** (2026-11-28) — the viewer's prop-set vegetation scatter is the engine's own GPU pass (shipped `prop_generate.fx`): `Program.Viewer.cs:465`, `PropModels.Vegetation.cs`, `PropSetDocument.cs:188` (threshold/density band); draw wired | — | VW |
| prop_sets.xml reader (`PropSetDocument`) | **HAVE** | `ANNO1800-11-VEGETATION.md` §Z (§2, §10.1, 301/301 corpus) | VW |
| `cPropBlurredVisibilityTex` producer | **NOT ACTIVE (dead producer)** (2026-11-28) — the engine pipeline exists: `FUN_141e93760` creates/clears `RT_PROP_VISIBILITY_MAP_BLURRED` (R8G8B8A8_UNORM); `FUN_141e939a0` compute fill (technique 0, renderer `vtable+0xC8`, 12-byte `{uint2 Position;uint Action}`, max 1000); `FUN_141e90410`→`FUN_141e93e50` blur (technique 1, quad 6); consumers `TestPropVisibility` and water `.a`. But the builder `FUN_141f01310` is called only by wrapper `FUN_141efed20`, which has **only `.pdata` refs** (no ICF, no vtable/qword caller), so the 12-byte list is never appended: compute runs with `count=0`, blur zeros, texture stays zero; no prop is clipped and the blurred `.a` never damps. Viewer's `Dx12Viewer.Water.cs:418` "no writer" and the neutral 1.0 are **correct** | `ANNO1800-11-VEGETATION.md` §4.3a, §4.3b | DS/VW |
| distance cull `ObjectViewDistance` + type scale | **HAVE** | `ANNO1800-11-VEGETATION.md` §Z (§6.11) | VW |
| per-instance fade alpha ramp + `DitheredClip` | **NOT A GAP (engine also drops; DitheredClip no-op)** (2026-11-28) — the engine's alpha ramp (`renderer.c` 270413-270422) is not done; it drops instances, and every shipped instance alpha is 1 with no LOD fade in a still frame, so the viewer's no-op (`ShadowPass.Gpu.cs:58`) matches | `ANNO1800-11-VEGETATION.md` §6.11 | VW |
| cluster cell-size clamp on `R` | **VIEWER/DATA VALUE (not an engine gap)** (2026-11-28) — the clamp is a prop-generation parameter; the engine rule is not missing, the value is data-side and the viewer needs it from the generated output | `ANNO1800-11-VEGETATION.md` §6.5 | VW |
| cloud-shadow block from ambient | **HAVE** (factor 1, no cloud texture) | `ANNO1800-11-VEGETATION.md` §Z (§9 R1) | VW |
| `cCloudTex` producer | **NOT FOUND (dead name, 0 refs)** (2026-11-28) — string `0x14520ac80` has **0 references** outside `.pdata`; no binder and no producer; cloud shadows cannot darken; viewer omission correct | `ANNO1800-11-VEGETATION.md` §9 | DS |
| `prop_grass` effect | **HAVE** (39/47 meshes on 12 islands) | `ANNO1800-11-VEGETATION.md` §Z (§10.2) | VW |
| `cGrassViewDistance` | **NOT A GAP (filled but unconsumed)** (2026-11-28) — filled at `0x1462bc758+0x150` by `141e68416`; its only consumer `GetDistanceAlpha` is commented out, so no pixel effect; viewer omission correct | `ANNO1800-11-VEGETATION.md` §10.2 | — |
| `Type=Pebble` effect | **NOT A GAP** (2026-11-28) — 0 configs use it | `ANNO1800-11-VEGETATION.md` §Z (§10.2) | VW |
| plant meshes without `.fxo` variant (`NF-SHIPPED-VARIANT`) | **NOT A GAP (no shipped variant; single-pass fallback)** (2026-11-28) — plant meshes without a NormalsDepth technique keep the single-pass colour state (`Dx12Viewer.ShippedPlants.cs:143`); the viewer prints `NF-SHIPPED-VARIANT` as information, not a missing feature | `ANNO1800-11-VEGETATION.md` §9 R4 | VW |
| packed-normal divisor 255 | **HAVE** | `ANNO1800-11-VEGETATION.md` §Z (§7.1) | VW |
| `TerrainVegetateMask` producer | **MISSING** | `ANNO1800-11-VEGETATION.md` §Z (O1) | DS |

## 4a. Doc sweep 2026-11-27 (39 findings; full table in this session's report, top rows here)

| # | item | state | evidence | owner |
|---|---|---|---|---|
| 9 | second UV set overwrote UV0 (157 `.rdm`) | **FIXED** — per-vertex `uv0Read` guard (`RdmMesh.Attributes.cs`) | `READER-RDM-2026-11-10.md:208,277`; `ANNO1800-12-PROPS-RENDER.md` §Z (§14.2 R3) | VW |
| 10 | gloss factor applied where effects compile it out | **FIXED** — `DISABLE_GLOSS_FACTOR` in `model_pbr.fx:8`, `model_decal.fx:10`, `prop_simple_pbr.fx:23` (skips `model_common.fxh:532-535`); factor 1 for ShaderID 8/6 and SimplePBR | `ENGINE-PROP-SHADING.md:324` | VW |
| — | `.cfg` MODEL terrain adaption | **DELIVERED** (2026-11-29) — `ADJUST_TO_TERRAIN_HEIGHT` is the runtime gate (`model_materials.fxh:221`, `model_common.fxh:148`); the viewer clears the instance `NoTerrainAdapt` bit for every arm, so the shipped model shader runs the material's own compile arm (`ABSOLUTE_TERRAIN_ADAPTION` = `y = h + 0.01`, `model_base.fxh:487-488`; `VERTEX_COLORED_TERRAIN_ADAPTION` = lerp by `1 - Color.r`, `model_base.fxh:493-498`, with `VERTEX_COLOR_ENABLED` derived at `model_materials.fxh:415-418`). Prop.hlsl/ShadowShader evaluate relative (mode 1) and absolute (mode 5); a vertex-coloured part that falls back from the shipped pass prints `RO-TERRAIN-ADAPT-VARIANT`. 8 unit tests; colony03_a03_01 frame unchanged (no shipped island places an absolute/VC material; the 23 AVC configs are player-buildable bridges/harbours/monuments). Evidence: `docs/evidence/ANNO1800-TERRAIN-ADAPTION-2026-11-29.md` | `model_base.fxh` `AdaptModelToTerrainHeight`, `ObjectConfig.ModelMaterial.TerrainAdaption` | VW |
| 1 | SSAO + Z/normals pre-pass | **MISSING** | `ENGINE-AA-SSAO-BLOOM.md:337-697`; `ANNO1800-14-LIGHTING-ATMOSPHERE-POST.md` §Z (§5.3); `ANNO1800-16-RENDERER-CORE.md` §Z (§5.3) | VW |
| 2 | LSAO on terrain and model props; `.bfg` irradiance/SH/VoxelVolume | **PARTIAL** (plants only) | `TERRAIN-SSAO-SPEC.md:30-60`; `ANNO1800-12-PROPS-RENDER.md` §Z (§14.4 P1); `ANNO1800-14-LIGHTING-ATMOSPHERE-POST.md` §Z (§5.4); `ANNO1800-22-UNREAD-FORMATS-SOUND.md` §Z (§5.2) | VW |
| 3 | clustered point/spot lights (1,917 LIGHT blocks) | **MISSING** | `DELIVERY-LIGHTING:185-187`; `ANNO1800-14-LIGHTING-ATMOSPHERE-POST.md` §Z (delivery #71) | VW |
| 4 | sun bound to camera by default (`LightBoundToCamera`) | **HAVE producer** (2026-11-28) — `0x141e43a90` branch `0x141e44568`: normalize light `+0x71c/+0x720/+0x724`, two `atan2` (`FUN_14499a608`), subtract + `[RSI+0x74c]`, cos/sin, store rotated `+0x728/+0x72c/+0x730`; second offset `[RSI+0x750]` when session `+0x30 & 2`. Viewer `UpdateCameraBoundLight()` still empty; `+0x750` live value OPEN | `ANNO1800-20-EXE-MAP-TOOLING.md` §7.2 | VW (wire) / DS (decode done) |
| 5 | shadow cascades, 6-tap filter, normal offset | **PARTIAL** — one 2048² map | `ENGINE-SHADOW-PASS.md:301-345`; `ANNO1800-15-SHADOWS.md` §Z (plan §10; §4 `141ea1380`) | VW |
| 6 | `.rdm` multi-sub-mesh (only first drawn; 120 reachable files / 1,139 meshes) | **FIXED** — 4K before/after on `campaign_colony01_prosperity_01` shows the trading post's two warehouse buildings that were missing (`%TEMP%\claude\rdc\sub\`); every meta record with record 0's vertex format is decoded and merged (`RdmMesh.cs` ReadRecord); differing formats printed `RenderOmission rdm … meta record N not drawn`; e.g. `kontor_colony01_01_lod0..2.rdm` 3/3 merged on `campaign_colony01_prosperity_01` | `READER-RDM-2026-11-10.md:74-101` | VW |
| 7 | `prop_decal_detail` family (1,150 `.prp`) | **DELIVERED (2026-11-29)** — wired as a shipped family (`Rendering/Dx12Viewer.ShippedSimplePbr.cs:113`, `DecalDetailNormalsDepth` pre-pass + `sbDecalDetail`); the "drawn as plain model, silent" reading was stale | `ANNO1800-12-PROPS-RENDER.md` §Z | VW |
| 8 | no back-face culling on props | **FIXED** — prop PSO now `CullMode.Back` (`model_common.fxh:21-22/:678` `MODEL_CULL_MODE CCW`, same D3D9->D3D12 mapping as `ShippedPipelines`); `DOUBLE_SIDED` keeps `PipelineTwoSided` (none). 4K: 92/576,000 samples change, no geometry lost (`%TEMP%\claude\rdc\cull\`) | `ENGINE-PROP-SHADING.md:209-231` | VW |
| 11 | camera near/far and haze factor | **PARTIAL** | `SCATTERING-PRODUCERS.md:98-175` | VW |
| 15 | water-effects particles (beach surf) | **MISSING** | `ANNO1800-WATER.md:2851-2858` | VW |
| 18–19 | fog/weather/wetness/cloud shadows; NIGHT_GLOW, DAYNIGHT, island `TimeOfDay` | **MISSING** | `DELIVERY-LIGHTING:99-104`; `ANNO1800-12-PROPS-RENDER.md` §Z (§14.1 M4); `ANNO1800-15-SHADOWS.md` §Z (§9.1, §9.5 cloud shadows) | VW/DS |
| 22 | water cut-outs (`WATER_CUTOUT_ENABLED`, 5,254 `.cfg`) | **DONE (model_pbr path, 2026-11-28)** — colour variant selected without the pre-pass-only define; the colour PSO writes `WATER_CUTOUT_STENCIL_REF` 1 in `sbModel`; parts with no colour variant use `PropPass.PipelineWaterCutout` (ref 1, Always/Replace, mask 1). model_water/model_glass/decal pending | `model_footer.fxh:473-482`; `ANNO1800-03-CFG-OBJECT-CONFIG.md` §5.3/§Z; `Dx12Viewer.ShippedModelPbr.cs`, `Dx12Viewer.Pipelines.cs` | VW |
| 23 | quality fallback Low instead of engine default High | **PARTIAL** | `ENGINE-SETTINGS-DEFAULTS.md:253-263` | VW |

## 5. Rendering defects seen in frames

| item | state | evidence | owner |
|---|---|---|---|
| engine terrain path black (stencil ref) | **FIXED** — `sbTerrain` NOT_EQUAL ref 0x10 now set | `Dx12Viewer.ShippedTerrainDraw.cs` | VW |
| dark hard-edged speckles on sand near buildings | **CAUSE PROVEN, FIX BUILT** — harbor dirt stains are `.cfg` MODEL planes, `ShaderID 6` = `model_decal.fx` (blend, no z-write, no alpha ref); hiding them clears the sand at 4K; fix routes them to the blended decal pass (`PropModel.ModelDecal`); **FIXED** — 4K before/after: hard speckles become soft blended stains (`speckle\baseline-crop.png` vs `fixed-crop.png`) | dispatch doc §5, `%TEMP%\claude\rdc\speckle\` | VW |
| terrain adaption of meshes | **DELIVERED (viewer)** (2026-11-29) — the MATERIAL shader-parameter path is the constant/define rule of `model_base.fxh:485-501`; see the `.cfg` MODEL terrain-adaption row above (same change) | §2, `docs/evidence/ANNO1800-TERRAIN-ADAPTION-2026-11-29.md` | VW |
| `cDayNight` producer | **MISSING** | —; `ANNO1800-14-LIGHTING-ATMOSPHERE-POST.md` §Z (delivery #14, viewer identity upload) | DS |
| waterfall stripes (user screenshot) | **NOT REPRODUCED** | — | VW |

## 6. Terrain pages and mesh

| item | state | evidence | owner |
|---|---|---|---|
| `.ctt` container + `<< 8` decode | **HAVE** | `ANNO1800-09-TERRAIN-PAGES-MESH.md` §Z (`0x141dcf910`, `0x141dd1a69`; 52,547/52,547) | DS |
| `.ctt` composition = `csSynthesize` | **HAVE** (viewer port) | `ANNO1800-09-TERRAIN-PAGES-MESH.md` §Z (`terrain_compress.fx:214-222`; 14.4 raw) | VW |
| `cNormalScale = 256/(2^mip·UnitScale)` | **HAVE** | `ANNO1800-09-TERRAIN-PAGES-MESH.md` §Z (`0x141dd488e`) | VW |
| CPU `GetHeight`/`GetHeightEx` | **HAVE** | `ANNO1800-09-TERRAIN-PAGES-MESH.md` §Z (`0x141dd8730`, `0x141dd87c0`) | VW |
| `.tmc` reader chain + 16-byte vertex | **HAVE** | `ANNO1800-09-TERRAIN-PAGES-MESH.md` §Z (`0x141ddcbe0…0x141ddecd0`, `NuggetsVertex`) | DS |
| GroundObjects 0x70 record + consumer | **HAVE** (yaw fixed 2026-11-29: viewer now divides by 255, `Program.Viewer.cs:602`) | `ANNO1800-09-TERRAIN-PAGES-MESH.md` §Z (`0x141dea000`, `0x141ddf610`) | VW |
| node tree MinY/MaxY arrays as cull bounds | **MISSING** in viewer | `ANNO1800-09-TERRAIN-PAGES-MESH.md` §Z (`0x141de0c00`; 300/301) | VW |
| `cbTerrainNode` b1 fill | **HAVE** (page params producer missing) | `ANNO1800-09-TERRAIN-PAGES-MESH.md` §Z (`FUN_141de4da0`) | DS |
| skirt handling per engine (shipped skirts always drawn) | **MISSING** (viewer uses heuristic) | `ANNO1800-09-TERRAIN-PAGES-MESH.md` §Z (§11) | VW |
| distance LOD for terrain nodes / `LODDistances` | **MISSING** | `ANNO1800-09-TERRAIN-PAGES-MESH.md` §Z (`0x141de21d0`, `0x141e50380`) | VW |
| `UsedMaterialBits` consumer | **MISSING** (UNKNOWN) | `ANNO1800-09-TERRAIN-PAGES-MESH.md` §Z (§6.6) | DS |
| page-audit gate decoding all pages | **MISSING** | `ANNO1800-09-TERRAIN-PAGES-MESH.md` §Z (§13.5 fix 1) | VW |

## 7. Terrain materials, bake and tint

| item | state | evidence | owner |
|---|---|---|---|
| material id space (`<ID>`, 5-bit, spatial join) | **HAVE** | `ANNO1800-10-TERRAIN-MATERIALS-BAKE-TINT.md` §Z (§1) | DS |
| all-301 alpha-live/declared audit | **MISSING** | `ANNO1800-10-TERRAIN-MATERIALS-BAKE-TINT.md` §Z (§1.6 procedure) | DS |
| material-set selection by `Terrain/MaterialSetFileName` | **HAVE** | `ANNO1800-10-TERRAIN-MATERIALS-BAKE-TINT.md` §Z (§2.1, 203/98) | VW |
| grit gate / cliff weights parity | **FIXED** (2026-11-11) | `ANNO1800-10-TERRAIN-MATERIALS-BAKE-TINT.md` §Z (§2.6) | VW |
| Arctic ice effect / SSS | **MISSING** (spec array, cascades) | `ANNO1800-10-TERRAIN-MATERIALS-BAKE-TINT.md` §Z (§2.4, §10.1) | VW |
| Enbesa vegetate overlay | **MISSING** (session mask source unknown) | `ANNO1800-10-TERRAIN-MATERIALS-BAKE-TINT.md` §Z (§10) | DS |
| 4-array BC1/BC4 bake, slice pool 763 | **HAVE** (opt-in shipped path) / **MISSING** (default path) | `ANNO1800-10-TERRAIN-MATERIALS-BAKE-TINT.md` §Z (§4.6, §8, §10.2) | VW |
| bake slice count from tier (budget × factor ÷ 425,984) | **HAVE** (rule) | `ANNO1800-20-EXE-MAP-TOOLING.md` §Z (§7.3) | VW |
| grit-splat + decal bake | **PARTIAL** — `TerrainBakeDecal` material fields/flags/order **HAVE** (2026-11-28, `FUN_141de8470`/`141de7e60`/`141de8100`; §4.3a); grit splat itself still MISSING; viewer wiring pending | `ANNO1800-10-TERRAIN-MATERIALS-BAKE-TINT.md` §4.3a, §4.4, §10.2 | VW (wire) / DS (decode done) |
| tangent-space baked normal + bump (`NORMAL_MAP_INTENSITY` = 20) | **MISSING** in default path | `ANNO1800-10-TERRAIN-MATERIALS-BAKE-TINT.md` §Z (§5.5) | VW |
| per-node LOD draw (`RawChunks`) | **MISSING** | `ANNO1800-10-TERRAIN-MATERIALS-BAKE-TINT.md` §Z (§6.2, §10 T5) | VW |
| tint decode + page placement + coverage | **HAVE** | `ANNO1800-10-TERRAIN-MATERIALS-BAKE-TINT.md` §Z (§7) | VW |
| `AllNormalMapLevels/BaseTextureData` normal fallback | **MISSING** (A) | `ANNO1800-10-TERRAIN-MATERIALS-BAKE-TINT.md` §Z (§10 R2) | DS |
| coarser-level normal pages / BC5 storage | **MISSING** (B) | `ANNO1800-10-TERRAIN-MATERIALS-BAKE-TINT.md` §Z (§10 T3) | VW |
| material-map dimension assert | **MISSING** (B) | `ANNO1800-10-TERRAIN-MATERIALS-BAKE-TINT.md` §Z (§10 R1) | DS |
| `MaterialAlphas2 = MaterialMapWidth²` cross-check, effect on mismatch | **MISSING** (effect) | `ANNO1800-24-PORT-1800-117.md` §Z (`0x141c72aaa…0x141c72b3b`) | DS |
| `cNodeGranularityMap` | **NOT SHIPPED** (class 9) | `ANNO1800-10-TERRAIN-MATERIALS-BAKE-TINT.md` §Z (§9) | — |
| `cNodeHeightMap` producer | **OPEN** | `ANNO1800-10-TERRAIN-MATERIALS-BAKE-TINT.md` §Z (§9) | DS |

## 8. Meshes, props and particles

| item | state | evidence | owner |
|---|---|---|---|
| `.rdm` descriptor `interpretation` / second `C` | **MISSING** | `ANNO1800-04-RDM-MESH-SKELETON.md` §Z (§4.3, F2) | VW |
| packed-vector rule from the prop VS input declaration | **OPEN** | `ANNO1800-04-RDM-MESH-SKELETON.md` §Z (§4.5) | DS |
| `.rdm` skin / `W` / `I` / `skeletonIndex` | **MISSING** (skinning); joints read for BONELINK (dispatch §4) | `ANNO1800-04-RDM-MESH-SKELETON.md` §Z (§4.1, §7.4); `ANNO1800-12-PROPS-RENDER.md` §Z (§14.2 R2, owner DS) | VW |
| `exportInfo` `.rmp` profile classifier | **MISSING** | `ANNO1800-04-RDM-MESH-SKELETON.md` §Z (§4.1) | VW |
| skinned animation (palette `cModelMatrixBuffer`, CPU-evaluated) | **DELIVERED** (2026-11-28) — `RdmAnimation.cs` (2,338/2,338 clips read), `RdmPose.Palettes` (rest `T(−R(q)t)·R(q)`, frame `T(t)·R(wh=−w)`, `palette = pose · inverse(rest)`), `ShippedModelAnimation` gates on the joint displacement against the mesh's own bounds (the old ≤2° bind gate was measuring the pose and refused every biped), `Dx12Viewer.ShippedModelPbr` uploads per-bone palettes. 13/14 skinned parts animate on `moderate_3rdparty06_01`; frame diff 1,940 px (720p) / 12,448 px (4K Ultra) with `ISLAND_MODEL_ANIM=0` as the A/B arm. Not applied: `LoopCount`/`Scale`, clip blending, root motion, multi-clip window selection | `ANNO1800-04-RDM-MESH-SKELETON.md` §7.4a–§7.4f, §7.4h | VW |
| cloth CPU simulation | **MISSING** (RO-CLOTH) | `ANNO1800-04-RDM-MESH-SKELETON.md` §Z (§8) | VW |
| `LowPolyData` shipped atlas tiles uploaded directly | **MISSING** (`RO-CLUSTER-ATLAS`) | `ANNO1800-04-RDM-MESH-SKELETON.md` §Z (§9.2) | VW |
| `.brp`/`.bfg` `LowPolyData` distance-cluster pass | **VIEWER LOD PASS (not an engine gap)** (2026-11-28) — the engine ships the cluster pass; the viewer's full-mesh path does not need it; this is a viewer LOD feature | `ANNO1800-22-UNREAD-FORMATS-SOUND.md` §4.5 | VW |
| `Prop/Type` → effect table (`0x1451fd340` / `0x1451f17f0`) | **HAVE** | `ANNO1800-12-PROPS-RENDER.md` §Z (§3) | DS |
| Plant / SimplePBR / Terrain pixel formulas | **HAVE** (source) | `ANNO1800-12-PROPS-RENDER.md` §Z (§6–§8) | VW |
| `cPropTintTex` bound (M5) | **HAVE** (2026-11-28) — fourth material SRV in `Rendering/Dx12Viewer.ShippedPlants.cs:324`, `:333-361`; a missing `_0.dds` prints `RO-PROP-TINT-UNBOUND` and writes intensity 0 (identity), no silent null | `ANNO1800-12-PROPS-RENDER.md` §14.1 | VW |
| parallax / self-shadow / `cHeightMap` (M1, M2) | **MISSING** | `ANNO1800-12-PROPS-RENDER.md` §Z (§14.1) | VW |
| wind constants + `cNoiseTex2` (W1, M3) | **PARTIAL — noise paths HAVE / wind constants still MISSING** (2026-11-28) — `FUN_141e66650` binds by parameter name: `cNoiseTex` `noise_tex_3_16.png`, `cNoiseTex2` `noise01.png`, `cNoiseTex3D` `noise_3d.dds`, `cBlueNoiseTex` `blue_noise_32.png`; the viewer does not bind them and still does not write `cWindDirection`/`cWindStrength`/`cAccumulatedWind` | `ANNO1800-12` §14.6 | DS/VW |
| prop technique selection (`FUN_141f07a90` / `FUN_141f08440`) | **OPEN** | `ANNO1800-12-PROPS-RENDER.md` §Z (§O 1) | DS |
| `PropGrid` read on 301/301 islands | **HAVE** | `ANNO1800-12-PROPS-RENDER.md` §Z (§2.2) | DS |
| `ShaderID` map keyed on (id, vertex format); ids 4/5 | **PARTIAL** (2026-11-29) — ids 4 and 5 both map to `Cutout` (id 4: `river_mine_pump_building.cfg`, `P4h`, `CUT_OUT_TERRAIN`/`CUT_OUT_WATER`; id 5: `quay_system_02_element_02_var_02.cfg`; `GameObjectShadersTests`); vertex-format keying still missing | `ANNO1800-20-EXE-MAP-TOOLING.md` §Z (§4, 27,588 blocks) | VW |
| `model_frame_cycle` (ShaderID 9) frame-cycle material | **MISSING** (2026-11-29) — 0 references to the family or its flip-book fields in `src/`; a placed part draws as a static model (the `model_water` flip-book prints `RO-MODEL-WATER modelwater.flipbook` instead) | `ANNO1800-16-RENDERER-CORE.md` §5 (effect table `0x145f246d0`); `ANNO1800-VIEWER-COMPLETE-AUDIT-2026-11-27.md` §1.2 | VW |
| `.rdp` particle document reader + `ParticlePass` | **READER HAVE / GENERAL PARTICLE PASS MISSING** (2026-11-29) — `FUN_141edac80` (264 instr, `RDM`/text dispatch; `FrameCount`/`FrameTime`/`P*`/`T*` fields), packers `FUN_141edc370`/`FUN_141ede250`/`FUN_141edb0f0`; the waterfall reader (`Sequence/WaterfallEffect.cs`, `Sequence/PlacedParticleEffect.cs`) and `WaterfallPass` draw waterfalls; a general `particle.fx` pass for smoke/fire/dust is still missing | `ANNO1800-22` §3; `ANNO1800-13` B21 | VW (pass) / DS (reader) |
| `.rdp` text-path parser identity (`c860` vs `c420`) | **OPEN** | `ANNO1800-22-UNREAD-FORMATS-SOUND.md` §Z (§C) | DS |
| `.ifo` dummies/blockers for the editor | **MISSING** | `ANNO1800-22-UNREAD-FORMATS-SOUND.md` §Z (§6) | VW |

## 9. Textures and shaders

| item | state | evidence | owner |
|---|---|---|---|
| engine DDS header reader + EFormat ↔ DXGI tables | **HAVE** | `ANNO1800-05-TEXTURES-DDS-PNG.md` §Z (`0x141db9090`, `0x1451f5920`, `0x145f04a70`) | DS |
| verbatim block upload (no CPU decode) | **HAVE** | `ANNO1800-05-TEXTURES-DDS-PNG.md` §Z (`0x141d3def2`, `0x141d3e011`, `0x141d3e1b1`) | DS |
| viewer: one DDS parser instead of four (BC4_SNORM sign mismatch `RawDds.cs:42` vs `DdsTexture.cs:106-107`) | **PARTIAL** (2026-11-29) — the CPU path refuses TYPELESS 70/73/76/79/82 and SNORM 81/84 with the engine's rule (`0x141db9642`, `DdsTexture.cs`), and `RawDds` now refuses the same TYPELESS/SNORM ids (tests pin 79/81/82/94/97); the four parsers still exist | `ANNO1800-05-TEXTURES-DDS-PNG.md` §Z (audit §0, §6) | VW |
| viewer: BC2/BC3 `c0 <= c1` branch, sRGB double-linearise (2 files), silent slice reduction, short-input success | **PARTIAL** (2026-11-29) — BC2/BC3 always use the four-colour table, both decoders report array/volume reduction (`RO-TEXTURE dds.slice` CPU, `dds.slice.gpu` GPU), short files are refused, and `*_SRGB` prints `dds.srgb`; the sRGB upload path itself is still wrong | `ANNO1800-05-TEXTURES-DDS-PNG.md` §Z (audit §5) | VW |
| BC6H upload path in the viewer | **MISSING** | `ANNO1800-05-TEXTURES-DDS-PNG.md` §Z (§C row 3) | VW |
| `terrain_compress.fx` BC5 layout | **OPEN** | `ANNO1800-05-TEXTURES-DDS-PNG.md` §Z (AGENT-CODEC §5) | DS |
| `.fxo` cache name rule (hash1/hash2/hash3) | **HAVE** — 8,736 / 55,104 reproduced, 58 families | `ANNO1800-06-SHADERS-FXO.md` §Z (§3.3, `engine/engine-shader-hash3.tsv`) | DS |
| direct `.fxo` lookup for terrain + water by hash3 | **HAVE** (rule) / viewer use unverified | `ANNO1800-06-SHADERS-FXO.md` §Z (§3.3) | VW |
| LocalDefines vector for props/models (`prop_*`, `model_*`, `decal_pbr`, `cloth`) | **PARTIAL — producer/rule HAVE, 46,368 containers unmatched** (2026-11-28) — the local vector is the material's bare defines plus the shipped schema defaults (`PARALLAX_MAPPING_ENABLED`/`cUseLocalEnvironmentBox`/`GLOW_ENABLED`); viewer `MaterialSchema`/`ShippedModelLocals` implement the rule. Reproduction is complete for terrain/water/serialized families, partial for `cloth` 96/1,056, `model_lowpoly` 288/1,440, `prop_plant` 192/6,336, `decal_pbr` 96/5,184, and 0 for `prop_decal`/`prop_terrain`/`model_pbr`/`model_decal`; props/models still use `FxoCatalog` scan/ported shaders, not direct lookup | `ANNO1800-06-SHADERS-FXO.md` §3.3 | DS |
| 18 bytecode-less layout families → constant headers | **HAVE** — 18/18 | `ANNO1800-06-SHADERS-FXO.md` §Z (§4, `engine/engine-shader-families.tsv`) | DS |
| per-effect `#define` emitters (6 decompiled) | **PARTIAL** — remaining emitters not read | `ANNO1800-06-SHADERS-FXO.md` §Z (§6.3, §6.5) | DS |
| global define state machine (`+0x50`, `+0x68`) | **HAVE** (code) / runtime values missing | `ANNO1800-06-SHADERS-FXO.md` §Z (§6.6) | DS |
| `.fxo` schema serializer field map | **HAVE** | `ANNO1800-06-SHADERS-FXO.md` §Z (§2) | DS |
| predefined render-target formats | **MISSING** (not in `.fxo`, not in `pso_cache.xml`) | `ANNO1800-06-SHADERS-FXO.md` §Z (§2.4, §9) | DS |
| shipped shader bytecode bound by the viewer per pass | **MISSING** / to verify per family | `ANNO1800-06-SHADERS-FXO.md` §Z (§1, §11) | VW |
| source-map `RenderOmission` list (§11.9) printed by the viewer | **OPEN** (to verify) | `ANNO1800-06-SHADERS-FXO.md` §Z (§11.9) | VW |

## 10. Lighting, shadows, post

| item | state | evidence | owner |
|---|---|---|---|
| `cLgtAmbient`/`cLgtDiffuse` | **HAVE** | `ANNO1800-14-LIGHTING-ATMOSPHERE-POST.md` §Z (§1, live 1.27 %) | VW |
| sun path + session clock | **HAVE** (2026-11-28) — clock producer `0x141c5e580` → `0x141e4a0e0` (`+0x4cf4..+0x4d10`, thresholds `[0x1462bc798]+0x158..0x170`), twin `0x141c5e561`; game→render map `0x14099b9b0` (four `*Background` hours `+0x48..+0x54`, `GameDaytimeToRendererDaytimeMapInfo` `+0x58..+0x6c`, `/24`), producer `0x14099bfe0` opcode `0x3a`; sun path `0x141e95bc0` unchanged | `ANNO1800-14-LIGHTING-ATMOSPHERE-POST.md` §1.5 | DS |
| `cbPerFrame` fill map | **HAVE** (30 of 91 written by the shipped path) | `ANNO1800-14-LIGHTING-ATMOSPHERE-POST.md` §Z (§2, delivery #68) | VW |
| exposure/tone-map producer | **NOT ACTIVE (dead block)** (2026-11-28) — all 15 code slots of `0x145207e18`, the 22 singleton refs, and MOVSD/MOVSS/MOV store scans checked: no writer to `+0x140/+0x144/+0x148/+0x14c`; the ambient `<Exposure>` `+0xb70` is read but not propagated and no cbuffer copy is traced. Exposure/tone is not applied from this block in the shipped build (INFERRED from absence); the viewer's neutral exposure is honest | `ANNO1800-14-LIGHTING-ATMOSPHERE-POST.md` §2.6 | DS |
| glow / night-glow producer | **HAVE** (2026-11-28) — `0x141e79570`: `+0x150 = pow([ambient+0xc28], 2.2)`, `+0x154 = pow([ambient+0xc2c], 2.2)`; live `cNightGlowBrightness` 2.44006 = 1.5^2.2 (`emu 0x1443fe4c0`). `+0x13C` is `cPrefilteredSpecCubeSizeLog2 = floor(ln(cubemap+0xac)/ln(2))`, **not** glow | `ANNO1800-14-LIGHTING-ATMOSPHERE-POST.md` §2.3 | DS |
| `cbScattering` four scalars | **HAVE** (binary column) | `ANNO1800-14-LIGHTING-ATMOSPHERE-POST.md` §Z (`0x141da2ef0`) | VW |
| `cbScattering` colour slot assignment | **MISSING** (INFERRED shift) | `ANNO1800-14-LIGHTING-ATMOSPHERE-POST.md` §Z (§3.5) | DS |
| post constants (LUT weights, darkening, gamma, blue noise) | **HAVE** | `ANNO1800-14-LIGHTING-ATMOSPHERE-POST.md` §Z (§4.3) | VW |
| eye adaptation | **HAVE**, gate OFF | `ANNO1800-14-LIGHTING-ATMOSPHERE-POST.md` §Z (§4.5) | VW |
| MSAA | **MISSING** (sample table NOT FOUND) | `ANNO1800-14-LIGHTING-ATMOSPHERE-POST.md` §Z (§5.2) | DS |
| light volumes / lens flares (renderer `0x0e`; `Transparent Light Volumes` #51, `Light Lens-Flares` #62) | **MISSING** (2026-11-29) — no viewer pass; the only `LensFlare` reference is the config schema (`EngineConfig/EngineConfigSchema.cs:86`), so night/interior light halos are absent | `ANNO1800-16-RENDERER-CORE.md` §5 rows 51/62, §8.E1 renderer `0x0e` | VW |
| environment / weather pass (renderer `0x15`: fog/scattering volumes, cloud layer, rain, snow, debris; `Transparent Environment` #54, `CloudLayer, Rain & Snow etc.` #63) | **MISSING** (2026-11-29) — the viewer reads `<Rain>/<Snow>` into the scattering clamp only and prints `NF-ATMOSPHERE ambient.precipitation`; no cloud/rain/snow/volume pass | `ANNO1800-16-RENDERER-CORE.md` §5 rows 54/63, §8.E1 renderer `0x15` | VW |
| `141ea82a0` 3-partition shadow builder decoded | **PARTIAL** (2026-11-28) — four partition records P0–P3 decoded (eight corners, four `FUN_141ea7570` transforms at `0x141ea854e/876b/8985/8bb0`, side sign from light/camera dot; P3 feeds the §3.4 area ratio); split-distance formula OPEN | `ANNO1800-15-SHADOWS.md` §4.1a, §O 3 | DS |
| `SplitDistance` writer on the CPU path | **DEAD (write-only) / live formula HAVE** (2026-11-28) — `141ea2570` writes `+0x4a8 = camera+0x138`, 16/40/96/196 m, stride 0x28, but has **no reader** (`MOVSS/MOVAPS [reg+0x4a8]` scan = 0 hits; `141ea82a0` does not use it). The live split source is `shadow.fx:225-230`: `minZ * pow(maxZ/minZ, (partition+1)/cUsedShadowPartitions)`, `0.6667` for partition 1 at 3 partitions, then last-frame lerp. Viewer only sets `cUsedShadowPartitions` 1/0 (`Dx12Viewer.ShippedPlants.cs:954`) — formula not implemented, delivery OPEN | `ANNO1800-15-SHADOWS.md` §3.6, §4.1a | DS/VW |
| `RT_SHADOW_DEPTH` pixel format | **HAVE** (2026-11-28) — the `RT_SHADOW_DEPTH` desc is the per-slice RTT descriptor (`RD3D-RTT-DEFINITIONS.md` §3): `+0x34` = kind (`2` = plain 2D), `+0x38` = colour EFormat (`0` = none), **`+0x3c` = depth EFormat `3` = `D32_FLOAT_S8X24_UINT` (`RF_D32FS8`)**; `0x141d4c010` reads `desc+0x3c` as the depth EFormat, `0x1451f5920[3] = 0x14`. Reading A (`+0x34` = D24S8) withdrawn: `+0x34` is the kind. Viewer keeps `D32_FLOAT` (not the exact `D32FS8`) and prints the omission | `ANNO1800-15-SHADOWS.md` §7.3; `ANNO1800-16-RENDERER-CORE.md` §Z (§7.1, C-10) | DS |
| light-direction sign | **PARTIAL** (2026-11-28) — no negation in `<LightDirection>`→ambient `+0x6f8`→`+0x6d4` (`0x141c71280 MOVSD`) and ambient `+0x71c`→light `+0x18` (`0x141e43a90`); `+0x6d4→+0x71c` link INFERRED; sign same as XML, `+0xbc` XOR-negated inverse | `ANNO1800-15-SHADOWS.md` §O 7 | DS |

## 11. Water

| item | state | evidence | owner |
|---|---|---|---|
| `cWindDirection` producer (weather state) for `InitWaveHeightMap` | **MISSING** (omission printed) | `water/ANNO1800-WATER.md` §EZ (FP §5, FR §6.9; weather object A16) | VW |
| engine H(0) clear before first dispatch | **HAVE** (2026-11-29) — `ShippedOceanFftChain` transitions H(0) to `CopyDest`, copies the zero-fill buffer, then dispatches `InitWaveHeightMap` (`ShippedOceanFftChain.cs:945-953`); the 117 arm uploads H(0)/Omega instead | `water/ANNO1800-WATER.md` §EZ (FR §6.2) | VW |
| surf state reset/damp in engine record code | **MISSING** (needs one in-game coast frame) | `water/ANNO1800-WATER.md` §EZ (DW §31, WR) | VW |
| Anno 1800 water/ocean wave chain all-island gates 2026-11-24 | **HAVE** (301/301, 7/7, baseline 302/61) | `water/ANNO1800-WATER.md` §EZ (E3.10) | VW |
| inland colourless-water default `0xFF0A5596` (`DEF-WATER-COLOUR`, 4 islands) | **HAVE** | `water/ANNO1800-WATER.md` §EZ (DW §44.2) | DS |
| Anno 117 4-band ocean (`OceanBlend117` wired into render) | **MISSING** (parked) | `water/ANNO1800-WATER.md` §EZ (DW §18.2) | VW |
| Lake `LakeType` → technique mapping | **NOT FOUND** | `water/ANNO1800-WATER.md` §EZ (0 lakes store it; IG 6 NOT FOUND lines) | VW |
| loader graph reaches ambient document | **MISSING** | `water/ANNO1800-WATER.md` §EZ (`references.tsv` 0 ambientsettings rows) | DS |
| non-`waterfall` configs with waterfall `.rdp` (45) | **MISSING** | `water/ANNO1800-WATER.md` §EZ (RA §3) | VW |
| `cWaterQuality` producer | **NOT FOUND** | `water/ANNO1800-WATER.md` §EZ (XR §7.1) | VW |
| `cWaterInfoCoord` unit (grid dim vs world extent) | **HAVE** — `cWaterInfoCoord = 1/session world size` (1/2368; m01 1/2048), captured 9/9 and written at `141dab142`; the GPU map is session-wide RGBA8 at 2 m/cell, every island block placed at its session cell | `ANNO1800-13-WATER.md` §A13.1/§20 | VW |
| perlin manager slot `+0x98` → bind `0x141d1bfbe` link | **OPEN** | `water/ANNO1800-WATER.md` §EZ (DW §9.1) | DS |
| writer of ambient → water manager `+0x13c` block | **MISSING** | `water/ANNO1800-WATER.md` §EZ (CT §4b live check) | VW |
| weather ambient selection | **MISSING** | `water/ANNO1800-WATER.md` §EZ (WP §1 NOT FOUND) | DS |
| inland water page-list filler | **MISSING** | `water/ANNO1800-WATER.md` §EZ (WP §1b.4) | VW |

## 12. Renderer core, streaming, settings, camera

| item | state | evidence | owner |
|---|---|---|---|
| render command stream decoded (queue, drain, 339 opcodes) | **HAVE** | `ANNO1800-08-LOAD-SEQUENCE-STREAMING.md` §Z (§4–§5) | DS |
| **Streets / paths** (renderer `0x03`; `Streets (Z Pre-Pass)` `0x141c39330` mode 1 and `Streets` `0x141c395a0` mode 2 → `sub_141dcb800`; `street.fx`, 96 compiled variants shipped / 18 in the runtime cache; `CStreetMap::BuildCursor 0x140c5fc00` scans the 16×16 block grid) | **MISSING — chain decoded through the autotile tables, vertex builder OPEN** (2026-11-29) — `ANNO1800-23-READERS-CATALOG.md` §49 decodes the map block storage, the `Street` asset reader (`FUN_1420eb540`), the `*.txt.bin` layout (15/15 byte-exact) and the cell/neighbour graph. Open: the tile→vertex/UV builder (writer of the per-node vertex buffer `node+0x70`; the segment group/bounds path is `sub_141d0fa20`/`sub_141d0fc40`). The viewer prints `PL-STREET` and has no street pass. 32 of the 300 gate islands carry 10,687 non-zero cells (79 street ids) | `ANNO1800-16-RENDERER-CORE.md` §5 rows 3/30/31, §8.E1; `ANNO1800-23-READERS-CATALOG.md` §49; `docs/evidence/ANNO1800-BNDB-COVERAGE-2026-11-29.md` §3 | DS (builder) / VW (pass) |
| **Transparent model / prop / cloth passes** (`Transparent Models before Water` #41, `Transparent Models` #47, `Transparent Props` #48, `Transparent Cloth` #49) | **MISSING as engine passes** (2026-11-29) — blended parts draw through their own compiled variants (`model_glass`, decals, cloth rest pose, waterfalls) but not in the engine's transparent stage or sort; `RO-MODEL-GLASS modelglass.order` states the gap | `ANNO1800-16-RENDERER-CORE.md` §5; `Rendering/Dx12Viewer.ShippedModelGlass.cs:223` | VW |
| physics / ghost / border-line / undiscovered renderers (`0x12`, `0x10`, `0x13`, `0x17`) | **NOT A VIEWER GAP (gameplay/editor state)** (2026-11-29) — physics is debug geometry (3 modes, renderer `0x12`), ghost is blueprint/hologram placement, border line is the session border, undiscovered is fog of war; a fully discovered island has no content for them | `ANNO1800-16-RENDERER-CORE.md` §8.E1 | — |
| `0x8f` TERRAIN_SET_NODE_DATA producer | **MISSING** (NOT FOUND) | `ANNO1800-08-LOAD-SEQUENCE-STREAMING.md` §Z (§5.4); `ANNO1800-25-VIEWER-LITERALS-AUDIT.md` §Z (§3) | DS |
| engine page residency rule (80 MiB packed budget, LOD-aware LRU, 3 in flight, 1 `.ctt`/2 ticks) in the viewer | **MISSING** (viewer uses nearest-first; have in exe) | `ANNO1800-08-LOAD-SEQUENCE-STREAMING.md` §Z (§7.3, §8); `ANNO1800-16-RENDERER-CORE.md` §Z (§9.1) | VW |
| mesh page as viewer streaming unit (Stage 2) | **MISSING** | `ANNO1800-08-LOAD-SEQUENCE-STREAMING.md` §Z (§8) | VW |
| mod overlay in the viewer VFS | **MISSING** | `ANNO1800-08-LOAD-SEQUENCE-STREAMING.md` §Z (§1.4) | VW |
| config order after `enginesettings` | **MISSING** (OPEN) | `ANNO1800-08-LOAD-SEQUENCE-STREAMING.md` §Z (§2) | DS |
| `ExecuteIndirect` call site for shadow-cull args | **MISSING** (NOT FOUND) | `ANNO1800-16-RENDERER-CORE.md` §Z (§9.2, O-1) | DS |
| `CRenderEngine` vtable identity | **OPEN** | `ANNO1800-16-RENDERER-CORE.md` §Z (O-15) | DS |
| 13-option slots, maxima, preset enum | **HAVE** | `ANNO1800-17-GRAPHICS-SETTINGS.md` §Z (§4, `0x145f046a0`, `0x1451e3780`, `0x145e64f08`) | DS |
| per-option apply fields + tiers | **HAVE** | `ANNO1800-17-GRAPHICS-SETTINGS.md` §Z (§5, six helper bodies, `engine-settings-apply.tsv`) | DS |
| QualityLevel record copy `+0x90` | **HAVE** | `ANNO1800-17-GRAPHICS-SETTINGS.md` §Z (§6, `0x14f8db090`) | DS |
| ini key → code default | **HAVE** | `ANNO1800-17-GRAPHICS-SETTINGS.md` §Z (§7, `0x140a6d1a0`, `engine-settings-defaults.tsv`) | DS |
| ini preset bytes → slot dwords | **MISSING** | `ANNO1800-17-GRAPHICS-SETTINGS.md` §Z (§O1) | DS |
| water reflection / SSAO / shadow tiers in the viewer | **MISSING** | `ANNO1800-17-GRAPHICS-SETTINGS.md` §Z (§12.7 items 1–3) | VW |
| PostEffects flag bytes `+0x184…+0x189` | **MISSING** (viewer) | `ANNO1800-17-GRAPHICS-SETTINGS.md` §Z (§12.7 item 4) | VW |
| screen-size cull with engine 540.0 | **FIXED** (2026-11-29) — `PropCuller` uses the shipped `DAT_14550ded8` = 540.0 instead of `viewportHeight/2`, so the cull is resolution-independent like the engine; `tan(FieldOfView/2)` remains the viewer's substitution | `ANNO1800-17-GRAPHICS-SETTINGS.md` §Z (§6.3, §C9) | VW |
| gamma live read | **MISSING** | `ANNO1800-17-GRAPHICS-SETTINGS.md` §Z (§O4) | DS |
| camera view/projection LH, depth `[0,1]`, Y-up | **HAVE** (viewer ported) | `ANNO1800-18-CAMERA-WINDOW-INPUT.md` §Z (`0x141fb18e0`, `0x141c6d430`, `Camera.cs:216-239`) | VW |
| `camera.xml` preset → camera (Height/Pitch/Fov, zoom presets) | **HAVE** (viewer), mapping of `Height`/pitch sign INFERRED | `ANNO1800-18-CAMERA-WINDOW-INPUT.md` §Z (`0x140b502e0`, `0x1413e57d0`) | VW |
| default camera azimuth | **NOT FOUND** forever in data (runtime state) — needs a session camera state | `ANNO1800-18-CAMERA-WINDOW-INPUT.md` §Z (§1.5) | VW |
| island transform `cTrnIslandMatrix0/1` writer | **MISSING** | `ANNO1800-18-CAMERA-WINDOW-INPUT.md` §Z (§1.9 / O1.3) | DS |
| `MaxZoomPreset` 14 vs `-1..20` check | **MISSING** | `ANNO1800-18-CAMERA-WINDOW-INPUT.md` §Z (§C C4) | DS |
| `.a6cam` channel order | **MISSING** (NOT FOUND) | `ANNO1800-18-CAMERA-WINDOW-INPUT.md` §Z (§2.1) | DS |
| swapchain parity: `R8G8B8A8_UNORM`, FLIP_DISCARD ×2, no MSAA, `Present(settings+0x70, 0)` | **OPEN** (check viewer) | `ANNO1800-18-CAMERA-WINDOW-INPUT.md` §Z (§3.11, §3.16) | VW |
| hidden `"Invisible"` size-source window, `WM_GETMINMAXINFO` 640×480, DPI-unaware | **OPEN** (check viewer) | `ANNO1800-18-CAMERA-WINDOW-INPUT.md` §Z (§3.3, §3.7.2, §3.9) | VW |
| input-action TSV at 299 rows | **MISSING** (prefix only) | `ANNO1800-18-CAMERA-WINDOW-INPUT.md` §Z (§4.7) | DS |
| loading screen painting rule / PHXSC layout | **MISSING** (NOT FOUND / NOT RECOVERED) | `ANNO1800-18-CAMERA-WINDOW-INPUT.md` §Z (§5.9) | DS |

## 13. Performance

| item | state | evidence | owner |
|---|---|---|---|
| TMMU budget + accept rule in the viewer | **HAVE** | `engine/PERFORMANCE.md` §Z (`Rendering/TextureMemoryBudget.cs`, `Dx12Viewer.PropTextureBudget.cs`; `TMMU_ComputeBudget 0x141dec590`, §16.3) | VW |
| TMMU accept order / size, eviction / downgrade (`RO-TMMU-ORDER`) | **MISSING** | `engine/PERFORMANCE.md` §Z (sort key `0x141ceeaa0`, size `0x141dba420` not decompiled, O10); `ANNO1800-12-PROPS-RENDER.md` §Z (§14.5 T3) | DS |
| one texture per terrain material map | **HAVE** | `engine/PERFORMANCE.md` §Z (`Shaders/Terrain.hlsl` `materialMaps[128]`, 301/301 gate 2026-11-10, §16.6) | VW |
| engine pass → context split (5 contexts, 4 jobs) | **MISSING** in viewer | `engine/PERFORMANCE.md` §Z (`FUN_141c37c30`, `FUN_141c41f80`, §17.4/§17.5) | VW |
| `.ctt` upload admission with 20 MiB reserve, no head-of-line blocking | **MISSING** in viewer | `engine/PERFORMANCE.md` §Z (`FUN_141d5b340`, §17.8) | VW |
| `MinimumObjectSizeInPixels` cull | **NOT NEEDED** (dead in shipped callers) | `engine/PERFORMANCE.md` §Z (C9, §18.2) | — |
| gameplay tick (100 ms fixed step) | **NOT APPLICABLE** to the viewer (no simulation) | `engine/PERFORMANCE.md` §Z (`TryToStep 0x1407241d0`, §18.3) | — |
| island header `MinMeshLevel/MaxMeshLevel` → island copy site | **MISSING** (doc) | `engine/PERFORMANCE.md` §Z (O8) | DS |
| OMISSION baseline rebuilt after the TMMU/material work | **MISSING** | `engine/PERFORMANCE.md` §Z (1,723 new codes vs `OMISSION-BASELINE-2026-11-07-b.json`, §16.6) | VW |

## 14. UI, unread formats, port, tooling

| item | state | evidence | owner |
|---|---|---|---|
| PHX header parse + kind dispatch (19 kinds → class id) | **HAVE** | `ANNO1800-21-PHX-UI.md` §Z (`0x1441034c0`, `0x1441037a0`) | DS |
| PHX class descriptors (id, GUID, vtable, version) | **HAVE** | `ANNO1800-21-PHX-UI.md` §Z (`.rdata` `0x145F26748…0x145F2B3A8`, 6,357 files) | DS |
| PHX template reference graph | **HAVE** (tool) | `ANNO1800-21-PHX-UI.md` §Z (`phx_refs.py`, 57,664/57,664 resolved) | DS |
| `SequenceCore` PHX family naming in `formats.tsv` | **HAVE** (2026-11-29) — `PhxReader` returns the 5-byte tag (`PHXWI`/`PHXIM`/…) as the format; the record/tree grammar is still open | `ANNO1800-21-PHX-UI.md` §Z (§10 e) | VW |
| Wwise `HIRC` decode | **MISSING** (no render use) | `ANNO1800-22-UNREAD-FORMATS-SOUND.md` §Z (§8.3) | DS |
| `SequenceCore --validate-island` (rules 0–12) | **MISSING** | `ANNO1800-24-PORT-1800-117.md` §Z (design §8–§11) | VW |
| port converter (transform spec §2–§7) | **MISSING** | `ANNO1800-24-PORT-1800-117.md` §Z (spec only) | VW |
| material-ID and GUID mapping tables 117 ↔ 1800 | **MISSING** | `ANNO1800-24-PORT-1800-117.md` §Z (§4, §7) | DS |
| exe constants loaded from bytes (ocean sim) | **HAVE** (tool) / **MISSING** (C# loader) | `ANNO1800-20-EXE-MAP-TOOLING.md` §Z (§3.1, `engine_constants.py` 48/48) | VW |
| `.pdata` nesting re-check | **MISSING** | `ANNO1800-20-EXE-MAP-TOOLING.md` §Z (§O row 1) | DS |
| viewer `DebugLog` attribution fixes | **PARTIAL** (2026-11-29) — the file sink now writes `line + "\n"` (not `WriteLine()`) so an engine log byte-compares; the `Source`/`Prefixes`/`UnattributedCount` restructure is still open | `ANNO1800-20-EXE-MAP-TOOLING.md` §Z (§6.1) | VW |
| tools: `--raw` cache-key bug (`ghidra_session.py:323-327`) | **FIXED** (2026-11-29) — key is `(entry, eliminate_unreachable)`, so `--raw` no longer hits the default entry's result; `timeout` is not keyed | `ANNO1800-25-VIEWER-LITERALS-AUDIT.md` §Z (§2) | DS |

## 15. Viewer literals

| item | state | evidence | owner |
|---|---|---|---|
| viewer typed fallbacks (`?? <number>`) | **OPEN** — 1 open (`TerrainRepetition ?? 4f`) | `ANNO1800-25-VIEWER-LITERALS-AUDIT.md` §Z (§1.1, re-grep 2026-11-27) | VW |
| river knot Width absent → 0 without report | **FIXED** (2026-11-29) — `InlandWaterVertex117` prints `RO-WATER water.inland.117.width` when a knot lacks `Width`; the 1800 builders filter `Width is >0` and count `SkippedNoWidth`, so their `?? 0f` is unreachable | `ANNO1800-25-VIEWER-LITERALS-AUDIT.md` §Z (§1.2) | VW |
| VisualTest.ps1 hand PNG decoder + invented thresholds | **MISSING** fix | `ANNO1800-25-VIEWER-LITERALS-AUDIT.md` §Z (§2) | VW |
| `WaveSize` labels `TerrainBuilder.Ambient.cs:155`/`:157` | **DEFECT** | `ANNO1800-20-EXE-MAP-TOOLING.md` §Z (§4, two 800s) | VW |



