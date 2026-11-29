# Anno 1800: `.cfg` ConfigType dispatch and per-type serializers

Game: 1800        Topic: cfg
Status: current
Last verified: 2026-11-27 (mtime)
Supersedes: -        Superseded by: -
`ghproj_claudebfg` (clones of `ghproj_anim`). Raw outputs: `%TEMP%\claude\fdb-trace\`
(`cfgfactory.c`, `cfgcreate.c`, `serializers_strings.txt`, `ser_refs.txt`).

## 1. The loader (CONFIRMED)

| step | address | evidence |
|---|---|---|
| ConfigType name table, 31 `char*` | `0x145f047c0` | `ptrstr`: ROOT 0, FILE 1, MODEL 2, CLOTH 3, PROPCONTAINER 4, PARTICLE 5, BILLBOARD 6, DECAL 7, LIGHT 8, COLLISION 9, SEQUENCE 10, MAIN 11, MATERIAL 12, ANIMATION 13, COLLISIONSHAPE 14, PROP 15, LOD_TRANSFORM 16, ANIMATION_TRANSFORM 17, DAMAGE_TRANSFORM 18, DESTRUCTION_TRANSFORM 19, COLOR_TRANSFORM 20, BONELINK_TRANSFORM 21, OBJECTLINK_TRANSFORM 22, ORIENTATION_TRANSFORM 23, PHYSICS_TRANSFORM 24, VISIBILITY_TRANSFORM 25, DISTANCESCALE_TRANSFORM 26, RENDERFLAG_TRANSFORM 27, DAYNIGHT_TRANSFORM 28, UNEVENTERRAIN_TRANSFORM 29, WATERWAVE_TRANSFORM 30 |
| `<Config>` list reader | `0x141c98090` | read arm (`+0x91`): reads `<ConfigType>`, matches it against the table (`0x141c98388..0x141c983fc`), then `FUN_141e5a9f0(registry, index, owner)` and `vtable[+0x38](obj, archive)` |
| factory | `0x141e5a9f0` | `switch(index)`: per-type pool, e.g. ROOT `+0x37b0`/0x158 B, FILE `+0x3820`/0x98, MODEL `+0x3a18`/0x1a0, CLOTH `+0x3a88`/0x100, PROPCONTAINER `+0x3af8`/0x98, PARTICLE `+0x38c8`/0x118, BILLBOARD `+0x39a8`/0xe8, DECAL `+0x3bd8`/0x110, LIGHT `+0x3938`/0xf8, COLLISION `+0x3b68`/0x78, SEQUENCE `+0x3c48`/0x60 |
| shared base serializer | `0x141c96fc0` | read arm matches `<ConfigType>` to the table; write arm writes `table[vtable[+8]()]`. 28 callers = the per-type serializers below. |
| data check | `.bfg` | the binary twin stores `ConfigType` as the index: `3rd_party_questobject_lighthouse.bfg` `Config/Models/Config/ConfigType = 2` (MODEL). |

**ROOT children table `0x1451ef7a0`** (11 `char*`, `ptrstr`): `Config`, `Files`, `Models`, `Clothes`,
`PropContainers`, `Particles`, `Billboards`, `Decals`, `Lights`, `Collisions`, `Sequences`. `CLOTH` and
`BILLBOARD` are **root list names**, not fields of MODEL; their per-type serializers are still NOT FOUND
(the containers are confirmed, the serializers are not).

## 2. Per-type serializer → type (CONFIRMED: vtable slot `+0x38` holds the serializer, slot `+0x8` returns the index)

| serializer | vtable slot (+0x38) | getter → index | type | fields read (reader: s=string 0x140077b40, f=file 0x140077c70, i=int 0x1400903e0, r=float 0x140090960, b=bool 0x140077d90) |
|---|---|---|---|---|
| `0x141ca1540` | `0x1451ee8c8` | `0x1400d0b60 MOV EAX,1` | FILE | Name s, FileName f, AdaptTerrainHeight b |
| `0x141cbea50` | `0x1451ede48` | `0x1402b0f00 MOV EAX,4` | PROPCONTAINER | Name s, VariationEnabled b, VariationProbability i, AllowYScale b, AdaptTerrainHeight b |
| `0x141cb6070` | `0x1451ee420` | `0x140401930 MOV EAX,5` | PARTICLE | Name, FileName, TimeScale, WindImpact, ReceiveShadows, SoftParticlesEnabled, EarlyPass, IsEmitterBound, UseDepthBias, UseVeryHighDepthBias, AdaptTerrainHeight, DelayFadeOut, AlwaysVisible, DarkenAtNight, Color (0x141c240f0), Alpha, TextureAtlas |
| `0x141ca2c40` | `0x1451ee770` | `0x1407d1d60 MOV EAX,8` | LIGHT | Type i, Name, Diffuse.rgba, Range, Falloff, Theta, Phi, CastShadows, Volume, GraphDuration, ColorGraph, LightTexture, ClusteredShading, BaseOffset, TextureVolume, LensFlare, AdaptTerrainHeight |
| `0x141c949a0` | `0x1451ef548` | `0x1407d2170 MOV EAX,9` | COLLISION | Name, AdaptTerrainHeight, CollisionType, Extents.xyz, Length, Radius |
| `0x141cc8330` | `0x1451ecae0` | `0x1401e3d60 MOV EAX,0xa` | SEQUENCE | SequenceID i, Looped b, Speed r, DisableEffects b, RestartEffects b; `Track` list via `FUN_141cc8f30` (TrackID + four TrackElement types, `ANNO1800-03` §4.4a) |
| `0x141cc5e30` | `0x1451ee5d0` | `0x1407d3510 MOV EAX,0xb` | MAIN | RenderPropertyFlags, SimplygonFlags, Center.xyz, Extent.xyz, Radius, Mass, Drag, MeshCenter.xyz, MeshExtent.xyz, MeshRadius (second slot `0x1451ed9a8` returns 0) |
| `0x141ca8e70` | `0x1451ee568` | `0x140842c20 MOV EAX,0xc` | MATERIAL | Name, ShaderID i, ShaderIndex i, VertexFormat s, NumBonesPerVertex (0x141c24310) |
| `0x141c9f530` | `0x1451ef298` slot `+0x38` = `0x1451ef2d0` | `0x1407c6580 MOV EAX,0x7; RET` | DECAL | Type (4-name table `0x1451ef270`: Terrain, Vehicle, Projected, Terrain-Baked), Name, Extents.xyz, TexCoords.xyzw, OnStreets, FadeDuration, HasDetails, DetailMeshEmpty, DetailColorKey, DetailColorTolerance, DetailAlphaRef, DetailDensity, DetailScaleRange, DetailTemplateFileName; `Transformer` **not** read (see §3a) |
| `0x141c8ba80` | `0x1451effd0` | `0x1407d36a0 MOV EAX,0xd` | ANIMATION | `+0x18` FileName f, `+0x38` LoopCount i, `+0x3c` Scale r (decompiled store targets; record vtable `0x1451effd0`, 4 slots) |
| `0x141c95020` | `0x1451ef4e0` | `0x1407d4610 MOV EAX,0xe` | COLLISIONSHAPE | Name |
| `0x141cba7b0` | `0x1451ee2d0` | `0x1407d4af0 MOV EAX,0xf` | PROP | FileName, Position.xyz, Rotation.xyzw, Scale.xyz, Flags i |
| `0x141ca3cd0` | `0x1451eec78` | `0x1401ed2b0 MOV EAX,0x10` | LOD_TRANSFORM | Conditions, MinLODLevel i, IsDistanceDependent b |
| `0x141ca0420` | `0x1451ef160` | `0x1407d4c90 MOV EAX,0x13` | DESTRUCTION_TRANSFORM | Conditions, Params |
| `0x141c95780` | `0x1451ef390` | `0x140841b70 MOV EAX,0x14` | COLOR_TRANSFORM | Conditions, ApplyAlways, StartInvisible, State{Color.rgba, Time, Condition, Multiply} |
| `0x141cb3630` | `0x1451ee118` | `0x1407d3730 MOV EAX,0x17` | ORIENTATION_TRANSFORM | Conditions, Position.xyz, Rotation.xyzw, Scale r |
| `0x141cba480` | `0x1451ee268` | `0x1401ed3a0 MOV EAX,0x18` | PHYSICS_TRANSFORM | Conditions |
| `0x141ccb370` | `0x1451ecf88` | `0x1409e09f0 MOV EAX,0x19` | VISIBILITY_TRANSFORM | Conditions, AnimationTime r, AnimationMode |
| `0x141cbf1f0` | `0x1451edde0` / `0x1451ed128` | `0x1407d5a70 MOV EAX,0x1b` / `0x1407d3790 MOV EAX,0x1d` | RENDERFLAG_TRANSFORM / UNEVENTERRAIN_TRANSFORM (shared serializer) | Conditions, Flags i |
| `0x141ccb850` | `0x1451ec610` | `0x1407d6f60 MOV EAX,0x1e` | WATERWAVE_TRANSFORM | Conditions, WaterWaveVisibility |

Getter `0x140068c00 XOR EAX,EAX` (index 0 / base class) sits behind `0x141c99d40` (MaterialLODInfos), `0x141c9b7c0`,
`0x141cca630` (Conditions only) and the base `0x141c96fc0` slot `0x1451efa70`; their concrete type is NOT FOUND
in this pass.

**DAMAGE_TRANSFORM fields CONFIRMED (2026-11-28):** `0x14f918080` reads `Conditions +0x18`,
`StartDamage +0x20` / `EndDamage +0x21` (bool), `StartScale +0x24` / `EndScale +0x28` (float); the vtable
slot is still in `.text1`, so the ConfigType index is not resolved. Detail in `ANNO1800-03` §4.4e.

**DISTANCESCALE_TRANSFORM fields CONFIRMED (2026-11-28):** `0x14f91dfb0` reads `Conditions +0x18`,
`ScaleStart +0x20` / `ScaleEnd +0x24`, `DistanceStart +0x28` / `DistanceEnd +0x2c`, and precomputes
`+0x30 = DistanceStart²`, `+0x34 = DistanceEnd²`; vtable slot still `.text1`. Detail in `ANNO1800-03` §4.4f.

**BONELINK_TRANSFORM fields CONFIRMED (2026-11-28):** `0x14f914ad0` reads `Conditions +0x18`,
`ModelID +0x20`, `SkeletonID +0x24`, `BoneID +0x28`; no mirror field. Vtable slot still `.text1`.
Detail in `ANNO1800-03` §4.4g.

**OBJECTLINK_TRANSFORM fields CONFIRMED (2026-11-28):** `0x14f920a60` reads `Conditions +0x18`,
`ModelID +0x20`; vtable slot still `.text1`. Detail in `ANNO1800-03` §4.4h.

**DAYNIGHT_TRANSFORM fields CONFIRMED (2026-11-28):** `0x14f91acf0` reads `Conditions +0x18`,
`FadeTime +0x20` (float), `ApplyRandomOffset +0x24` (bool), `TimeSlice +0x25` (`FUN_141c24310`
bool/child reader); vtable slot still `.text1`. Detail in `ANNO1800-03` §4.4c.
`0x14f9141c0` (Conditions, Rotation.xyz, RotationSpeed, Oscillation, Spring*, Alignment) — ANIMATION_TRANSFORM
candidate.

## 2a. Data check over every shipped `.cfg` (2026-11-27)

`IslandViewer --cfg-audit <game> <out>` now loads every document through the table
(`src/IslandEditor.Viewer/EngineConfig/`), report `<out>/cfg-engine-table.txt`: **7,927 documents, 261,955 config
nodes.** Tags present in the files that the type's serializer does not read:

| type | nodes | unread |
|---|---:|---|
| PROP, ORIENTATION, ANIMATION, FILE, PROPCONTAINER, PARTICLE, VISIBILITY, COLOR, COLLISION, UNEVENTERRAIN, BONELINK, DAYNIGHT, DAMAGE, DISTANCESCALE, OBJECTLINK | 52,253 … 226 | **0** — the exe field list covers every shipped tag |
| ANIMATION_TRANSFORM | 1,429 | 0 after adding `0x14f9141c0` (its 11 fields = the 11 shipped tags) |
| SEQUENCE | 27,767 | `Track` 40,828 — **traced 2026-11-28**: `FUN_141cc8f30` (Track/TrackID) and `FUN_141cc93d0` (TrackElement/Type), four element classes in `FUN_141e5d2a0`; field map in `ANNO1800-03` §4.4a |
| MAIN | 7,927 | `AdditionalData` 651 — **not read** (2026-11-28): `0x141cc5e30` does not read it and the exact string has no occurrence in the exe (raw scan; only `C_AdditionalDataConsole` contains the substring). Dead serialized data, no viewer action. |
| LIGHT | 1,917 | `Width`/`Height`/`NoFog`/`DoubleSided` 133 each — **not read** (2026-11-28): the serializer reads through `AdaptTerrainHeight`, the property dispatch stops at id `0xb1`, and `NoFog`/`DoubleSided` have 0 ASCII/UTF-16 occurrences in the exe; dead serialized fields, no viewer action (`ANNO1800-03` §4.4b) |
| MATERIAL | 27,591 | 209 tags: `TerrainAdaption`, `ADJUST_TO_TERRAIN_HEIGHT`, `VERTEX_COLORED_TERRAIN_ADAPTION`, `cDiffuseColor.*`, `*_ENABLED`, `cModel*Tex`, … — the shader parameters/defines. The serializer reads only `Name`/`ShaderID`/`ShaderIndex`/`VertexFormat`/`NumBonesPerVertex`; the generic parameter path `0x141cd5930`/`FUN_141cd6000` resolves names from the material table, but its callers are all inside the binder `0x141cd5...`/`0x141cd9...` material code — **not** the `.cfg` MATERIAL serializer/loader. The 209 `.cfg` tags are therefore **authoring/bake data**, not an engine runtime reader: `.cfg` MATERIAL runtime = 5 fields + shader defaults, and the `.bfg` material table is the parameter source. `TerrainAdaption`/`VERTEX_COLORED_TERRAIN_ADAPTION` are not exe strings |
| MODEL | 19,603 | **CONFIRMED 2026-11-28** — derived serializer `0x141cb04b0` + base `0x141c99d40`: base reads `Transformer` `+0x18`, `CollisionShapes` `+0x30`, `Materials` `+0x48`, `MaterialLODInfos` `+0x60`; derived reads `Name` `+0x78`, `FileName` `+0x98`, `IgnoreRuinState` `+0x15a`, `Animations` `+0xb8` (`FUN_141c98090`, tag `0x1451ef110`) |
| DECAL | 3,573 | `Transformer` 2,154 — the serializer reads every other shipped tag (3,573 each; detail fields 3,533). Resolved 2026-11-28: `0x141c9f530`, §2. |
| CLOTH / BILLBOARD | 1,251 / 5 | **CLOTH CONFIRMED 2026-11-28** — serializer `0x141c931b0` (vtable `0x1451efdf0` slot `+0x38`) + base `0x141c99d40`: `Name` `+0x78`, `FileName` `+0x98`, `AdaptTerrainHeight` `+0xb8` b, `UniqueSimulation` `+0xb9` b, `AllowLocalWind` `+0xba` b, `LocalWindDirection` `+0xbc` r, `WindStrength` `+0xc0` r, `Gravity` `+0xc4` r, `LineSize` `+0xc8` r, `CollisionIndex` `+0xd0` (u32 vector). **BILLBOARD CONFIRMED 2026-11-28** — serializer `0x141c8ea80` (vtable `0x1451f0258` slot `+0x38`) + base `0x141c99d40`: `Name` `+0x78`; `Points` block `+0x98`, count `+0xa0`: `Pos%d.x` `+0`, `.y` `+2`, `.z` `+4`, `Size%d` `+6`, `Tex%d.x` `+8`, `.y` `+0xa`, `.z` `+0xc`, `.w` `+0xe` (16-bit); `Colors` block `+0xd0`, count `+0xd8`, `Color%d.r`... |

## 4. `.rdm` skeletons and BONELINK (data-side, 2026-11-27)

Read from the shipped bytes (no exe): root `+0x0C` → one 32-byte record per skeleton, word 0 → block of **84-byte
joints**: `+0x00` name, `+0x04` float3 translation, `+0x10` float4 quaternion (x,y,z,w), `+0x20` int32 parent
(−1 root), `+0x24`/`+0x30` two float3. Same triple as the runtime link record (`RD3D-ANIMATION.md` §2.3).

**A joint is its inverse bind pose** (two independent checks): the resident biped chain Pelvis 0.327 → … → HeadNub
0.652 only lands inside the mesh bounds (y 0 … 0.642) when inverted, and the airship rotors (identity rotation,
t.y −1.58) lie inside the hull (y −0.877 … 5.617) only at −t. Rest pose in model space: `q⁻¹`, `−(q⁻¹·t)`.
Mirrored joints (e.g. `Bip01 L Hand`, y −0.504 vs R Hand +0.521) cannot be inverted from the quaternion; the
viewer rejects a rest position outside the mesh bounds and keeps such an entry held, printed.

Viewer: `src/IslandEditor.Viewer/Assets/RdmSkeleton.cs`, `ObjectConfig.BoneFrame` (BONELINK → MODEL `ModelID` frame ∘
bone rest pose). `campaign_colony01_prologue`: held parts **402 → 15** (the 15 are VISIBILITY gates); 27 links
placed, 0 held — all resident figures: hats on `Bip01 Head` (y 0.515–0.564), carried goods on `Bip01 Spine/Spine1`
(y 0.353–0.429). Still INFERRED: that the engine draws a non-animated object at the rest pose (the frame-0 pose of
its running sequence would be the exact answer).

## 5. MATERIAL `ShaderID` → model effect (data-side, 2026-11-27)

Census of the 7,927 shipped `.cfg` (`--cfg-audit`, `cfg-engine-table.txt`) grouped MATERIALs by `ShaderID`; each
family's distinctive define was then looked up in the shipped `data/shaders/fx/model_*.fx` sources. A define declared
by exactly one effect names that family's effect. INFERRED (data match, not the engine's table — DS owns that):

| ShaderID | materials | distinctive key | effect |
|---|---:|---|---|
| 6 | 619 | `TEXTURE_ATLAS_ENABLED` | **`model_decal.fx`** (only effect declaring it) |
| 9 | 2 | `FRAME_BLEND_MODE` | `model_frame_cycle.fx` |
| 7 | 217 | `FLOW_MAP_ENABLED`, `cWater*Tex` | `model_water.fx` |
| 4 / 5 | 16 / 575 | `CUT_OUT_TERRAIN` | `model_cutout.fx` / `model_volume_cutout.fx` (which is which not split) |
| 16 | 1 | `PLANET_ENABLED` | `model_planet.fx` |
| 17 | 5 | `FOAM_ENABLED` | `model_planet_water.fx` |
| 8 | 20,611 | (general set) | `model_pbr.fx` (no unique key; the default family) |
| 0 | 1,263 | `cCloth*Tex` | cloth effect |
| 1, 2, 14, 18 | 3,506 / 165 / 162 / 449 | — | not matched |

`model_decal.fx`: `#define FORCE_ALPHA_BLEND`, `USE_ALPHA_REF` commented out (:2-3); `sbModelDecals` =
`ZWriteEnable FALSE` + `PREMULT_ALPHA_BLEND_STATES` (:76-80); `ApplyDepthBias(…, 0.01)` (:57). The viewer now draws
ShaderID 6 MODELs in the blended decal pass with those states (`PropModel.ModelDecal`); before, the generic model
path alpha-tested them at 0.3 with depth write, which drew the harbor dirt stains
(`landscape/terrain/decals/harbor/*.cfg`, `plane.rdm`) as hard-edged dark speckles.

## 3a. Reconciled with other docs (2026-11-27)

- **DECAL serializer vs `engine/ANNO1800-CFG-DECALS.md` (`FUN_141c9f530` "DECAL node reader") — RESOLVED 2026-11-28.**
  `0x141c9f530` **is** the DECAL per-type serializer. Its class vtable is `0x1451ef298`; slot `+0x8`
  (`0x1451ef2a0`) is `0x1407c6580` = `MOV EAX,0x7; RET` (the ConfigType getter), and slot `+0x38`
  (`0x1451ef2d0`) holds `0x141c9f530`. The constructor is `0x141c9f4e0` and the destructor
  `0x141cff860` deletes a `0x110`-byte object, the same size the factory pools for DECAL (§1). The earlier
  "not among the 28 callers of the base serializer" test was a direct-call test; this serializer is reached
  through its class vtable slot, not a direct call, so the test could not see it. It does not call the shared
  base serializer `0x141c96fc0`; it reads its own `Name` and `Type`. The getter lead in the previous version
  of this bullet is exactly the `0x1407c6580` function above.
- **MODEL count 19,603 (here) vs 20,824 (`audit/READER-PRP-2026-11-10.md`).** This census counts MODEL nodes reached
  through the engine's `<Config>` list reader only. The difference (1,221) is a counting scope, not a loss: the
  engine-table loader produced output identical to the previous reader on 7,927/7,927 files (models, props, files,
  cloth, non-drawable, undeclared meshes). Which nodes the other count adds (non-list containers, unread types) is
  not established.

## 3. Open

- MODEL (2), CLOTH (3), BILLBOARD (6) serializers: not among the 28 base callers; they likely chain
  through a parent class (FILE/PROPCONTAINER pattern). NOT FOUND. DECAL (7) is resolved (§2, §3a):
  `0x141c9f530`, vtable `0x1451ef298` slot `+0x38`, getter `0x1407c6580 MOV EAX,7`.
- DECAL `Transformer` (2,154 shipped nodes): not read by `0x141c9f530`; the nested `ORIENTATION_TRANSFORM` /
  `COLOR_TRANSFORM` sample in `birdscat.cfg` suggests a child-list reader, not traced. OPEN.
- How the engine combines the text `.cfg` with the `.bfg` (which has `ConfigType`, `ProbeGrid` and `LowPolyData`
  but no `FileName`): `0x141e5ed70` / `0x141e5edf0`, decompile in `%TEMP%\claude\fdb-trace\bfg.c`, not analysed.
  Leads from `docs/anno1800/readers/data/ENGINE-NAME-FUNCS.tsv` (name → containing function by `.pdata`):
  `rd3d::OptimizeFileConfig` `0x141df5130` sits directly after `0x141df4970`, the fourth user of the ConfigType
  table (`0x141df4b18`) — the `.bfg` may be the shipped output of this optimizer (INFERRED, untested);
  `rd3d::CLowPolyData::Add` `0x141cd9050` (the `.bfg` `LowPolyData` block); `rdsdk::CResourceHandler::LoadResourceDirectImpl`
  `0x141f78c80` (the generic file load the `.bfg` path is handed to, per `ANNO1800-ENGINE-FILE-LOADERS` §`.cfg → .bfg`).
- `0x141c99d40` (MaterialLODInfos, getter 0) is a method of `rd3d::CConfigMaterialTransformData`
  (`ValidateMaterialNames` `0x141c9a070` is its neighbour, same name table) — INFERRED from the name table only.

Handed to the deepseek agent for the exe side (2026-11-27); this session works from the docs from here on.
