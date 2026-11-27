# Public sources vs the local evidence (Anno 1800)

Game: 1800        Topic: engine
Status: current
Last verified: 2026-11-08 (mtime)
Supersedes: -        Superseded by: -

Status: **secondary sources only.** Nothing in this file is evidence for an address, an offset or a
format field. A public claim can do exactly two things here: **corroborate** a value the exe or the
shipped data already produced, or **raise a question** that then has to be settled locally. Where a
public claim and a local reading differ, the local reading wins and the difference is written down.

Why keep them at all: an independent observation from a different machine, a different build and a
different capture is a genuine second method. When it lands on the same number as a live read, that
number stops being one tool's opinion.

---

## 0. Sources

| # | source | type | date | what it can corroborate |
|---:|---|---|---|---|
| S1 | Thomas Poulet, *Anno 1800: Frame Analysis* — <https://blog.thomaspoulet.fr/posts/anno-1800-frame-analysis/> | RenderDoc capture + shader disassembly, third party | 2025-08-16 | frame structure, render-target formats, terrain array, light buffers, water, SSAO, post, UI |
| S2 | Ubisoft Mainz, *DevBlog: The Anno Engine* — <https://www.anno-union.com/devblog-the-anno-engine/> | developer statement | 2021-11-03 | engine naming and history; terrain rework for 2205 |
| S3 | Ubisoft Mainz, *DevBlog: Fire and Destruction* — <https://www.anno-union.com/devblog-fire-and-destruction-the-job-of-a-technical-artist/> | developer statement | 2026-05-21 | Anno **117** vertex animation (two animation textures) |
| S4 | anno-mods *Modding Guide* — <https://anno-mods.github.io/modding-guide/>: `Edit-Island-Meshes`, `Mesh-Height-Maps`, `particles` (`.rdp`), `fc-files-guide` | community documentation | current | `.tmc` island mesh workflow and `GroundObjects`; `.ifo` `MeshHeightmap` is a **building** map; `.rdp` decode; `.fc` terminology |
| S5 | PCGamingWiki, *Ubisoft Mainz* — <https://www.pcgamingwiki.com/wiki/Company:Ubisoft_Mainz> | community database | current | engine label "RD3D" for 1800, "Empire Engine" for 117 |
| S6 | Ubisoft Mainz, *DevBlog: Island creation* — <https://www.anno-union.com/devblog-island-creation/> | developer blog | 2018-01-25 | how an island is authored: World Machine base, then construction/harbour areas, mining slots, vegetation in-engine |
| S7 | Aaron Scherzinger, *All Rays Lead to Rome: Next-Gen Graphics in Anno 117: Pax Romana*, GDC 2026 — <https://gdcvault.com/play/1035731/All-Rays-Lead-to-Rome> | conference talk, abstract public | 2026 | **Anno 117 only** — see `docs/anno117/23-PUBLIC-SOURCES.md`; listed here so it is not mistaken for 1800 evidence |
| S8 | anno-mods **Blender-Anno-1800** addon source — `io_annocfg/anno_objects.py`, `io_annocfg/operators.py` — <https://github.com/anno-mods/Blender-Anno-1800> | working community importer (code) | current | `.cfg` container set and DECAL schema, a second `ShaderID` table, `PropGrid` instance shape, `BezierCurve` knots, terrain caveat |
| S9 | Simon Schreibt, *Anno 1800: Shadows of Beauty* — <https://simonschreibt.de/gat/anno-1800-shadows-of-beauty/> | art-technique article, screenshots | 2025-02-12 | the sun is kept relative to the camera (shadows always fall left→right), with an option for a fixed world sun and the compositional reason |

S1 is the only source that observes the running game at the GPU level. It is still not evidence:
it reports what a capture showed, without addresses, on an unknown build and unknown settings.

---

## 1. Corroborated: the same number from two independent methods

| # | public claim (S1 unless noted) | local counterpart | verdict |
|---:|---|---|---|
| C1 | terrain node textures live in an array of **763 slices of 512×512**; "sized to fit the memory budget and update cadence" | live read of the running game: `array+0xb2` = **763** on all four arrays, formula `trunc(209,715,200 × 1.55) / 425,984 = 763.08 → 763` (`docs/anno1800/audit/LIVE-READ-2026-11-07.md:13`) | **agrees exactly.** The author guessed "memory budget"; the local read supplies the budget (`settings+0x164` = 200 MiB) and the factor (`+0xb0` = 1.55). |
| C2 | 512×512 node slices; a 512² bake target and a 128² compress target | `RENDER-FEATURE-INVENTORY.md`: bake `512²`, bake compress `128²` | agrees |
| C3 | `MAX_POINT_LIGHT_COUNT 2048`, `MAX_SPOT_LIGHT_COUNT 1365`, 2 / 3 `float4` per light | shipped `functions_lighting_base.fxh` as recorded in `archive/testings/RD3D-CLASSES.md:404-405`: `MAX_POINT_LIGHT_COUNT 2048`, `MAX_SPOT_LIGHT_COUNT 1365` | **agrees exactly**, including the two odd-looking maxima |
| C4 | clustered forward lighting (`LightClusterBuffer`, `LightIndexTex`) | `NUM_LIGHT_CLUSTERS_X 32`, `_Y 16`, `_Z 16` (`RD3D-CLASSES.md:391-393`); `ENGINE-TERRAIN-SURFACE.md` two loops over `cLightClusterBuffer` | agrees |
| C5 | sky cubemap rendered at **64×64**, mips 32/16 | `RTT_SKY_CUBEMAP` "64×64, kind 5" (`RENDER-FEATURE-INVENTORY.md`) | agrees |
| C6 | material map is **`R32_UINT`**, used as a bitfield to select layers | `ANNO1800-MATERIAL-BLOCK-RULES.md`: `MaterialIDs2` / `MaterialAlphas2` are one `R32_UINT` per block, **6 slots × 5 bit**, `/31.0` | agrees on format and on the 5-bit packing |
| C7 | scene colour is **`R16G16B16A16_FLOAT`**, **4× MSAA** | `ANNO1800-VIEWER-STANDIN-AUDIT-2026-11-07.md`: `g_ColorInput` = `R16G16B16A16_FLOAT`; `ENGINE-AA-SSAO-BLOOM.md`: "AA is MSAA only" | agrees |
| C8 | forward pipeline with a depth prepass writing depth + normals + stencil | `ENGINE-PRIORITY.md` / `ENGINE-PASS-INVENTORY.md` / `ENGINE-AA-SSAO-BLOOM.md` | agrees |
| C9 | two shadow cameras packed **vertically into one atlas**, different inclinations | `ENGINE-SHADOWS.md`: **one** map, screen-space partitions `cShadowPartitionDivision[4]`, 4 configured, 2–3 active depending on sun angle; `ENGINE-SHADOW-PASS.md`: 2048×2048 | **consistent, not identical.** A 2-partition configuration is exactly two rects packed in one map. The capture shows the 2-partition case; the engine can run 1–5. |
| C10 | UI is **Phoenix** (shared Ubisoft technology) | `ENGINE-PHOENIX-MODULES.md` (155-entry registry); runtime cache compiles `phoenix_gui` **55 variants** | agrees, and the runtime cache explains why that shader has the most variants |
| C11 | terrain bake = render ground layers from the material map, then apply decals on top | `CRENDERENGINE.md` pass list (`Terrain (Z Pre-Pass)`, `Decals (Z Pre-Pass)`, …); `TERRAIN-BAKE.md` ten techniques | agrees in order |
| C12 | FFT wave simulation: large + small waves, small waves **512×512** split `XZ`/`Y`, local sim 2048×2048 displacement + motion | `ENGINE-WATER.md` / `ENGINE-WATER-IMPL.md`: per-cascade FFT, `32×32` technique stages, indirect draw per cascade | agrees on the FFT split; the exact 2048/512 pair is not separately recorded locally |
| C13 | SSAO at quarter resolution, separable blur, on async compute | `ENGINE-AA-SSAO-BLOOM.md` compute chain | agrees |
| C14 | islands are authored as a World Machine terrain base, then **construction areas**, harbour areas, mining slots and vegetation placed in the engine (S6) | `ConstructionArea` is a shipped island `gamedata.data` field (`archive/testings/NAMES.md`); mining blockers are shipped `.cfg`/`.rdm` models (`island/OBJECT-CONFIG.md`); vegetation is the prop-set chain of `ENGINE-VEGETATION.md` | agrees that these are authored, first-class concepts; the exact local field names for harbour and mining are not the same strings |
| C15 | a community tool (pan324 `anno1800_seedfinder`) reads `.a7minfo` **`ActiveMapRect`** as `x0, y0, x1, y1` and derives the island size as `x1−x0`, `y1−y0` | **all 301 `.a7minfo` decoded, 0 failures** (`engine-a7minfo-activemaprect.tsv`): the interleaved order is valid on **301/301**, the split order (`x0,x1,z0,z1`) is never the only valid reading and is invalid on **142**; **252/301 islands (83.7%) have a rect smaller than the map** (49 are full). Example: `moderate_battlesite_01` map 256×256, rect `56 64 208 200` → 152×136 at offset (56,64). | **field order proven; the audit's `<4i x0,x1,z0,z1>` is wrong.** The viewer does not read the field at all (C15 defect, below) |

C1 is the strongest single item: a third-party RenderDoc capture and our `ReadProcessMemory` live read
produced the same **763**, and the local formula explains it. Two machines, two methods, one number.

| C16 | the sun is kept **relative to the camera** by default, so shadows always fall left-to-right; a menu option fixes the sun in world space, and the article shows why (a world sun behind the camera makes the scene look flat) (S9) | `engine.ini` `RenderEngine.LightBoundToCamera = true` (`archive/testings/ENGINE-SETTINGS.md`, `RD3D-CONFIG-KEYS.md` `+0x38` default 1); `cLgtCamBoundActive` / `cLgtDirectionBound` in the shipped constant headers; live-read azimuth rule (`audit/LIVE-READ-2026-11-06.md`, "Sun bound to the camera") | agrees; the article supplies the **reason** and the visible toggle, not a new mechanism |

**C15 and the viewer.** `ActiveMapRect` is declared on `IslandMetadata` and `IslandRootDefinition` and
**never assigned or read** anywhere in `src` (verified by a full `src` scan: two files, declarations
only). So the rect is not parsed at all today and the viewer frames the full grid. With 252/301 islands
carrying a smaller rect, framing and the effective island extent are wrong for those islands; a visible
bug has not been demonstrated yet. The measurement half of the plan's step 2 is done; the viewer change
is still held.

A note on **1068 vs 763**: `1068` is the constructor default with `0x13600000` (310 MiB) and `1.4f`
(`ENGINE-TERRAIN-BAKE-ARRAYS.md`); `763` is the live value after `enginesettings` overwrote both
(`200 MiB`, `1.55`). Both are correct for their inputs; the viewer must use the quotient, never a
literal (`LIVE-READ-2026-11-07.md:13-16`).

---

## 2. Public observations with no local counterpart yet — verify in the exe, do not adopt

These are leads. None is used by the viewer until an address or a shipped line proves it.

| # | public observation | what would settle it |
|---:|---|---|
| O1 | **stencil class values**: Default `0x00`, Building pad `0x10`, Building water `0x11`, Boat `0x01`, 3D icons `0x88`, Sea `0x04` | the `OP_SETSTENCILREF` / depth-stencil writes in the pass bodies; a `grep` for the constants near the pass registration table `0x141c389b0` |
| O2 | ~**10–11 layers** contribute to one terrain tile | the per-tile material layer loop in `psBakeSplat`; note the local 6-slots-per-block rule, which is a different granularity (6 IDs per 5-bit block vs total distinct layers per tile) |
| O3 | diffuse compressed with a custom compute shader, "**most likely BC7**" | the compress dispatch's `DXGI_FORMAT`; the local reader already names `TerrainCompress.NormalTexBC5` for normals, so BC7 for albedo is compatible but unproven |
| O4 | ~**500** UI `DrawIndexedInstanced` calls, one per element, **nine-slicing**, single-channel SDF text | the Phoenix draw path; not modelled locally and not needed by the island renderer |
| O5 | particle buffers `ParticlePerConfigData` (max 128 types), `ParticlePerConfig`, `ParticlePerDrawCall` (512 systems); textures `ParticleBornTex`, `ParticleColor/Position/Rotation/ScaleTex`, `ParticleMovieTex` | the `.rdp` reader's constant/tex layout (`READER-UNREAD-FORMATS.md` classifies `.rdp` as not read) |
| O6 | post stack = **7 draw calls**: bloom extract, blur H, blur V, resolve + tone map + composite, LUT | `ENGINE-POST-CONSTANTS.md` order table |
| O7 | shadow pass uses **compute frustum culling** and `ExecuteIndirect` **per mesh instance** (non-bindless) | `ENGINE-SHADOW-PASS.md` §5 and the culler entry; the per-instance limit is a performance observation, not a format fact |
| O8 | terrain has **8K tint + 8K grit** textures over the play area | local level-0 tint atlas is world-size dependent (`2048` at WS 64 … `8192` at WS 768, `ALL-ISLAND-TESTS.md`), so "8K" is the large-world capture; the global grit atlas is not recorded locally |
| O9 | *(closed 2026-11-08 — promoted to C15; the field order is proven and the population measured)* | see §1 C15 and `engine-a7minfo-activemaprect.tsv` |

O1 is the most useful: it is a small, checkable set of constants, and if it matches the pass bodies it
turns into a genuine second method for the stencil classification.

---

## 3. Engine naming — what the developers actually say

S2, written by the developers in 2021:

> "while we have been calling it the 'Anno Engine' a few times already in this article, this is
> actually not quite right: **Officially, our engine does not even have a name**, even though the idea
> to name it in some way was discussed a few times over the years."

So, for Anno 1800:

- **official name: none** (developer statement, S2);
- **binary namespace: `rd3d`** (`rd3d::CSession`, `rd3d::CMessageQueue`, `rd3d::CTerrainIsland`, …) —
  this is the only name the executable itself supplies;
- **"RD3D"** is the label the community database uses (S5);
- **"Empire Engine" is Anno 117**, not 1800 (S3, S5; PCGamingWiki lists 117 under Empire Engine).

Do not write "the Anno 1800 Empire Engine". Empire Engine is the next generation; a 117 finding is
re-established in the 117 binary before it is used there (`AGENTS.md`, "Never carry a finding between
games").

S3 is worth one line for the port: Anno 117 vertex animation uses **two animation textures**
(translation + rotation) plus the fractured mesh. Anno 1800 ships `data/shaders/fx/model_vertex_anim.fx`
with the same name. The names agree and the technique is plausible for both, but S3 describes 117 and
is **not** proof of the 1800 implementation.

---

## 4. What the public sources do **not** settle

Recorded so no future reader expects these to fall out of a web search:

- **hash1** — `1322b0adf14ac311be950389d1a13dc9` is not documented anywhere public; it is a constant in
  every container, shipped and runtime (`ENGINE-SHADER-CACHE-KEY.md`).
- **`LocalDefines`** — the compile-time vector for the 52,128 unmatched containers and for all 81
  runtime `.fxo` is built by the caller at request time; no public source describes it.
- **Function boundaries, vtables, offsets** — nothing public maps the obfuscated RTTI or the
  `rd3d` classes; that work stays with Ghidra.
- **The 18 bytecode-less `.fxo` families** — no public catalogue.
- **The `.ctt`/`.tmc` field semantics** — the community interpreters (S4, and the copies already in
  `reference/decoded/native-islands/tools/`) describe the *document shape*, not the renderer's use of
  it; the exe remains the authority for semantics.

---

## 5. Priority leads (2026-11-08)

The five questions that were searched for next, each with what the public sources actually say and
what the local evidence already holds. A "no public source" row is a result too: it says the local
work is the only source, so it must be finished locally.

### 5.1 How `.cfg` decals are projected onto terrain, and what `ShaderID 2` does

**The full trace now lives in `ANNO1800-CFG-DECALS.md`** (population, four `<Type>`s, `decal_pbr.fx`
vertex/instance data, the three decal passes, and its open items). This section records only the
`ShaderID` measurement and the addon conflict.

| layer | evidence |
|---|---|
| public | **nothing found.** The guide's `.cfg` material (Blender import) and `.fc` pages do not describe decal projection, and no source explains `ShaderID` values. |
| local — pass | decals are **pass 4, `Decals (Z Pre-Pass)`**, pass object `0x141c39340` → body `0x141ccdf00` (`ENGINE-PASS-INVENTORY.md`, `ENGINE-PRIORITY.md` §11) |
| local — shaders | `decal_terrain.fx`, `decal_pbr.fx`, `prop_decal.fx`, `prop_decal_detail.fx`; `ENABLE_CLUSTERED_DECALS` in the shipped headers (`ENGINE-RENDERER.md`) |
| local — distance | "Decal Detail" scales the detail distance by `240` (`DAT_14550de54`, `ENGINE-GRAPHICS-SETTINGS.md`) |
| local — `ShaderID 2` | the viewer maps `2 → Glass` (`GameProfiles.cs:24-36`), but `HARDCODE-CORE.md:71` classifies the **whole table as "project decoding"**. The shipped fields now corroborate the glass part and add a second use — see the histogram below. |
| local — population | **full population measured (2026-11-08): 7,927 `.cfg` read, 0 failures, 6,850 with a `<ShaderID>`, 13 distinct ids.** Decoded bytes **156,481,998**, exactly the `.cfg` total in `FORMAT-INVENTORY.md` — the scan is the whole live population, not a sample. Histogram: `engine-cfg-shaderid.tsv`. |
| public — two mappings | the same guide independently labels two ids: `ShaderID 0` on a **cloth** `.cfg` (`guides/clothes.md:91`) and `ShaderID 8` on a **model** `.cfg` (`guides/rdm_animations.md:340`). Both match the viewer's `0 → Cloth` and `8 → Model`. | still community evidence, but it is a second opinion on exactly the two ids where the viewer and the histogram agreed |

**Histogram result.** `ShaderID 2` is **not rare: 165 occurrences in 163 files**. It has two shipped
uses, both proven by the material block:

- **glass buildings** — `cGlassReflectivity` 0.653 (markethall) / 0.800 (pedestriancrossing);
- **`Terrain-Baked` decals** — the `data/*/graphics/landscape/terrain/decals/**` files I sampled carry
  `ShaderID 2` with `cDiffuseOpacity 0.3`, `HEIGHT_MAP_ENABLED`, `NORMAL_ENABLED`,
  `ARCTIC_SHADING_ENABLED`, `ICE_SNOW_ENABLED`.

**Correction (2026-11-08, from `ANNO1800-CFG-DECALS.md`).** That second bullet is only the
**`Terrain-Baked`** subset, not "terrain decals". The dedicated trace counted every `DECAL` node in the
same 7,927 files (2,570 files contain `<Decals>`, 3,573 nodes):

| `<Type>` | nodes | `ShaderID` | drawn as |
|---|---:|---|---|
| `Terrain` | 3,497 | **1 (all)** | a surface, via `decal_pbr.fx` |
| `Terrain-Baked` | 67 | **2 (all)** | into the terrain bake (`vsBakeDecal`/`psBakeDecal`), not a surface |
| `Vehicle` | 7 | 1 | shared shader |
| `Projected` | 2 | 1 | shared shader |

So **drawn terrain decals are `ShaderID 1`, and `2` is the baked variant** (whose `cDiffuseOpacity 0` +
normal map only bakes the normal into the terrain). `2` remains glass + baked decal; it is not the
drawn-decal id.

**Two ids are not mapped at all:** `4` (16 files: river mine pump, tunnel, digging hole) and `5`
(474 files: schooners, irrigation channels, effects). `GameObjectShaders.For` returns `null` for them
and the object pass reports `UnknownShader` — visibly unimplemented rather than silently mis-rendered.
That is 490 files, and it is a defect independent of what the ids mean.

**Verdict: the histogram is done.** `2` is glass + `Terrain-Baked` decal; ids `4`/`5` are
position-only cutouts (vertex-format evidence, name from the addon), and the drawn `Terrain` decal is
`1`.

**A working importer disagrees with our table on five ids (S8).** The Blender addon's
`model_shaders_by_id` is a second, code-level mapping for `MODEL` materials:

| id | viewer (`GameProfiles.cs`) | addon (S8) | verdict |
|---:|---|---|---|
| 0 | Cloth | Cloth | agree |
| 1 | **Model** | **Decal** | **viewer refuted, addon confirmed**: 3,463/3,503 id-1 materials use `P3f_N3f_G3f_T2f_T1f_T1f_T1f`; **all 3,497 `Terrain` DECAL nodes use id 1**, and `decal_pbr.fx`'s vertex input matches that format (`ANNO1800-CFG-DECALS.md`) |
| 2 | Glass | Glass | agree (and the decal use above) |
| 4 | — | **MineCutout** | viewer gap; the paths (river mine pump, tunnel, digging hole) fit a cutout |
| 5 | — | **Cutout** | viewer gap (474 files: schooners, irrigation channels) |
| 6 | **TextureAtlas** | **Destruct** | **viewer confirmed by the shipped define**: the sampled id-6 material (`airship.cfg`) sets `TEXTURE_ATLAS_ENABLED=1`. The addon's "Destruct" is contradicted for that file |
| 7 | Water | Liquid | agree |
| 8 | Model | Default | agree (5,627 files) |
| 9 | Flipbook | — | viewer-only |
| 14, 16, 17 | Interface | — | viewer-only (UI ids; the addon does not model UI) |
| 18 | LowPoly | Mockup | agree |

**The id is only half the signature.** Cross-tabulating all **27,588 material blocks** (6,850 files) by
`(ShaderID, VertexFormat)` — `engine-cfg-shaderid-vertexformat.tsv`, 36 pairs — shows each id has a
dominant vertex layout:

| id | dominant format | materials | reading |
|---:|---|---:|---|
| 0 | `P3f_N3b,T2f` | 1,258 / 1,263 | cloth |
| 1 | `P3f_N3f_G3f_T2f_T1f_T1f_T1f` | 3,463 / 3,503 | unpacked 3-UV family — **not** the model layout |
| 2 | packed 86, unpacked `P3f_…` 67 | 165 | **two variants**: glass (packed) + `Terrain-Baked` decal (unpacked) |
| 4 | `P4h` | 15 / 16 | position-only cutout |
| 5 | `P4h` | 472 / 575 | position-only cutout |
| 6 | `P4h_N4b_G4b_B4b_T2h` | 602 / 619 | texture atlas |
| 8 | `P4h_N4b_G4b_B4b_T2h` (+ `_I4b`) | 13,957 + 6,461 | generic model |

Consequences:

- **`1 = Model` is refuted.** id 1 is a distinct unpacked family; the generic model family is id 8.
  The addon's "Decal" is the better label.
- **The id alone is not enough.** id 2 carries both a glass variant (packed) and a terrain-decal
  variant (unpacked), so `2 = Glass` describes only the packed one.
- **`6 = TextureAtlas` is confirmed** by the shipped `TEXTURE_ATLAS_ENABLED` define and the packed
  format; the addon's "Destruct" is contradicted.
- **4 and 5 are position-only (`P4h`) cutouts**, matching the addon's `MineCutout` / `Cutout` and the
  paths (mine pump, tunnel, digging hole; schooners, irrigation channels).

A correct `ShaderID → family` map must therefore key on the **pair**, or at least add ids 4 and 5 and
split id 2 by vertex format.

### 5.2 The `.rdp` particle format

| layer | evidence |
|---|---|
| public (S4 `particles`) | decoded XML: `P_Starts`, `P_Ends`, `P_Materials`, `TotalTickCount`, `T_Positions`, `T_Rotations`, `T_Scales`, `T_Colors`; positions `-1..1` × `<Extents>`, rotations `0..359.9°`, scales `0..1` × `<MaxScale>`, colour per channel |
| local — interpreter | `FileDBReader-3.0.3/FileFormats/rdp.xml`: `P_Starts`/`P_Ends` `UInt16`, `P_Materials` `Byte`, `T_Positions` **`Int16`, −32767..32767 → −1..1 × Extents**, `T_Rotations` `Byte` **0..255 → 0..360°**, `T_Scales` `Byte` **0..255 → 0..1 × MaxScale**, `T_Colors` `Byte` **BGRA**; ticks = `Σ (P_Ends − P_Starts) % FrameCount + 1`; positions relative to `<Center>` |
| local — shipped population | **307 `.rdp`, 54.7 MB**, first bytes `<FrameCount>141</><FrameTime>33.333332</><Looped>1</>` (`ARCHIVE-SCAN-2026-11-07.md`); not read by the viewer (`READER-UNREAD-FORMATS.md`) |

**Verdict: the two sources agree, including the exact quantisation — but both are community-made**
(the guide and the FileDBReader interpreter), so this is a **lead until tested against all 307 shipped
files**. One wording trap: the raw
`T_Colors` stream is **BGRA**; the VSCode tool's simplified XML shows `<ColorARGB>`, which is a
re-ordering for readability, not a different byte order. This is enough to write a `.rdp` decoder that
is correct by construction; the renderer's use of it (waterfalls, smoke) is still open.

### 5.3 Rivers and lakes from their splines

| layer | evidence |
|---|---|
| public | **nothing river-specific.** The `.fc` guide defines `Spline` only as "a curve in 3D space" (it is about actor paths, not water). |
| local | **536 river paths on 114 islands, 6 lake paths on 6 islands** (`island/WATER-AUDIT.md`); `River`/`Lake`/`CoastLine` splines with knots `p/i/o/w` and `WaterColor` (`ANNO1800-117-PORT-TRANSFORM-SPEC.md` §5); `WaterInfos` / `WaterFlow` / `RiverGrid` read on 301/301. **Correction:** `0x141e42270` is the *Render Inland Waters* pass body (pass 46), i.e. the consumer — it binds four targets and calls `BeginTerrainTechnique` 3/4/5 over the object list at `[0x1462bc7b0 + (i+2)*0x18]`. The spline-vs-grid question belongs to that list's producer (`ANNO1800-WATER-WEATHER-PLAN.md` §2) |

**Verdict: public sources add nothing.** The open question stays local: is the river surface a spline
ribbon built from the knots, or a grid driven by `WaterInfos`? **`0x141e42270` has been eliminated as the
builder** (it is the pass body; see the row above). The next step is the producer of the per-group list
at `[0x1462bc7b0 + (i+2)*0x18]`.

### 5.4 `WaveSize` and the ocean patch length (two different 800s)

**Correction (2026-11-08).** An earlier version of this row said "800 is the shadow far plane, no third
number". That was wrong: **two independent values are both 800**, and one does not explain the other.

| layer | evidence |
|---|---|
| local — ocean patch | `cOceanPatchLength` = `sim+0x00` = `0x45800000` = **4096.0** (`ENGINE-WATER-IMPL.md:167`). This is the proven patch length. |
| local — shadow `800` | `ShadowFarPlane = 800.0`, `shadow.fx:450` (`ShadowPass.cs`). A **shadow** constant. |
| data — ambient `800` | **`WaveSize` = 800 in `<Water>` of `moderate_01.xml`.** Other ambient files carry their own value; this is per-ambient game data, not a global constant. (Checked against the shipped ambient file; reproduce by extracting `data/config/engine/ambientsettings/local/moderate_01.xml`.) |
| local — the label bug | `TerrainBuilder.Ambient.cs:155` declares **`water.wave.patchLength` ← `<WaveSize>`**, and `:157` derives **`water.wave.period` = `sqrt(2π·WaveSize/g)`** (deep-water dispersion) from the same value. Both labels treat `WaveSize` as a wavelength. If the live read shows the wind-speed slot, **both** names are wrong, not just one. Only a provenance label today (the viewer has no waves), but it must be fixed before the port. |
| local — what `WaveSize` is | trace points at the **wind-speed slot**; the live read will settle it. Stored at `ambientsettings` `+0x148` next to `WaveAmplitude`/`WaveChoppiness` (`ANNO1800-WATER-CONSTANTS-TRACE.md`). |
| public | **nothing.** `WaveSize 5.02` exists in Anno 117's config (`docs/anno117/05-CONFIG.md`) but that is a different game and must not be carried over. |

**Verdict: 4096 is the proven patch length; `WaveSize` is per-ambient data of an open meaning (likely
wind speed), and the viewer's `patchLength` label on it is a defect to fix.** The shadow `800` and the
ambient `800` are unrelated despite sharing the number.

### 5.5 Ground-cover scatter

| layer | evidence |
|---|---|
| public (S4 `Edit-Island-Meshes`) | the `.tmc` document carries `//GroundObjects/None/FileName`, pointing at `data/graphics/props/terrain_props/vegetation/grass/flowers/_moderate_0N.prp` (`_jungle_0N.prp` in the other region); a ModOp swaps them per region |
| local — record | `GroundObjects` is a `.tmc` page record `{FileName, PositionsXZ, RotationsY, Coverages}` (`archive/testings/FILEDBREADER-SCHEMAS.md`) |
| local — instance count | **502 instances on `moderate_3rdparty06_01`** (`island/GROUND-OBJECTS.md`, `archive/CURSOR-TROUBLESHOOT.md`) |
| local — renderer | vegetation prop sets and fade (`ENGINE-VEGETATION.md`); `prop_grass.fx` |

**Verdict: `GroundObjects` is an authored, per-region list and the viewer already draws it — that much
is proven.** The earlier wording "authored, not procedural" **overclaimed**: the guide proves the
authored list exists, not that nothing else runs. `ENGINE-VEGETATION.md` calls `prop_sets.xml` the
palette for ground-cover scatter and regrowth, so whether a **procedural pass on top** exists is still
open. `PositionsXZ` + `RotationsY` + `Coverages` is the input an authored scatter needs; it says
nothing about a second, procedural one.

**Two distinct prop channels (new, from S4 §5.6).** The guide separates them, and our reader matches:

| channel | lives in | record |
|---|---|---|
| **placed props** (trees, bushes, rocks) | `rd3d.data` `PropGrid` | `<FileNames>` fixed-order list + `<Instances>` with `<Index>`, `<Position>`, `<Rotation>`, `<Scale>`, `<AdaptTerrainHeight>` |
| **ground cover** (grass, flowers) | `.tmc` page `GroundObjects` | `{FileName, PositionsXZ, RotationsY, Coverages}` |

So the 502 instances in `GROUND-OBJECTS.md` are the cover channel, not the tree/rock channel. This does
not settle whether a procedural pass exists, but it does say **two authored systems** are already known.

**A third, procedural-looking channel (S8, §5.7).** A `.cfg` `DECAL` carries `DetailTemplateFileName`
(a `.prp`), `DetailDensity`, `DetailAlphaRef`, `DetailColorKey`, `DetailColorTolerance` and
`DetailScaleRange`. Those are **rules for scattering detail props inside the decal**, selected by colour
key/tolerance — i.e. a procedural detail pass, not a fixed instance list. That is the strongest signal
so far that the "procedural scatter" question is a **yes**, but the addon only imports the decal plane
(it does not evaluate the scatter), so the mechanism still needs the exe or a shipped shader to be
proven.

---

### 5.6 The island data model as the community documents it

Source: S4, the local snapshot at `external/modding-guide-1800`
(`hier0nimus-tutorials/07-skinning-island/readme.md`, `05-making-a-new-session/readme.md`,
`documentation/ifo-file.md`). This is the most useful part of the whole guide: it names the three
documents' roles and two ordering contracts.

| document | fields the guide names | local status |
|---|---|---|
| `gamedata.data` | `GlobalAmbientName` (region "feeling": `south_america_caribic_01`, `DLC03_01`), `VegetationPropSetName` (`Colony`, `Arctic`) | both already in `archive/testings/NAMES.md` |
| `rd3d.data` | `GridWidth`, `GridHeight`, `MaterialSetFileName`, `TintsMap`, `ActiveMap`, `WaterInfos`, `WaterFlow`, `PropGrid` | all already in our reader docs |
| material set (`data/config/engine/material_sets/<region>_01.xml`) | global `GritDiffuseTexture`, `CliffDiffuseTexture`, `CliffNormalTexture`, `SubSurfaceTexture`, `GritTiling 8`, `GritAlphaSharpness 10`, `GritSlope 0.1`; per material `ID`, `Type`, `FileName`, `Repetition`, `AlphaSharpness`, `GroundType`, `ObjectFileName`, `GritEnabled`, `GritDirection`, `GritSlopeThreshold 0.2` | fields already in `audit/RDA-DATA-*.md`, `reference/testings/TERRAIN-MATERIAL-SET.md` |
| map template | `.a7t` + `.a7te` + `.a7tinfo`; `assets.xml` `<MapTemplate>` with `IslandSize`, `TemplateSize`, `TemplateFilename`, `TemplateRegion` (e.g. `Colony01`); 66 templates | `.a7t`/`.a7tinfo` already local; the `<MapTemplate>` asset fields are the useful addition |

**Two ordering contracts** — the real value, because they are behavioural:

1. **Material `<ID>` and list order are the mesh-to-material contract.** The guide: "in the process of
   creating the island, a mesh is linked to a certain material with a certain ID … if we would change
   the order for one material it will be mapped with the wrong part of the island." This independently
   supports our 5-bit material-ID rule and the "do not reorder" warning in
   `ANNO1800-MATERIAL-BLOCK-RULES.md`.
2. **`PropGrid/FileNames` order is the `Instances/Index` contract.** Inserting a prop shifts every later
   index, so a rock becomes a tree. This matches the file-list/index pair our `PropGrid` reader assumes.

**`.ifo` semantics that are new to us** (no local hit before this read):

| dummy / tag | meaning |
|---|---|
| `harbourblock01` | blocks harbour water in front of a building; minimum 5×5 tiles (`0..0.49` = 5 tiles, `0.5..0.99` = 6) |
| `docklandsmodule01` | same, minimum 3×3 tiles |
| `slot_station` | **start position of a river channel**; configured by `BezierPath` / `StartPositionDummyName` |
| `mining_ground` / `mining_mountain` | start / end of the mining `WorkAreaPath` |
| `MeshHeightMap` | dynamic feedback walks on this instead of the terrain (building-level, not island-level) |
| tile scale | 1 tile = `|x| = 0.5`, `|z| = 0.5` |

**What this does and does not settle.** It corroborates the field names and both ordering rules, and it
adds the `.ifo` dummy semantics above. It does **not** explain `.cfg` decal projection (§5.1), does not
describe the island `River` splines (`slot_station` is a *building's* river channel, not the island
spline of §5.3), and does not say whether a procedural scatter pass exists (§5.5).

### 5.7 The `.cfg` and island schema from the Blender addon (S8)

The addon is a **working importer**, so its schema is a real second opinion — still community code, not
an address-level proof.

**`.cfg` top-level containers** (what `MainFile` reads): `Models`, `Clothes`, `Files`,
`PropContainers`, `Particles`, `Lights`, **`Decals`**, `Sequences`.

**The `DECAL` node — the data half of §5.1:**

```xml
<Config>
  <ConfigType>DECAL</ConfigType>
  <Type>Terrain</Type>
  <DetailTemplateFileName>data/graphics/props/terrain_props/vegetation/grass/decal_grass_single_01.prp</DetailTemplateFileName>
  <OnStreets>1</OnStreets> <FadeDuration>1000</FadeDuration>
  <HasDetails>1</HasDetails> <DetailMeshEmpty>0</DetailMeshEmpty>
  <TexCoords.x>…</TexCoords.x> <TexCoords.y>…</TexCoords.y>
  <TexCoords.z>…</TexCoords.z> <TexCoords.w>…</TexCoords.w>
  <DetailAlphaRef>0.80</DetailAlphaRef> <DetailDensity>2.00</DetailDensity>
  <DetailColorKey>…</DetailColorKey> <DetailColorTolerance>…</DetailColorTolerance>
  <DetailScaleRange>…</DetailScaleRange>
</Config>
```

- **Geometry:** a plane whose **`Extents.x/y/z` is the decal's size**, placed by
  `Transformer/Config[ConfigType='ORIENTATION_TRANSFORM']` `Position`/`Rotation`.
- **`TexCoords`** is the UV rectangle the decal reads (the atlas/tint region) — this is what makes a
  decal a *projected patch* rather than a tiled material.
- **`Detail*` is a scatter specification**: a detail prop template (`.prp`), density, alpha reference,
  colour key + tolerance, scale range. That is the clearest signal yet that a **procedural detail
  scatter** exists on top of decals — it feeds §5.5.

**The `PropGrid` instance shape** (exact serialisation):

```xml
<None>
  <Index>67</Index>
  <Position>153,76723 0,1976307 31,871208</Position>
  <Rotation>0 -0,92359954 -0 0,3833587</Rotation>
  <Scale>0,6290292 0,6290292 0,6290292</Scale>
  <Color>1 1 1 1</Color>
  <AdaptTerrainHeight>True</AdaptTerrainHeight>
</None>
```

- rotation is stored **`x,z,y,w`** and converted to `w,x,y,z`;
- `AdaptTerrainHeight` can be absent — the addon then falls back to **`Flags`** (`1` = adapt);
- floats are written with **comma decimal separators** (`153,76723`), so any parser must accept both.

**`BezierCurve` knots:** `<BezierPath><Path><BezierCurve><i><p/><i/><o/></i>…` — knot attributes are
**`p` (point), `i` (in), `o` (out)**, matching the `p/i/o/w` model in
`ANNO1800-117-PORT-TRANSFORM-SPEC.md` §5. This is the **building-level** river channel (`slot_station`
+ `BezierPath`), not the island `River` spline, so it corroborates the knot naming only.

**Terrain caveat:** the addon scales `CoarseHeightMap` as `data/8192*32` and says in its own comment
"I'm not sure how to calculate it properly". That is an approximation. Our `CoarseHeightSampler`
(trunc/ceil, proven on 372,736 nodes) is authoritative — **do not copy the addon's heights**.

**Caution on the id conflict.** The addon's `1 = Decal` may refer to a **model-decal material**
(`prop_decal`), not the `DECAL` ConfigType. In fact the trace in `ANNO1800-CFG-DECALS.md` shows the drawn
`Terrain` decals carry **id 1** and only the `Terrain-Baked` ones carry id 2 — so "the decal id" is not a
single value either. These are different questions (object type vs material id).

## 6. Next actions — ordered, not started

The gate was still running when this list was written, so **none of these has begun**. They are listed
in execution order so the next session does not have to re-decide.

| # | action | why it is in this position |
|---:|---|---|
| 1 | **Fix both `WaveSize` lines** in `TerrainBuilder.Ambient.cs`: `:155` (`water.wave.patchLength`) and `:157` (`water.wave.period = sqrt(2π·WaveSize/g)`). The period is **a computed value built on an unproven field meaning** — under the no-invented-values rule it is removed or declared `NOT FOUND`, not merely renamed. | both are provenance defects; they must land before any port or wave work uses the value |
| 2 | **Read `ActiveMapRect` on all 301 islands** and log every island where it differs from the map size | **measurement done read-only (2026-11-08): 301/301 decoded, 252 differ, field order proven — `engine-a7minfo-activemaprect.tsv`.** What remains is the viewer read + a framing comparison, which is held with the rest |
| 3 | **Read pass 4 (`.cfg` decals)**: `0x141c39340` → `0x141ccdf00`, with `decal_terrain.fx` and `decal_pbr.fx` | **the read is done** — `ANNO1800-CFG-DECALS.md` traces the types, the shader inputs and the three decal passes. What remains is the port (`Terrain` decals, `ShaderID 1`), still held |
| 4 | **Build and test a `.rdp` decoder against all 307 shipped files** | the format is known, but both sources are community-made; only a full-population test turns it into evidence |
| — | **`.cfg` `ShaderID` work — done**: histogram (7,927 files) + `(ShaderID, VertexFormat)` cross-tab (27,588 blocks) in `engine-cfg-shaderid.tsv` / `engine-cfg-shaderid-vertexformat.tsv`. **Remaining (held with the source edits):** update `GameProfiles.cs` — id 1 is not Model, ids 4/5 are missing, and id 2 needs the vertex-format split | the measurements are finished; only the code change is left |

## 7. How to use this file

1. Presenting a public claim as fact: stop, find the local counterpart in §1, cite that instead.
2. A public number that disagrees with a local reading: the local reading wins; add the difference to
   §1 as a "consistent, not identical" note or to §2 as an open item.
3. Closing an O-item: record the address and the instruction in the owning `ENGINE-*.md`, then move
   the row here to §1 with the address. A public observation alone never moves.
