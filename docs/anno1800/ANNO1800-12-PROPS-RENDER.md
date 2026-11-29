# Anno 1800 — props: placement audit, pixel shading, runtime delivery

Game: 1800        Topic: props
Status: current
Last verified: 2026-11-10 (newest source: `audit/DELIVERY-PROPS-2026-11-10.md`)
Supersedes: anno1800/engine/ENGINE-PROP-SHADING.md, audit/DELIVERY-PROPS-2026-11-10.md,        Superseded by: -
anno1800/archive/testings/AUDIT-PROPS.md
Primary elsewhere: vegetation scatter / `cbPropGenerate` / grass → `ANNO1800-11-VEGETATION.md` and
`scene/GENERATED-PROP-PLACEMENT-2026-11-27.md`; `.prp`/`.cfg` reader field coverage →
`audit/READER-PRP-2026-11-10.md`, `audit/READER-RDM-2026-11-10.md`; `.rdm` format → `ANNO1800-04-RDM-MESH-SKELETON.md`;
island documents (`rd3d.data` `PropGrid`) → `ANNO1800-07-ISLAND-DOCUMENTS.md`; LSAO / lighting →
`ANNO1800-14-LIGHTING-ATMOSPHERE-POST.md`; texture levels / TMMU → `ANNO1800-05-TEXTURES-DDS-PNG.md`.
Ledger rows: none yet — proposed rows in §Z

Everything in this document is **Anno 1800**. Labels: **CONFIRMED** (address + instruction, shipped
shader `file:line`, or data counts), **INFERRED**, **OPEN**, **NOT FOUND**. Shader `file:line` cites are
paths inside the archive (`data/shaders/fx/…`, `data/shaders/include/…`); the same text is at
`reference/shaders/1800/data/shaders/**` and `%TEMP%\opencode\propre-src\data\shaders\...` after extraction.
Viewer `src/…:line` cites are the state on the source date and are leads, not current facts.

**Sample caveat (applies to every "local" `.prp` tally below, written once here).** The tallies
124 Plant / 25 Grass / 37 SimplePBR / 76 Terrain and every count derived from them are over the
**262-descriptor reference-preview extraction** (a `packages\` folder not in this repository) — 7.7 % of the
3,405 `.prp` the shipped archives hold (`docs/evidence/1800/audit/ISLAND-FILES-2026-11-07.csv`). They describe that
sample, not the shipped population. Population counts (3,405 `.prp`, 7,927 `.cfg`, 23,790 `.rdm`) are marked as such.

## 0. Section map

| old doc § | new § |
|---|---|
| ENGINE-PROP-SHADING §0 result | §1 |
| ENGINE-PROP-SHADING §1 source / reproduce, §16 reproduce | §2.1, §R |
| ENGINE-PROP-SHADING §2 effect selection | §3 |
| ENGINE-PROP-SHADING §3 vertex contract (3.1–3.4) | §4 |
| ENGINE-PROP-SHADING §4 cross-cutting (4.1–4.6), §4.5a metallic from bytecode | §5 (4.5a → §5.5a) |
| ENGINE-PROP-SHADING §5 Plant, §6 SimplePBR, §7 Terrain, §8 Grass/Pebble | §6, §7, §8, §9 |
| ENGINE-PROP-SHADING §9 wind | §10 |
| ENGINE-PROP-SHADING §10 terrain integration | §11 |
| ENGINE-PROP-SHADING §11 render states | §12 |
| ENGINE-PROP-SHADING §12 dead / live `.prp` keys | §13 |
| ENGINE-PROP-SHADING §13 viewer change (13.1–13.5), "Viewer status (2026-11-06)" | §16 |
| ENGINE-PROP-SHADING §14 UNKNOWN | §O |
| ENGINE-PROP-SHADING §15 evidence index | folded into each section's evidence lines; residue §15 |
| AUDIT-PROPS §1–§7 (PropGrid sweep) + "How the current reader treats the two classes" | §2.2 |
| AUDIT-PROPS §8 appendix (301 islands) | §A (compacted, same numbers) |
| DELIVERY-PROPS §0 scope / measurement basis | §14.0 |
| DELIVERY-PROPS §1 material keys M1–M9 | §14.1 |
| DELIVERY-PROPS §2 meshes R1–R7 | §14.2 |
| DELIVERY-PROPS §3 vegetation scatter V1–V3 | §14.3 (scatter itself → ANNO1800-11) |
| DELIVERY-PROPS §4 probes/particles P1–P3, §5 textures T1–T3 | §14.4, §14.5 |
| DELIVERY-PROPS §6 break table + W1 wind constants | §14.6 |
| DELIVERY-PROPS §7 not defects, §8 ranked fixes | §14.7, §14.8 |
| DELIVERY-PROPS §9 UNKNOWN | §O |
| DELIVERY-PROPS §10 reproduce | §R |

## 1. Result in one paragraph

The archive ships the **shader source**, not just the compiled `.fxo`: 89 `data/shaders/fx/*.fx` and
67 `data/shaders/include/*.fxh` (CONFIRMED, global `find`). The prop effects are `prop_simple_pbr.fx`,
`prop_plant.fx`, `prop_grass.fx`, `prop_pebble.fx`, `prop_decal.fx`, `prop_terrain.fx`,
`prop_decal_detail.fx`, `prop_impostor.fx`; the engine picks one **by `Prop/Type`** through a 9-entry
pointer table at `0x1451fd340` (§3). The `.prp` keys that reach a shader are a *much smaller set* than
`docs/anno1800/island/PROP-MODELS.md` §3.2 lists (half of the "Plant-only" group is dead — the shader
hardcodes those values, §13), and prop shading is **not** `ambient + N·L`: it is the same `PbrLighting`
stack the terrain and models use, with `Gloss`, `Metallic`, `Glow` and per-family albedo assembly in
front of it. The two `C4b` channels: `COLOR0` = per-vertex **foliage mask** (`.x` only), `COLOR1` = a light
probe the shipped shader declares and **never reads** (§4.2). On the placement side, all 301 shipped
islands' `PropGrid`s read completely: 15,927 prop-file entries, 2,181,668 instances, 0 out-of-range
indices (§2.2).

## 2. Data in: shader source and the placed-prop list

### 2.1 Shader source (CONFIRMED)

```
RdaConsole find  "<game>" "data/shaders/*" --all     # 89 .fx + 67 .fxh + 12 .fxb + 56,832 .fxo
RdaConsole extract "<game>" "data/shaders/fx"      <out>
RdaConsole extract "<game>" "data/shaders/include" <out>
```

`data/shaders/fx` and `data/shaders/include` are the **only** two directories in the whole archive
containing `.fx` / `.fxh` (global `find "*.fx"` / `"*.fxh"` — every hit is under those two prefixes), so
every "the shader does not read key X" claim below is exhaustive over the shipped shader source. The
compiled side confirms render states and define sets:
`tools\ShaderAudit "<game>" --dump "data/shaders/cache/<hash>.fxo" <dir>` → `effect.txt`
(`GlobalDefines`/`LocalDefines`/`Techniques`) + `fxc` `.asm`. Do **not** extract `data/shaders/cache` (9 GB of `.fxo`).

### 2.2 Placed props — the `PropGrid` of every island (CONFIRMED, data counts)

Measured with the game not running, no source edited, using two existing debug builds
(`C:\Users\vadim\AppData\Local\Temp\opencode\build-seqcore\x64\Debug\net10.0\SequenceCore.exe`,
`C:\Users\vadim\AppData\Local\Temp\opencode\build-tool-RdaConsole\x64\Debug\net10.0\RdaConsole.exe`, game
`C:\Program Files (x86)\Steam\steamapps\common\Anno 1800`). Undated archive doc, pre-2026-11-10.

**What the grid holds.** `<island>.a7m|rd3d.data` carries two attribute arrays, read by
`src/IslandEditor.Sequence/IslandSceneLoader.cs` (`ReadPropGrid`):

| attribute | read as | used for |
|---|---|---|
| `PropGrid/FileNames/None` | UTF-16 path strings, `\` → `/` | the prop file list |
| `PropGrid/Instances/None/Index` | int32 LE | instance → prop-file index |

Check: list non-empty, every name resolves in `file.db`, every index `0 <= index < count` (an index past
the end would mean the reader lost part of the file list).

**Inventory.** `RdaConsole find "<game>" "*.a7m"` → 301 lines, 301 distinct stems, 301 distinct paths.

| region | folder | islands | prop files | instances | missing | out of range | empty grid |
|---|---|---:|---:|---:|---:|---:|---:|
| Old World | `data/sessions/islands/pool/moderate/` + `data/dlc01/.../pool/moderate_*` | 95 | 5,690 | 841,425 | 0 | 0 | 0 |
| New World | `data/sessions/islands/pool/colony01/` + `data/dlc12/.../colony01_*` + `data/eoy21/.../colony01_dggj_*` | 77 | 4,936 | 976,842 | **2** | 0 | 3 |
| Enbesa | `data/dlc06/sessions/islands/pool/colony02_*` | 27 | 1,112 | 26,777 | 0 | 0 | 0 |
| Arctic | `data/dlc03/sessions/islands/pool/colony03_*` | 33 | 628 | 17,725 | 0 | 0 | 10 |
| scenario02 | `data/dlc11/scenario02/sessions/islands/pool/` | 14 | 407 | 15,455 | 0 | 0 | 1 |
| scenario03 | `data/dlc11/scenario03/sessions/islands/pool/` | 37 | 1,583 | 106,450 | 0 | 0 | 0 |
| campaign | `data/sessions/islands/campaign/` | 9 | 715 | 113,917 | 0 | 0 | 0 |
| hub / trader / community / benchmark / eoy21 (`ggj_l_01`) | misc pools | 3 / 2 / 2 / 1 / 1 | 215 / 163 / 173 / 79 / 226 | 3,141 / 1,616 / 38,751 / 13,547 / 26,022 | 0 | 0 | 0 |
| **total** | | **301** | **15,927** | **2,181,668** | **2** | **0** | **14** |

Range 0–226 prop files per island (median 55), 0–161,484 instances (`colony01_c_01`, 119 files). There is
no `south_america*` island stem: `south_america` is the New World *region name* (`colony01_m_05` reports
ambient `south_america_caribic_01`; B6 lists `south_america_01.xml` among material-set candidates).

**Empty grids — 14 islands, not read failures.** `--doc-tree` shows `PropGrid`, `PropGrid/FileNames`,
`PropGrid/Instances` present with no attributes; `colony03_d_02` and `colony01_dggj_03` answer
`0 attribute(s)` at both paths while neighbour `colony03_d_05` answers `1 attribute(s)`. The 14:
`colony03_d_02`, `colony03_d_04`, `colony03_d_06`, `colony03_d_07`, `colony03_d_09`, `colony03_d_10`,
`colony03_d_11`, `colony03_d_12`, `colony03_d_14`, `colony03_d_15`, `colony01_dggj_03`, `colony01_dggj_05`,
`colony01_dggj_07`, `scenario02_blocker_01` (each `prop files 0, missing [], instances 0, out of range 0`).
Counted as resolved the result is **299 clean / 2 failing**; the original 285 / 16 split only came from
requiring `count > 0` (§C).

**Three tombstoned `.prp` — 2 islands.** `colony01_m_06` (87 files, 17,767 instances) and
`colony01_m_06_river_01` (90 files, 17,915 instances) reference
`data/graphics/props/terrain_props/rocks/rocks_coast/rock_coast_01.prp`, `…_02.prp`, `…_03.prp`;
`RdaConsole gameindex` → `NOT FOUND` for all three. The folder still ships the `.brp` twins
(`rock_coast_01.brp` 1,372 B, `rock_coast_02.brp` 1,165 B, `rock_coast_03.brp` 3,994 B) and 30 `.dds` in
`rocks_coast/maps/` (5 mips × diff/norm × `_01`/`_02`/`_03`; e.g. `rock_coast_01_lg_diff_0.dds` 5,592,580 B);
`find "*rock_coast*"` returns no `.prp`. Dead indices 1, 2, 3 on both islands, 20 instances each → 40 of
2,181,668 instances (0.002 %). **Current reader (later rule):** the grid names the authoring `.prp`, the
shipped runtime file is `.brp` (FileDBReader ships `brp.xml`); the reader falls back to the same stem with
`.brp` and reports the count (`src/IslandEditor.Sequence/IslandSceneLoader.cs`,
`src/IslandEditor.Sequence/LinkageAudit.cs:120`), so the trio now resolves (§C).

**Deep check — three regions** (`RdaConsole gameindex "<game>" "<a7m>|rd3d.data" --out=<island>.rd3d`,
then `SequenceCore --doc-attrs <island>.rd3d "PropGrid/FileNames/None"` / `…/Instances/None/Index`):

| island | a7m | FileNames | instances | index range | distinct | `.prp` | `.brp` | resolve |
|---|---|---:|---:|---|---:|---:|---:|---:|
| `moderate_3rdparty06_01` | `data/dlc01/sessions/islands/pool/moderate_3rdparty06_01/moderate_3rdparty06_01.a7m` | 99 | 1,848 | 0…98 | 99 | 98 | 1 | 99/99 |
| `colony01_m_05` | `data/sessions/islands/pool/colony01/colony01_m_05/colony01_m_05.a7m` | 87 | 15,866 | 0…86 | 87 | 87 | 0 | 87/87 |
| `colony03_a01_01` | `data/dlc03/sessions/islands/pool/colony03_a01_01/colony03_a01_01.a7m` | 42 | 1,975 | 0…41 | 42 | 42 | 0 | 42/42 |

`distinct == count` and max index = `count − 1`: the reader sees the whole array. `--doc-attrs` truncates
text at 48 chars, so names were dumped whole with `--doc-save <rd3d> "PropGrid/FileNames/None" <out> <i>`
and decoded as UTF-16: totals 227 `.prp` + 1 `.brp` = 228; **no `.cfg`, `.ifo` or `.bfg` in any prop grid.**
Sample resolved entries: `data/graphics/props/vehicles/high_wheeler.prp` (archive=8 offset=11,592,468,498
stored=865 size=865 sha256=03818c65f93b3d89, head `<Prop><Type>SimplePBR</>..<VertexFormat>P4h_N4b_`);
`data/graphics/props/terrain_props/vegetation/trees/moderate/tree_moderate_06_var1.brp` (archive=22
offset=592,496,752 stored=3,680 sha256=cc0dcc9e5e3f1b47, binary head). `.prp` opens with a `<Prop>` text
header, `.brp` with binary. The `.cfg` object model (`<part>.prp` / `.rdm` / `.bfg` / `.ifo`,
`docs/anno1800/engine/ENGINE-FILE-RULES.md`) is a separate path, not exercised by `PropGrid`.

**Whole-game cross-check.** All 301 `rd3d.data` extracted, `FileNames` read at byte level (UTF-16LE `data/…`
strings ended at a known prop extension); validated against `--doc-save` on the deep-check islands
(228 / 228, 0 differences) and reproducing the recorded counts on 301 / 301 islands. 653 distinct paths:
`.prp` 652 (15,849 entries), `.brp` 1 (78 entries), `.cfg`/`.ifo`/`.bfg` 0. Four `gameindex` batches
(0 / 200 / 400 / 600) → 0 / 0 / 3 / 0 NOT FOUND: **650 of 653 distinct files exist, 15,924 of 15,927
entries resolve** (before the `.brp` fallback).

Proven: every island has readable matching `FileNames` / `Instances` arrays; 0 out-of-range indices; grids
name only `.prp` (and one `.brp`). Not covered: the `.cfg` object-model path; objects placed by the
asset/session layer (`gamedata.data`) are outside `PropGrid` (the terrain prop layer). Current
whole-population gate: `IslandViewer --dump-props` over the full island list, 0 unresolved reference(s) or
a classified `RenderOmission` (`docs/anno1800/audit/ALL-ISLAND-TESTS.md`). Per-island numbers: §A.

## 3. Which effect draws which prop (CONFIRMED)

`FUN_141f06ef0` @ `0x141f06ef0` (corpus `renderer.c:503892`) creates one runtime material object per
`Materials/Material` entry and selects the effect:

```c
// renderer.c:503940-503943
FUN_140051850(auStack_58,
              (&PTR_u_data_shaders_fx_prop_simple_pbr__1451fd340)[*(int *)(param_1 + 0x18)]);
FUN_141e7ba20();                       // compile/load the effect variant
```

`param_1 + 0x18` is the `Prop/Type` enum (`docs/anno1800/island/PROP-MODELS.md` §3.3). `0x1451fd340` is a
9-entry `char*` table (`ptrstr 0x1451fd340 9`); `0x1451f17f0` is the matching 9-entry type-**name** table
(`ptrstr 0x1451f17f0 9`, also cited as `PTR_DAT_1451f17f0`).

| idx | `Prop/Type` | effect source |
|---:|---|---|
| 0 | `SimplePBR` | `data/shaders/fx/prop_simple_pbr.fx` |
| 1 | `Plant` | `data/shaders/fx/prop_plant.fx` |
| 2 | `Grass` | `data/shaders/fx/prop_grass.fx` |
| 3 | `Pebble` | `data/shaders/fx/prop_pebble.fx` |
| 4 | `Arctic` | `data/shaders/fx/prop_simple_pbr.fx` |
| 5 | `Decal` | `data/shaders/fx/prop_decal.fx` |
| 6 | `Terrain` | `data/shaders/fx/prop_terrain.fx` |
| 7 | `Decal Detail` | `data/shaders/fx/prop_decal_detail.fx` |
| 8 | `Impostor` | `data/shaders/fx/prop_impostor.fx` |

`prop_culler.fx` is a **compute** shader (GPU instance culling), no shading. Scope here: `Plant`,
`SimplePBR`, `Terrain` (what shipped islands use) plus `Grass`/`Pebble`.

## 4. The vertex contract

### 4.1 VS inputs per family (CONFIRMED, shader source)

| family | VS input struct | fields |
|---|---|---|
| Plant | `VSInputPlant` — `prop_plant.fx:344-353` | `PositionOS:SV_Position`, `NormalOS:NORMAL(0)`, `TangentOS:TANGENT(0)`, `BitangentOS:BINORMAL(0)`, `TexCoord:TEXCOORD(0)`, **`Attributes:COLOR(0)`**, **`LightProbe:COLOR(1)`** |
| SimplePBR | `VSInputProp` — `prop_simple_pbr.fx:67-74` | Position, Normal, Tangent, Bitangent, TexCoord — **no COLOR** |
| Terrain | `VSInputProp` — `prop_terrain.fx:241-248` | identical to SimplePBR |
| Grass/Pebble | `VSInputGrass` — `prop_terrain_object.fxh:238-245` | identical to SimplePBR |

### 4.2 The two `C4b` channels — SOLVED (CONFIRMED: descriptors + shader lines)

From the `.rdm` descriptor block (`docs/anno1800/island/PROP-MODELS.md` §4.4) of every 32-byte plant mesh:

```
bush_jungle_high_01_lod0.rdm  1350 verts, stride 32
  (0, 6, 0, 4)  sem 0 P  f16x4   offset  0
  (1, 5, 6, 1)  sem 1 N  u32x1   offset  8
  (2, 5, 6, 1)  sem 2 G  u32x1   offset 12
  (3, 5, 6, 1)  sem 3 B  u32x1   offset 16
  (4, 6, 0, 2)  sem 4 T  f16x2   offset 20
  (5, 5, 2, 1)  sem 5 C  u32x1   offset 24     <- COLOR(0)
  (5, 5, 6, 1)  sem 5 C  u32x1   offset 28     <- COLOR(1)
```

Both carry semantic 5 (`C`) → `COLOR0`/`COLOR1` in declaration order (D3D semantic name+index matching).
`interpretation` 2 vs 6 does not change the shader decode: the only `*2-1` un-bias in the plant VS is on
Normal/Tangent/Bitangent (`prop_plant.fx:418-420`); `Attributes` and `LightProbe` are consumed raw.
`bush_jungle_high_01_lod0.rdm`: `COLOR0` constant `(255,255,255,0)` on all 1350 vertices (100 % foliage);
`jungle_tree_medium_01_lod0.rdm`: split below. All 91 seven-descriptor `.rdm` in `packages\` share this list;
the other 96 have five descriptors and no `C4b` (census of 187 extracted meshes: 91 × 7, 96 × 5).

| channel | statistics | meaning |
|---|---|---|
| `C4b` interp=2 → `COLOR0` | `r == g == b`, `a == 0`; 22 distinct values; `frac(0)=0.095`, `frac(255)=0.604` | **per-vertex foliage mask**: 1.0 leaves, 0.0 trunk, fractional at the transition. `prop_plant.fx:422` `float foliageMask = input.Attributes.x;` — `.y/.z/.w` never read |
| `C4b` interp=6 → `COLOR1` | 30/71/70/81 distinct values per channel | **light probe**: declared `prop_plant.fx:352`, referenced only in a commented-out line (`prop_plant.fx:471`); its consumer `ComputeAmbientOcclusion` (`prop_plant.fx:262`) has no call site. **Dead data** |

Only plant-family meshes carry them (sample): all 124 `Plant` and all 25 `Grass` `.prp` are
`P4h_N4b_G4b_B4b_T2h_C4b_C4b` (154 of the 262 local `.prp` carry the 32-byte format); all 76 `Terrain` are
`P4h_N4b_G4b_B4b_T2h`; 5 of 37 `SimplePBR` use the 32-byte format but `prop_simple_pbr.fx` has no COLOR input.
Evidence also: `prop_plant.fx:351-352,422,567,578`.

### 4.3 Packed vector decode

`N4b`/`G4b`/`B4b` → `2.0 * byte / 255.0 - 1.0`, fourth byte padding (PROP-MODELS §4.4, shader `* 2.0 - 1.0`).
Viewer note: the prop normal divisor 255 vs 127 is printed as `RO-PROP`; both candidates differ by
≤0.008/component (`READER-RDM §5`) and the data rejects `2b/127-1` (mean `|v|` 2.63).

### 4.4 Per-instance colour and packed flags (CONFIRMED unpack; packer INFERRED)

All four families read the instance colour from packed `data3.x` through `UnpackPropColor`
(`include/functions_prop.fxh:101-110`):

```hlsl
r = ((packed >> 16) & 0xff) / 127.5;    // 127.5: RGB authored in 0..2
g = ((packed >>  8) & 0xff) / 127.5;
b = ((packed >>  0) & 0xff) / 127.5;
a = ((packed >> 24) & 0xff) / 255.0;
return GammaToLinear(color);            // pow(rgb, 2.2)
```

`ObjectColor` is **linear** and can exceed 1.0. The island document stores it as
`PropGrid/Instances/None/Color` = four floats (PROP-MODELS §7), all `1 1 1 1` in the example island; the
packer being the exact inverse (`round(r*127.5)`, `round(a*255)`) is INFERRED. Other helpers
(`include/functions_prop.fxh:77-117`): `UnpackAdaptTerrainHeight` (`& 0x01`), `UnpackTestPropVisibility`
(`& 0x08`, inverted), `UnpackUseAlphaDithering` (`& 0x20`), `UnpackIsTree` (`& 0x40`). `data3.y` =
`positionY_OS`, `data3.z` = `shadowFadeState` (`prop_plant.fx:407,743`).

## 5. Cross-cutting rules (CONFIRMED, shader source)

### 5.1 Alpha cutout

`AlphaTest(a, r)` is `clip(a - r)` — `include/functions.fxh:146-149`.

| family | cutout |
|---|---|
| Plant | `alphaRef = AirQualityAlphaRefModify(isTree, foliageMask, cAlphaRef)`; early out `AlphaTest(a * cameraAlpha, alphaRef * 0.25)` (`prop_plant.fx:573`); final `AlphaTest(a, alphaRef)` without `MSAA_ENABLED`, else software A2C on `saturate(lerp(alphaRef, a, 2))` (`prop_plant.fx:631-640`) |
| SimplePBR | `AlphaTest(Diffuse.a, ALPHA_REF)`, `#define ALPHA_REF 0.3` **hardcoded** (`include/model_materials.fxh:39`, used `include/model_common.fxh:373-375`) |
| Terrain | none |
| Grass | `AlphaTest(a, min(cAlphaRef * NO_AA_ALPHA_REF_MULTIPLIER, 0.9))`, multiplier `18.0` (`include/prop_terrain_object.fxh:37,420`) |

`cameraAlpha` (`prop_plant.fx:325-339`):

```
faceNormal   = normalize(cross(ddx(positionWS), ddy(positionWS)))
camToVertex  = normalize(cCamPosition - positionWS)
fadeOutAlpha = abs(dot(faceNormal, camToVertex))            // 1 facing, 0 edge-on
cameraAlpha  = pow(fadeOutAlpha, 1.0 * foliageMask)          // exponent = edgeAlphaIntensity * mask
```

`edgeAlphaIntensity` is a local constant `1.0` (`prop_plant.fx:334`), not the `.prp` key
`cEdgeAlphaIntensity` (no shipped shader contains it, §13). `AirQualityAlphaRefModify`
(`include/functions_environment.fxh:100-111`) returns `lerp(1.1, alphaRef, smoothstep(0.1,0.15,|cAirQuality|))`
for `isTree && foliageMask > 0.1` — plain `cAlphaRef` at high air quality. `isTree` is `PRPF_...0x40`
(`include/functions_prop.fxh:114-117`), an engine per-prop flag the viewer has no equivalent for.
Plant alpha evidence: `prop_plant.fx:325-339,569-573,631-640`.

**`Type SimplePBR` ignores `cAlphaRef`.** 24 of 37 local SimplePBR props carry it (13 × `0.5`, ten `0.3`,
one `0.03`); the shipped effect cuts at `0.3` regardless. Grep: `cAlphaRef` occurs in `cloth.fx`,
`decal_generate_detail.fx`, `model_frame_cycle.fx`, `prop_terrain_object.fxh`, `prop_decal_detail.fx`,
`prop_plant.fx` — not in `prop_simple_pbr.fx`, `model_common.fxh`, `model_materials.fxh` (all 156 source files).

### 5.2 Double-sided

`DOUBLE_SIDED` is a compile-time define (`material { define DOUBLE_SIDED }`), one variant per value.

| family | declares? | effect |
|---|---|---|
| Plant | yes — `prop_plant.fx:115-121` | `CullMode = NONE` in `sbPlant`, `sbPlantWithoutZPrePass`, `sbPlantAlpha`, `sbPlantShadow`, `sbPlantNormalsDepth` (`prop_plant.fx:1050-1098`) |
| Grass/Pebble | yes — `include/prop_terrain_object.fxh:81-87` | same (`…:401,782,861,873,884,895,910`) |
| SimplePBR, Terrain | no | engine default cull |

**No back-face normal flip:** `psPlant` takes `in bool isFrontFace : SV_IsFrontFace` under `DOUBLE_SIDED`
(`prop_plant.fx:548-550`) and never reads it; `input.NormalWS` is only normalised (`prop_plant.fx:558`)
(evidence set `prop_plant.fx:115-121,548-550,558,1050-1098`). This is why `cFlipBackfaceNormal` exists but is
unread (§13). Engine default cull: `CullMode = CCW` → `D3D12_CULL_MODE_BACK`, `FrontCounterClockwise = 0`
(`docs/anno1800/reference/testings/RD3D-PASSBIND.md` §6.2/§6.3, defaults table `DAT_145f248a0`;
`RD3D-PSO-CACHE.md` §"`+0x1cc` `.FrontCounterClockwise` (0)"). `sbPropReflection { CullMode = CW; }`
(`prop_simple_pbr.fx:439-442`) is the mirrored-view counterpart.

### 5.3 Glow / emissive

Only `SimplePBR` glows: `prop_plant.fx:607` and `prop_terrain.fx:592` set `brdfInput.Glow = float4(0,0,0,0)`
and neither declares `GLOW_ENABLED`. SimplePBR (`include/model_common.fxh:424-528`):

```
glowMask   = FixBC7GlowArtifacts(normalTex.Sample(...).b)     // B channel of the NORMAL map
Glow.rgb   = diffuseSample.rgb * cEmissiveColor.rgb
Glow.a     = glowMask * effectsEnabled                        // effectsEnabled = input.TexCoord.z
if (!GLOW_ENABLED) Glow = 0
```

then `PbrLighting` (`include/functions_lighting_base.fxh:178,283`): `baseColor *= 1.0 - saturate(Glow.a)`,
`litResult += Glow.rgb * Glow.a * cGlowBrightness`. `FixBC7GlowArtifacts` (`include/functions.fxh:613-626`):
`threshold = 0.35; if (glow < threshold) glow = pow(glow/threshold, 2) * threshold;`. A naive
`emissive = cEmissiveColor` is wrong twice: it is multiplied by albedo *and* the normal map's blue, and it
*replaces* part of the lit colour.

### 5.4 Normal-map decode — three conventions, do not unify

**Plant** (`prop_plant.fx:583-595`, `NORMAL_MAP_ENABLED`, blue ignored):

```hlsl
float4 n = cPropNormalTex.Sample(s, uv);            // RG = normal XY, A = gloss, B unused
matWS   = MatrixFromRowVectors(TangentWS, BitangentWS, NormalWS);   // rows = T, B, N
normalTS.xy = 2.0 * n.xy - 1.0;
normalTS.z  = sqrt(1.0 - saturate(dot(normalTS.xy, normalTS.xy)));
normalWS    = normalize(MUL(normalTS, matWS));      // = ts.x*T + ts.y*B + ts.z*N
gloss       = n.a;
```

Tangents not negated (`prop_plant.fx:453-454`). `MUL(a,b) = mul(a,b)` (`include/defines.fxh:321`);
`MatrixFromRowVectors` sets `m[i] = row i` (`include/intrinsics_dx.fxh:69-78`), so `mul(v, m)` = Σ vᵢ·rowᵢ.

**SimplePBR** (`include/model_common.fxh:392-460`, `NORMAL_ENABLED`; B = glow, A = gloss, sampled
`SHADER_AA_SAMPLES` times with a Toksvig-style clamp):

```hlsl
mtxTangent = MatrixFromRowVectors(input.Tangent, input.BiTangent, input.Normal);
glowSample = FixBC7GlowArtifacts(n.b);
normalTS.xy = 2.0*n.xy - 1.0;  normalTS.z = sqrt(1 - saturate(dot(xy,xy)));
Gloss      += n.a;   Glow.a = mean(glowSample);
Gloss       = min(Gloss, GetMaxGeometryGloss(input.Normal));   // curvature clamp
normalWS    = normalize(MUL(normalTS, mtxTangent));
```

The VS negates tangent and bitangent (`prop_simple_pbr.fx:165-166`: `-input.Tangent.xyz`,
`-input.Bitangent.xyz`) — opposite of the plant VS.

**Terrain** (`prop_terrain.fx:388,405-414`, always on, swizzled, different row order):

```hlsl
normalSample = cPropNormalTex.Sample(s, uv);            // xy = normal, z,a unused
normalSample.xy = normalSample.xy * 2.0 - 1.0;
normalSample.z  = sqrt(1.0 - saturate(dot(normalSample.xy, normalSample.xy)));
tangentMtx      = MatrixFromRowVectors(TangentWS, NormalWS, BitangentWS);  // T, N, B !
normalWS        = normalize(MUL(normalSample.rbg, tangentMtx));            // swizzle .rbg !
```

Tangents negated (`prop_terrain.fx:372-373`); not equivalent to the plant form — reproduce verbatim. Under
`ENABLE_TERRAIN_MATERIAL` the terrain normal map **replaces** the prop normal (`SampleTerrainTextures`
tri-planar `cPropTerrainNormalTex`, `TransformTriPlanarNormalMapsToWS`, `include/functions_terrain.fxh:56-91`,
used at `prop_terrain.fx:296-331`).

### 5.5 Gloss, metallic, AO

| family | gloss | metallic | AO |
|---|---|---|---|
| Plant | `0.0` unless `NORMAL_MAP_ENABLED`, then `normal.a`; `DISABLE_PLANT_GLOSSINESS` → `BRDF_DISABLE_SPEC_LIGHTING` + `BRDF_ENABLE_PER_VERTEX_LIGHTING` (`prop_plant.fx:26-29`); `BRDF_DISABLE_METALLIC`, `BRDF_DISABLE_ENVMAP_REFLECTION`, `DISABLE_SSAO_SAMPLING` unconditional (`prop_plant.fx:20-24`) | forced 0 | disabled |
| SimplePBR | `normal.a` — `DISABLE_GLOSS_FACTOR` is defined by both model effects (`prop_simple_pbr.fx:23`, `model_pbr.fx:8`), so `model_common.fxh:530-533` is compiled out and `cGlossinessFactor` is dead; then `min(.., GetMaxGeometryGloss(N))`; ×0.6 in the reflection pass | `cModelMetallicTex.r` (compiled variant only, §5.5a) | `cModelMetallicTex.a` |
| Terrain | `0.0` (`GetArcticTerrainGloss` under `ENABLE_ARCTIC_SHADING`) | forced 0 | default |

`DISABLE_PLANT_GLOSSINESS` is `1` on 51 of the 124 local `Plant` props — a common case.

### 5.5a `METALLIC_TEX_ENABLED`, from bytecode (2026-11-07, CONFIRMED on one variant)

No shipped `.fx`/`.fxh` source contains this branch: `model_common.fxh:618` sets `Metallic = 0`. The
compiled variant `cache/1322b0ad…_0c20b164…_018b50ca2b739bc4a48267fe41bb70f6.fxo` (defines
`METALLIC_TEX_ENABLED DIFFUSE_ENABLED NORMAL_ENABLED GLOW_ENABLED`, `tools\ShaderAudit --file … --dump`,
`03_psProp.asm`) has it:

| line | instruction | meaning |
|---|---|---|
| 361 | `sample_d r0.zw, v2.xy, T7.yzxw` | `cModelMetallicTex`: r0.z = R (metallic), r0.w = A (AO) |
| 362-366 | `r2 = albedo * (1 - min(glow,1)) * (1 - metallic)` | diffuse colour |
| 367-368 | `r4 = lerp(0.04, albedo*(1-glow), metallic)` | specular F0 |
| 374-379 | min/mad/0.5 pairs | identity on [0,1] (clamp of ao > 1) |
| 380-382 | `aoAmbient = 1 + cAOIntensity*(ao-1)`, `sunAO = 1 + cSunAO*cAOIntensity*(ao-1)` | CB2[0][14].y / .x |
| 486-491 | `SO = 1 + cSOIntensity*((aoAmbient*0.5+0.5)-1)` | CB2[0][14].z |
| 495-498 | ambient diffuse * aoAmbient; env specular F0 * cLgtAmbient * SO | |
| 542-545 | sun diffuse * sunAO * PI | sun specular not occluded |

`cOverrideMetallicEnabled` / `cOverrideMetallicValue` are compiled `[unused]` in this variant. The viewer ports
this table, gated per draw on a bound `cModelMetallicTex` (cited by delivery T1 as `03_psProp.asm:361-386`).

### 5.6 Colour space and output

* Textures sRGB → linear by `pow(x, 2.2)` (`GammaToLinear`, `include/functions.fxh:107-109`).
* `CompressLDR` divides RGB by 4 only when `HDR_ENABLED` is not defined (`include/functions.fxh:85-101`).
  `HDR_ENABLED` is not `#define`d in the shipped source; it comes from the engine's global define table and
  one decoded effect carries it (`docs/anno1800/tools/SHADER-DECODE.md` §"Proven output"). Not verified per
  prop effect — "CompressLDR is a no-op" is INFERRED.
* Every family pre-multiplies alpha: `Color.rgb *= Color.a` (`prop_plant.fx:645`,
  `include/model_common.fxh:645`, `prop_terrain.fx:621`, `include/prop_terrain_object.fxh:499`), matching
  `PREMULT_ALPHA_BLEND_STATES` (`SrcBlend = ONE, DstBlend = INV_SRC_ALPHA`, `include/defines.fxh:266-271`).

## 6. `Plant` — `prop_plant.fx` → `psPlant` (`prop_plant.fx:547-648`) (CONFIRMED, source)

Effect-wide defines (`prop_plant.fx:17-29`): `DISABLE_GLOBAL_ILLUMINATION`, `BRDF_DISABLE_METALLIC`,
`BRDF_DISABLE_ENVMAP_REFLECTION`, `BRDF_DISABLE_SPEC_ON_ZERO_GLOSS`, `BRDF_SHADOW`, `DISABLE_SSAO_SAMPLING`.

```
N          = normalize(NormalWS)                                  :558
diffuse    = DIFFUSE_ENABLED ? GammaToLinear(tex(cPropDiffuseTex, uv)) : (0.3,0.3,0.3,1)   :560-564
foliageMask= Attributes.x                                         :567
cameraAlpha= pow(|dot(normalize(cross(ddx(ws),ddy(ws))), normalize(camPos-ws))|, 1.0*foliageMask)  :569,325-339
alphaRef   = AirQualityAlphaRefModify(isTree, foliageMask, cAlphaRef)                              :570
clip(diffuse.a * cameraAlpha - alphaRef * 0.25)                   :573   // early out
albedo     = diffuse.rgb                                          :575
albedo    *= (foliageMask > 0.0) ? ObjectColor.rgb * cDiffuseColor : 1.0   :578
albedo    *= ColorBoost                                           :581   // farm-field wind only
gloss      = NORMAL_MAP_ENABLED ? normalTex.a : 0.0                :576,595
sunLitSpot = saturate(dot(originalNormalOS, lightDirOS))^8.0 * 0.4  :512-519, 40-41
albedo     = saturate(albedo * (1 + sunLitSpot))                    :611
brdf.Albedo = AirQualityAlbedoModify(isTree, foliageMask, albedo)   :606
brdf.Glow   = 0                                                     :607
pbr.Gloss   = gloss ;  pbr.Metallic = 0                             :623-624
lit         = PbrLighting(brdf, pbr)                                :626
Color.a = ObjectColor.a                                             :627
Color.a = AirQualityAlphaModify(isTree, foliageMask, Color.a)       :629
clip(diffuse.a - alphaRef)                                          :639   // non-MSAA path
ApplyScattering(Color.rgb, Extinction, Inscattering, ws)            :642
Color.rgb *= Color.a                                                :645
Color      = CompressLDR(Color)                                     :647
```

* The tint `ObjectColor.rgb * cDiffuseColor` applies **only where `foliageMask > 0`** (`:578`): the trunk is untinted.
* `Color.a` is the **instance** colour alpha; after the alpha test plants are **alpha-tested opaque**, not blended, on the normal path.
* `cShadowAlphaRef` (`prop_plant.fx:134,861`) is used only by `psPlantShadow`.
* `isTree` gates `AirQualityAlphaRefModify`, `AirQualityAlbedoModify`, `AirQualityAlphaModify`; all identities at `|cAirQuality| ≥ 0.15`.
* `psPlantNormalsDepth` (`prop_plant.fx:975-1022`) applies `AirQualityAlphaModify` to its alpha-tested value (`:997`), `psPlant` does not — a shipped inconsistency flagged in the file's own comment.

## 7. `SimplePBR` — `prop_simple_pbr.fx` → `psProp` → `psPbrDefault` (CONFIRMED, source)

`psProp` (`prop_simple_pbr.fx:180-239`) re-packs the VS output and calls `psPbrDefault`
(`include/functions_pbr.fxh:144-237`), which runs `psBaseDiffuse` (`include/model_common.fxh:316-563`).
Defines (`prop_simple_pbr.fx:1-30`): `ENABLE_SHADER_AA`, `USE_ALPHA_REF` unless `FORCE_ALPHA_BLEND`,
`BRDF_AO`, `BRDF_SHADOW`, `ENABLE_MODEL_WIND_RIPPLES`, `DISABLE_TERRAIN_ADAPTION`, `DISABLE_SSAO_SAMPLING`,
`DISABLE_SEPARATE_AO_TEXTURE`, `DISABLE_GLOSS_FACTOR`, `DISABLE_MODEL_OPACITY`, `DISABLE_TEXTURE_SCROLL_SPEED`,
`DISABLE_DYE_MASK`, `DISABLE_LOCAL_ENVIRONMENT_BBOX`, `DISABLE_NIGHT_GLOW`.

```
DitheredClip(pixel.xy, FadeState, cPropFadeType > 0)                        :183
Diffuse  = DIFFUSE_ENABLED ? GammaToLinear(tex(cModelDiffTex, uv)) : (0.5,0.5,0.5,1)   :325,361
clip(Diffuse.a - ALPHA_REF)                    // ALPHA_REF = 0.3           :374
Albedo   = Diffuse.rgb * cDiffuseColor                                      :385
Glow.rgb = Diffuse.rgb ; Glow.a = mean(FixBC7GlowArtifacts(normalTex.b)) * effectsEnabled
Glow.rgb *= cEmissiveColor.rgb ; if (!GLOW_ENABLED) Glow = 0
Gloss    = saturate(mean(normalTex.a) * cGlossinessFactor)                  :532   // compiled out (DISABLE_GLOSS_FACTOR)
Gloss    = min(Gloss, GetMaxGeometryGloss(vertexNormal))                    :538
Albedo  *= ObjectColor.rgb                                                  :562
InitPbr(uv, uv2, ddx, ddy, metallic, aoFactor)                              :186
   metallic = METALLIC_TEX_ENABLED ? cModelMetallicTex.r : 0
   aoFactor = METALLIC_TEX_ENABLED ? cModelMetallicTex.a : 1
pbr.Gloss = Gloss ; pbr.Metallic = metallic ; brdf.AmbientOcclusion = aoFactor
lit = PbrLighting(brdf, pbr)                                                :221
Color0.rgb = lit ; Color0.a = cOpacity * ObjectColor.a   // USE_ALPHA_REF   :633-638
ApplyScattering(...) ; Color0.rgb *= Color0.a ; Color0 = CompressLDR(...)   :642-647
```

Under `FORCE_ALPHA_BLEND` (`include/model_common.fxh:571-581,636-638`): `Alpha = cOpacity * Diffuse.a *
ObjectColor.a`, and the technique becomes `PropForceAlpha` (`prop_simple_pbr.fx:493-512`): pass 0 depth-only
with `clip(alpha - 0.95)` (`psPropDepth`, `:347-352`), pass 1 `STANDARD_ALPHA_BLEND_STATES`.

## 8. `Terrain` — `prop_terrain.fx` → `psProp` (`prop_terrain.fx:383-624`) (CONFIRMED, source)

Defines (`prop_terrain.fx:9-24`): `TRI_PLANAR_TERRAIN_GRIT`, `DISABLE_GLOBAL_ILLUMINATION`,
`BRDF_DISABLE_SPEC_ON_ZERO_GLOSS`, `BRDF_SHADOW`, `WATER_EXCLUDE_PBR`.

```
N          = normalize(NormalWS)                                             :385
diffuse    = GammaToLinear(tex(cPropDiffuseTex, uv))                          :387
nrm        = tex(cPropNormalTex, uv)                                          :388
albedo     = diffuse.rgb ; gloss = 0.0                                        :400-402
normalWS   = <§5.4 Terrain decode>                                            :405-414
#ifdef ENABLE_TERRAIN_MATERIAL                                                 :416-436
    texCoord = PositionWS / cTerrainTexRepetition ; texCoord.y = -texCoord.y
    samples  = SampleTerrainTextures(texCoord, normalWS, input.NormalWS)       // 3x tri-planar
    albedo   = samples.Diffuse.rgb ; normalWS = samples.Normal.rgb             // REPLACE prop albedo/normal
#ifdef cUseTerrainGrit                                                         :438-451
    gritCoverage = BlendTerrainGrit(albedo.rgb, gloss, PositionWS, normalWS, float2(0,0),
                                    input.NormalWS, cNormalSkirtHeight, false, false, false)
#ifdef cAdaptToTerrainNormal                                                    :457-466
    SampleTerrainHeightNormal(h, nTerrain, PositionWS)
    d = LinearStep(h + cNormalSkirtHeight, h, PositionWS.y) ; terrainBlendFactor = pow(d, 4)
#ifdef ENABLE_TERRAIN_MATERIAL                                                 :468-491
    diffuseLOD     = GammaToLinear(texLod(cPropDiffuseTex, uv, 7).g)
    diffuseHighPass= (diffuse.g - diffuseLOD) * 0.5 + 0.5
    diffuseHighPass= lerp(0.5, diffuseHighPass, 8.0)          // contrast
    diffuseHighPass= lerp(diffuseHighPass, 0.5, terrainBlendFactor)
    albedo         = saturate(albedo * diffuseHighPass * 2)
#ifdef cAdaptToTerrainNormal                                                    :494-506
    if (cNormalSkirtHeight != 0)
        nDotL = abs(dot(input.NormalWS, cLgtDirectionInv.xyz)) ; shadowFix = saturate(lerp(0.2, nDotL, 4))
        normalWS  = normalize(lerp(normalWS, terrainNormalWS, terrainBlendFactor * shadowFix))
#ifdef USE_TERRAIN_TINT                                                         :564-568
    albedo = saturate(albedo * SampleTintMap(PositionWS))
DitheredClip(pixel.xy, FadeState, cPropFadeType > 0)                           :572
albedo *= ObjectColor.rgb                                                      :575
pbr.Gloss = gloss ; pbr.Metallic = 0                                           :584-585
brdf.Flags = BRDF_FLAG_DISABLE_UNDISCOVERED ; lit = PbrLighting(brdf, pbr)     :600
Color.rgb = ApplyUndiscovered(lit, PositionWS)                                 :616
ApplyScattering(...) ; Color.rgb *= Color.a ; CompressLDR(...)                 :618-623
```

`SampleTintMap` / `BlendTerrainGrit` / `SampleTerrainNormal` / `AdjustToTerrainHeight` are the terrain surface
shader's functions (`docs/anno1800/island/TINT-COMPOSITION.md`, `docs/anno1800/reference/testings/AGENT-MATSHADER.md`;
→ `ANNO1800-10-TERRAIN-MATERIALS-BAKE-TINT.md`). Terrain props are terrain-integrated by construction: all 76
local terrain props enable `cUseTerrainGrit` and `ENABLE_TERRAIN_MATERIAL`; 50 of 76 set a non-zero
`cNormalSkirtHeight`. Evidence set: `prop_terrain.fx:416-506,564-568`;
`include/functions_terrain.fxh:37-91,145-154,240-303,316-479`.

**Two key-name traps:**

* The tint switch is `USE_TERRAIN_TINT` (`prop_terrain.fx:67-73`, default `true`), **not** `cUseTerrainTinting`.
  Terrain `.prp` write `cUseTerrainTinting` (47 of 76 local files `1`, 29 `0`) and it is dead for Terrain props;
  the real key appears in only 7 of 76 (`pebbles_ice_01..04`, `rock_ice_17/19/20`).
* `cMixTerrainTexWithDiffuse` and `cDiffuseTerrainMixContrast` are dead; the mix is hardcoded as the
  8×-contrast high-pass (`prop_terrain.fx:477-489`). Authored `cDiffuseTerrainMixContrast` is `8.000000` in the
  shipped data, equal to the constant — harmless for these assets, but not honoured.

## 9. `Grass` / `Pebble` — `prop_grass.fx` / `prop_pebble.fx` → `include/prop_terrain_object.fxh`

Neither occurs in the example island. Both go through `psGrass` (`include/prop_terrain_object.fxh:400-502`):

```
diffuse = GammaToLinear(tex(cPropDiffuseTex, uv))
clip(diffuse.a - min(cAlphaRef * 18.0, 0.9))                  // no-MSAA path   :420
albedo  = AirQualityAlbedoModify(diffuse.rgb) * ObjectColor.rgb * ColorBoost    :423-426
gloss   = 0 (grass) | cGlossiness (pebble)                                      :466-471
lit     = PbrLighting(...) ; Color.rgb *= Color.a ; CompressLDR                 :473-501
```

`prop_grass.fx` defines `DISABLE_GRASS_NORMAL_MAPPING`, `BRDF_DISABLE_SPEC_LIGHTING`,
`ENABLE_PROP_WIND_MOVEMENT`, `ENABLE_PROP_Y_SCALING`, `ENABLE_PROP_VISIBILITY_TEST`, `ENABLE_USE_ALPHA_DITHERING`.
Grass casts no shadow (comment `prop_grass.fx:11-14`). Grass delivery on `prop_grass` → `ANNO1800-11-VEGETATION.md`.

## 10. Wind (vertex shader)

### 10.1 Trunk/leaf wind — `include/functions.fxh:728-762` (source CONFIRMED; whether it is live: see §C row 3)

```hlsl
// vsPlant: prop_plant.fx:464-467
leafDeflection  = 0.06 * plantScale.y * foliageMask        // LEAF_WIND_DEFLECTION  (prop_plant.fx:38)
trunkDeflection = 0.25 * plantScale.y                      // TRUNK_WIND_DEFLECTION (prop_plant.fx:37)
ComputeWind(positionWS, input.PositionOS, plantPosition, normalWS, leafDeflection, trunkDeflection);

intensity = pow(saturate(positionOS.y / 3.5), 1.5)
rand      = Rand(centerWS.x, centerWS.z) * centerWS.x * centerWS.z
randomDeflection   = frac(rand) - 0.5
localWindDirection = normalize(cWindDirection + randomDeflection)
windStrength       = cWindStrength + pow(saturate(sin(t*0.4 - x*windDir.x*0.01 - z*windDir.y*0.01)),1.5) * 4.0
pos += normal * (leafDeflection * sin(t*10 + rand + (x+y+z)*10) * windStrength * 0.01)       // leaf jitter
swingingFac = localWindDirection * (trunkDeflection * sin(t + rand*0.1) * intensity * max(0.5,windStrength) * 0.15)
leaningFac  = localWindDirection * (trunkDeflection * intensity * windStrength * 0.15)
pos.xz += swingingFac + leaningFac ; pos.y -= length(swingingFac + leaningFac) * 0.15
```

`Rand(a,b) = frac(sin(dot((a,b),(12.9898,78.233))) * 43758.5453)` (`include/functions.fxh:720-723`).
`cWindDirection`, `cWindStrength`, `cTimer` are per-frame constants (`include/constants.fxh:81,109-110`).
Wind evidence set: `include/functions.fxh:728-762` + `prop_plant.fx:37-38,464-467`.

### 10.2 Farm-field wind — `ComputeFieldWind`, `include/functions_prop.fxh:230-301`

`FARM_FIELD_WIND` (4 of the 124 local `Plant` props, and every farm field) is a gust-line model; it also
returns `colorBoost` that multiplies the albedo (`prop_plant.fx:581`):

```hlsl
heightIntensity = pow(saturate(positionOS.y/3.5), 1.5)
lineOffset      = tex(cNoiseTex2, positionWS.xz*0.01).a*2 - 1
noiseSample     = tex(cNoiseTex2, float2(cTimer.x*0.1,0)).ga * 0.5 + 1
lineVariation   = 7*noiseSample.y ; speed = 4 ; size = 10*noiseSample.x ; lineSpawnTime = 16 ; strength = 5
curValue = fmod(abs(x*windDir.x + z*windDir.y + lineOffset*lineVariation - speed*cTimer.x), lineSpawnTime)
... two smoothstep bounce envelopes ...
displacement += heightIntensity * cWindDirection * sin(cTimer.x*7) * cWindStrength * 0.15   // weak constant
displacement *= saturate(max(scaleY, 0.01))
positionWS.xz += displacement ; positionWS.y -= length(displacement) * 0.15
colorBoost     = 1.0 + length(displacement) * cWindColorBoost
```

`cWindColorBoost` is a real `.prp` key (`prop_plant.fx:153-161`, default `3.0`), live only here. `.prp`
`cTrunkWindDeflection` / `cLeafWindDeflection` are not read (constants `0.25` / `0.06`, §13). The delivery
audit (§14.6 W1) reads `ComputeWind` as commented out in `functions_prop.fxh:221-228`, making field wind the
only wind path in 1800 plants.

## 11. Terrain integration — switch summary

| `.prp` key | family | effect |
|---|---|---|
| `cUseTerrainTinting` | **Plant only** | albedo × `SampleTintMap(PositionWS)`; Plant also applies `cBoostTerrainTinting` contrast `lerp(0.5, tint, 4) * 0.7` clamped `[0,2]` and `cTerrainTintIntensity` (`prop_plant.fx:473-490`). SimplePBR never reads it — `functions_pbr.fxh:24` guards it with `TERRAIN_TINTING_ENABLED`, not defined by `prop_simple_pbr.fx`. Terrain uses `USE_TERRAIN_TINT` (§8) |
| `cUseTerrainGrit` + `cNormalSkirtHeight` | Terrain (and via `TERRAIN_GRIT_ENABLED`, not set for SimplePBR, `functions_pbr.fxh:34`) | `BlendTerrainGrit` tri-planar grit, slope `pow(saturate(normalY + cGritSlope), 16)`, skirt `normalY = lerp(normalY, 1, pow(1 - saturate((y-h)/skirtHeight), 3))` (`include/functions_terrain.fxh:316-479`) |
| `ENABLE_TERRAIN_MATERIAL` + `cPropTerrainDiffuseTex` / `cPropTerrainNormalTex` / `cTerrainTexRepetition` | Terrain | tri-planar terrain material replaces albedo and normal, then 8×-contrast high-pass re-injection (§8) |
| `cAdaptToTerrainNormal` | Terrain | normal blend to terrain normal by `pow(d,4)` inside the skirt |
| `cAlignToTerrainNormal` | Plant, Terrain, Grass | vertex: `AdaptPropToTerrainHeight` offsets along the terrain normal (`include/functions_prop.fxh:121-157`) |
| `PROP_TINT_ENABLED` + `cPropTintTex` / `cPropTintTiling` / `cPropTintIntensity` | Plant | world-XZ tint map × `plantColor.rgb` (`prop_plant.fx:492-505`) |
| `AdaptTerrainHeight` (per instance) | all | `positionWS = AdaptPropToTerrainHeight(...)`, `AdjustToTerrainHeight` = `y += terrainHeight(x,z) - objectPosY` (`include/functions_terrain.fxh:295-303`) |

## 12. Render states and techniques (CONFIRMED, source)

| effect | technique | pass | state block | contents |
|---|---|---|---|---|
| `prop_plant.fx` | `PlantDefault` (`:1120`) | 0 | `sbPlant` (`:1027`) | `ZFunc = EQUAL`, `ZWrite = FALSE` (+ `CullMode = NONE` if `DOUBLE_SIDED`) |
| | | 1 | `sbPlantWithoutZPrePass` (`:1057`) | defaults |
| | | 2 | `sbPlantAlpha` (`:1068`) | `PREMULT_ALPHA_BLEND_STATES` |
| | `PlantShadow` (`:1106`), `PlantNormalsDepth` (`:1150`) | | | colour write off / RGB only |
| `prop_simple_pbr.fx` | `PropDefault` (`:461`) | 0/1/2 | `sbProp` / `sbPropEqual` / `sbPropAlpha` (`:384-407`) | `LESS_EQUAL` / `EQUAL` / `LESS_EQUAL`+premult |
| | `PropForceAlpha` (`:493`) | 0/1 | `sbPropDepth` / `sbPropForceAlpha` | depth-only `clip(a-0.95)`, then standard blend |
| | `PropReflection` (`:514`) | 0 | `sbPropReflection` (`:439`) | `CullMode = CW` |
| `prop_terrain.fx` | `PropDefault` (`:813`) | 0/1/2 | `sbProp` (`:750`) `ZFunc = EQUAL` | |
| | `PropForceAlpha` (`:845`) | — | **empty technique** | |
| | `PropReflection` (`:849`) | 0 | `sbPropReflection` (`:791`) | `CullMode = CW` |

Ranges: `prop_plant.fx:1027-1162`; `prop_simple_pbr.fx:384-526`; `prop_terrain.fx:750-861`. The engine's Z
pre-pass fills depth first (`Props (Z Pre-Pass)`, `RD3D-SHADERS.md:248`), hence `EQUAL`. A single-pass viewer
must use `LESS_EQUAL` + depth write — a viewer decision, reported as such.

## 13. `.prp` keys: dead and live

**Dead (absence claim, exhaustive):** `Select-String` over all 89 `.fx` + 67 `.fxh` (case-insensitive,
`\b<key>\b`) → zero hits: `cTranslucency`, `cBackFaceTranslucency`, `cFlipBackfaceNormal`, `cNormalEqualize`,
`cEdgeAlphaIntensity`, `DISABLE_ALPHA_TO_COVERAGE`, `cTrunkWindDeflection`, `cLeafWindDeflection`,
`cSunLitSpot`, `cSunReflectSpot`, `cShadowNoise`, `ENABLE_SHADOW_NOISE`, `cShadowNoiseNear`,
`cShadowNoiseSize`, `cShadowDensity`, `cGritEffect`, `cGritEffectSlopeThreshold`, `cInvertGritEffect`,
`cMixTerrainTexWithDiffuse`, `cDiffuseTerrainMixContrast`, `cModelSpecOcclusionTex`,
`SPEC_OCCLUSION_TEX_ENABLED`, `SPEC_OCCLUSION_USE_2ND_UV`, `cModelShadowBias`, `EXCLUDE_FROM_SSR_ENABLED`,
`LATE_PRE_DEPTH`, `LINEAR_SHADOW_INTERPOLATION_ENABLED`.

| dead key | shipped constant | where |
|---|---|---|
| `cTrunkWindDeflection` | `TRUNK_WIND_DEFLECTION 0.25` | `prop_plant.fx:37` |
| `cLeafWindDeflection` | `LEAF_WIND_DEFLECTION 0.06` | `prop_plant.fx:38` |
| `cSunLitSpot` | `SUN_LIT_SPOT_INTENSITY 0.4` | `prop_plant.fx:40` |
| `cSunLitSpotSize` | `SUN_LIT_SPOT_SIZE 8.0` | `prop_plant.fx:41` |
| `cEdgeAlphaIntensity` | local `const float edgeAlphaIntensity = 1.0` | `prop_plant.fx:334` |
| `cGritSkirtHeight` | merged into `cNormalSkirtHeight` | `prop_terrain.fx:100` (comment) |
| `cDiffuseTerrainMixContrast` | `const float contrast = 8.0` | `prop_terrain.fx:480` |

Per-family dead: `cUseTerrainTinting` for SimplePBR and Terrain; `cUseTerrainGrit` for SimplePBR (§11).
`BRDF_TRANSLUCENCY` (which would make `PbrLighting` do `nDotL = lerp(nDotL, 1, translucency)`,
`include/functions_pbr_lighting.fxh:302-303`) is present only as a commented-out `//#define BRDF_TRANSLUCENCY`
(`include/functions_lighting_base.fxh:67`) — never defined. Do **not** implement translucency, back-face
translucency, back-face normal flipping, normal equalisation, edge-alpha intensity, sun-reflect spots,
shadow-noise or the grit-effect slope controls: that would add shading the game does not have.

**Live keys:** `DIFFUSE_ENABLED`, `cModelDiffTex`, `cPropDiffuseTex`, `NORMAL_ENABLED`, `NORMAL_MAP_ENABLED`,
`cModelNormalTex`, `cPropNormalTex`, `cModelMetallicTex`, `METALLIC_TEX_ENABLED`, `cDiffuseColor.*`,
`cAlphaRef`, `cShadowAlphaRef`, `cGlossinessFactor`, `cOpacity`, `DOUBLE_SIDED`, `GLOW_ENABLED`,
`cEmissiveColor.*`, `FORCE_ALPHA_BLEND`, `cUseTerrainTinting`, `cBoostTerrainTinting`, `cTerrainTintIntensity`,
`USE_TERRAIN_TINT`, `cUseTerrainGrit`, `cNormalSkirtHeight`, `cAdaptToTerrainNormal`, `cAlignToTerrainNormal`,
`ENABLE_TERRAIN_MATERIAL`, `cPropTerrainDiffuseTex`, `cPropTerrainNormalTex`, `cTerrainTexRepetition`,
`PROP_TINT_ENABLED`, `cPropTintTex`, `cPropTintTiling`, `cPropTintIntensity`, `FARM_FIELD_WIND`,
`cWindColorBoost`, `DISABLE_PLANT_GLOSSINESS`, `FADE_OUT_SHADOW` (`FADE_OUT_SHADOW` is `1` on 0 of the 124
local `Plant` props: live but unused). The `.cfg` model-material keys of §14.1 (parallax, self-shadow,
wind ripples, night glow) are live in the model effects too.

**How a key reaches the shader (INFERRED).** Each effect declares its keys in a `material { … }` block (e.g.
`prop_plant.fx:52-236`), each with `type = bool` / `float` / `color`, a `default` and, for textures, a
`define = …` link. The engine loads the variant through `FUN_141e9b9b0(path, &defines, …)`
(`renderer.c:503940`): a true `bool` becomes `#define NAME`, false emits nothing, absent falls back to the
declared default. Consistent with `DOUBLE_SIDED` (default false), `USE_TERRAIN_TINT` (true), `GLOW_ENABLED`
(true), `DISABLE_PLANT_GLOSSINESS` (false); the define-list construction was **not** traced (§O 2). It
decides one shipped case: `rock_ice_17/19/20` author `USE_TERRAIN_TINT 0`.

## 14. Runtime delivery audit (2026-11-10)

Method (AGENTS.md pipeline trace): `archive -> reader -> decoded struct -> GPU upload -> binding (root table /
cbuffer / input layout) -> shader term`; every row says **where the value stops**. Nothing under `src/` was
modified. Classes: **A** in the files, never read; **B** read but partly (field/channel/record dropped or
mis-assigned); **C** decoded, not uploaded / bound / consumed; **D** not in the files (runtime-generated or absent).

### 14.0 Measurement basis

| item | value |
|---|---|
| island (all runtime numbers) | `moderate_3rdparty06_01`, run session `c8ee3e46` (2026-11-10 19:54, 64×64, `maindata`) |
| reader populations | `.prp` **3,405**, `.cfg` **7,927**, `.rdm` **23,790** (from `file.db`, `RdaFileSystem`) — `docs/audit/READER-PRP-2026-11-10.md`, `READER-RDM-2026-11-10.md` |
| key census | `docs/audit/READER-PRP-2026-11-10-census.tsv` (493 element names, per-key counts) |
| shader lines | `reference/shaders/1800/data/shaders/**` (byte-checked against the archive by the PRP audit §0) |
| prop totals, this island | **279** GPU meshes, **4,162** draw instances, **569** shipped LOD levels, 105/105 diffuse, 61/61 normal, 31/31 metallic (PropGrid) + 129/129 (placement), **197** prop textures at full level, **508.8 MiB** |
| shipped-shader props | **43** Plant meshes through **15** `.fxo` variants |
| LSAO | **102** `.brp` ProbeGrids summed over **2,355** placements into a 128×128×7 volume |

### 14.1 Material keys — `.prp` / `.cfg`

Readers: `PropDescriptor.ReadMaterial` (`src/IslandEditor.Viewer/PropDescriptor.cs:226-256`) and
`ObjectConfig.ReadMaterial` (`src/IslandEditor.Viewer/ObjectConfig.cs:327-358`).

| # | class | key → effect | archive | reader | last stage | engine evidence | change |
|---|---|---|---|---|---|---|---|
| M1 | **A** | `PARALLAX_MAPPING_ENABLED`, `HEIGHT_MAP_ENABLED`, `cHeightMap`, `cParallaxScale` → parallax occlusion | `.cfg` **5,037 / 5,173 / 4,011 / 5,106** files (`READER-PRP…census.tsv:173-177`) | `ObjectConfig.cs:327-358` — not read | — | `model_materials.fxh:191-197` (default **true**), `model_materials.fxh:149-165` (`cHeightMap`, default `default_height.png`, default false), `model_common.fxh:86`, `functions_parallax.fxh:14-45` (3-12 samples, offset `(-viewTS.xy/viewTS.z)*scale*0.01`) | 3 fields on `ObjectMaterial`, resolve `cHeightMap` via `ResolveTexture`, new t-slot, `cParallaxScale` into the prop constant block (root **64/64** dwords, §14.8), tangent-space loop in `Shaders/Prop.hlsl` |
| M2 | **A** | `SELF_SHADOWING_ENABLED` → surface self-shadow | `.cfg` **5,106** | same | — | `model_materials.fxh:199-204` ("needs a height map texture"), `model_common.fxh:90-93` (`SelfShadow`, `LightTS`) | same upload as M1; reuses `cParallaxScale` ("Parallax/Self-Shadow Scale") |
| M3 | **A** | `WIND_RIPPLES_ENABLED`, `cWindRippleTex`, `cWindRippleTiling/Speed/NormalIntensity/MeshIntensity` | `.prp` **857**, `.cfg` **3,924** (1,188 / 648 / 1,188 elements in `.prp`) | both | — | `prop_simple_pbr.fx:13` (`ENABLE_MODEL_WIND_RIPPLES`), `:156`, `:294`; `model_materials.fxh:24-26,309-365`; `functions_environment.fxh:29-76` (`cAccumulatedWind`, `cWindRippleMeshIntensity * min(cWindStrength,1.5)`) | define + 5 floats, resolve texture, 4 dwords + 1 binding; needs W1 first |
| M4 | **A** | `NIGHT_GLOW_ENABLED`, `cNightGlowMap` → night emissive | `.prp` **206**, `.cfg` **5,700 / 1,175** | both | — | `model_materials.fxh:288-302`, `model_common.fxh:474-512`. Blockers: (a) define + texture, (b) `cNightGlowBrightness` (`constants.fxh:129`) **no viewer code writes**, (c) per-instance `GetElectrifiedValue` / `GetRandomValue` (`model_common.fxh:263-264`) in `modelConstant`, no slot in `PropConstantLayout` (correction to `RO-PLACEMENT`, §C) | read define + map; 1 dword in cbPerFrame; 2 bits per instance in `IslandPropInstance` |
| M5 | **A + C** | `PROP_TINT_ENABLED`, `cPropTintTex`, `cPropTintTiling`, `cPropTintIntensity` | `.prp` **486** carry it, **36** set 1 (3,405-file dump); both `bush_moderate_01_large/medium.prp` on this island | both | **bound** (2026-11-28) at the fourth material SRV (`Dx12Viewer.ShippedPlants.cs:324`, `:333-361`); a name with no shipped `_0.dds` prints `RO-PROP-TINT-UNBOUND` and writes `cPropTintIntensity=0` (identity), not a silent null | `prop_plant.fx:165-198`, `:492-505`: `propTintSample = lerp(1, sample, cPropTintIntensity); plantColor.rgb *= propTintSample` | bind at `materialSlot + 3`; the 302-instance/50 % albedo defect is fixed |
| M6 | **A** | `cAlignToTerrainNormal` | `.prp` **768** (Plant 486, Terrain 233, Grass 49) | `PropDescriptor.cs:247` parses the *different* `cAdaptToTerrainNormal` | Plant delivered (shipped `.fxo` define); Terrain/Grass not | `prop_plant.fx:202`, `:440-447`; `prop_terrain.fx:51`; `prop_terrain_object.fxh:124-130,200-207` | field on `PropMaterial`/`ObjectMaterial`, `dyWS * terrainNormal` in `Prop.hlsl` VS |
| M7 | **B** | `DIFFUSE_ENABLED` on `.prp` | **24 materials in 17 files** author 0 (22 still name a diffuse; READER-PRP §3.2 "22+2") | no field; `PropModels.cs:157` binds when a path exists; `PlacementGraphic.cs:285` | bound + sampled | `model_common.fxh:323-367` (`#else` → `(0.5,0.5,0.5,1)`) | `DiffuseEnabled` + gate + ×0.5 (the `.cfg` path does, `PropModels.cs:676`) |
| M8 | **B** | `cGlossinessFactor` on `.prp` | **225** files, **82** ≠ 1.0 | property `PropDescriptor.cs:431`, never assigned in `ReadMaterial` | `PropModels.cs:318` `?? 1f` → `ToneMapX` → `Prop.hlsl:369` | `model_materials.fxh:89-96` (default 1.0), `model_common.fxh:530-538` | one line; see §C row 5 (the model effects compile the factor out) |
| M9 | **A** (delivered for Plant) | `FARM_FIELD_WIND`, `cWindColorBoost`, `DISABLE_PLANT_GLOSSINESS`, `FADE_OUT_SHADOW`, `DOUBLE_SIDED`, `cUseTerrainTinting`, `cBoostTerrainTinting` | `.prp` 486-506 each | not read by `PropDescriptor` | delivered for Plant: `Dx12Viewer.ShippedPlants.cs:221-234` (`ShippedLocals`) matches defines to the shipped `.fxo`; `WriteShippedMaterial` (`:236-262`) writes floats by name | `prop_plant.fx:97-111,145-153,218-235` | none for Plant; gaps for SimplePBR/Terrain/Grass (`Prop.hlsl`) |

Material-table slot order (M5): `prop_plant.fx:255-257` declares `cPropDiffuseTex`, `cPropNormalTex`,
`cPropTintTex` with no explicit registers → `+0 cbuffer, +1 diffuse, +2 normal, +3 tint` (105/105 diffuse and
61/61 normal render with their own texture), so the null third SRV is the tint slot.

### 14.2 Meshes — `.rdm`

Reader `src/IslandEditor.Viewer/Assets/RdmMesh*.cs` (6 files); upload `Dx12Viewer.Props.cs:341-371` (56 B
stride) and `ShippedPlants.cs:190-198` (raw stride).

| # | class | resource | archive | reader | last stage | engine evidence | change |
|---|---|---|---|---|---|---|---|
| R1 | delivered | LOD ladder `<stem>_lod0..4.rdm` | 20,117 of 23,790 paths carry `_lodN` | `PropLod.cs:17-22`; `PropModels.cs:1090-1121` | uploaded `Dx12Viewer.Props.cs:1123-1139`, selected `PropLod.cs:28-57`, drawn `:1142-1157`; 569 levels | `0x141e7ec90` (naming), `0x141e50380` (selection), `141d82e80..96` (nearest shipped), `141e503b1` (`mov ebx,5`) | residual: shadow pass draws level 0 only (`RO-PROP`); `LevelPath` needs `_lod0.` (165 `_lodN_<suffix>` files + 615 stems with a hole, `READER-RDM §6`) |
| R2 | **B** | skin `W`/`I`, `root+0x0C` skin block, `meta+0x18` skeletonIndex | 612 `.rdm` carry `W`, 2,787 `I`; **63 meshes** here | `RdmMesh.Descriptors.cs:23-26` names them; `RdmMesh.Attributes.cs:44-80` no case 6/7; `RdmMesh.cs:239-242` | bind pose, reported once (`RdmMesh.Reporting.cs:70-100`) | `W`=BLENDWEIGHT / `I`=BLENDINDICES, table `0x1451fd4a0` (`READER-RDM §2`); skinning `model_common.fxh:140-141` (`GetWorldMatrix`) | decode + upload; skeleton evaluation blocked on skin block layout |
| R3 | **B** | second UV (`T` ×2) | **157** `.rdm` (`0123445` 133, `01234455` 12) | UV0 is no longer overwritten: only the first `T` fills `uv` (2026-11-29, `RdmMesh.Attributes.cs:63-70`); the second `T` is read past but its values are not stored, so the 157 meshes that sample UV1 still use UV0 | sampled at t0 with UV1 | `model_common.fxh:163`; `functions_pbr.fxh:45-53` | store Uv0/Uv1 and select per material |
| R4 | **HAVE** | `meta` records 1…N | implemented: `RdmMesh.cs:208-251` loops every record and merges same-format records (vertices appended, indices rebased, per-instance material kept, bounds unioned); a record with a different vertex format is reported and skipped (`ReportSkippedRecord`) | — | one mesh per record (`READER-RDM §7 F1`, `chunk-18.c:138832`, `:139023-139050`) | done 2026-11-29 (same-format merge; cross-format records still skipped) |
| R5 | **D** | VAT | — | `RdmMesh.cs:180-184` rejects `metaAnim` clips by name (2,340 clip files) | — | `model_vertex_anim.fx:190-270` (`cVtxAnimPosTex`, `PosTex2`, `ColorTex`, `NormalTex`, `RotTex`); `model_common.fxh:124-132` | nothing: stride = descriptor sum on 21,450/21,450; 0 `cVtxAnim*` keys in the census |
| R6 | **D** | light probes in `.rdm` | — | — | — | probes live in `.brp` (`PROP-MODELS.md §5`) | nothing |
| R7 | **B** | `meshInfo.material` sanity, index range | 21,450 files | `RdmMesh.cs` checks `max index < vertex count` and prints `RenderOmission` when a mesh indexes past its vertices (2026-11-29); `meshInfo.material` sanity is still open | — | — | index assertion done (holds on 21,450/21,450 shipped); material assertion open |

### 14.3 Vegetation scatter, clusters, ground objects (detail → `ANNO1800-11-VEGETATION.md`)

| # | class | resource | finding |
|---|---|---|---|
| V1 | **B + not consumed** | `data/config/engine/prop_sets/prop_sets.xml`, **2,089 lines**: 20 `GroundType`s, **12** `PropSet`s, **227** `Prop` specs (Radius, ThresholdMin/Max, GroundType, Probability, Min/MaxScaleFactor, AdaptTerrainHeight) | `GameBootSequence.cs:115` reads bytes into `GameBootData.PropSets` (no other consumer); `IslandSceneLoader.cs:644-659` only tests the set name (`PropSetLists`); one `RO-PROP-SET` line per island (`PropModels.cs:886-893`). Engine `CPropSet::Load 0x141e03c50` (not decompiled). This island selects set "Moderate" |
| V2 | **D** | `_fusedprop` cluster meshes | **0** files match `fused` (`RdaConsole list <game> fused --all` → "0 shown"; 37 `_cluster` hits are unrelated ornaments). Distance clusters are built at runtime: `distance_cluster_atlas_packer.fx:30-33` writes `RWTexture2D` BC3/BC1 atlases, consumed by `distance_cluster.fx` (`cbDistanceCluster`, `DClusterMaterial`). Rename the omission to "distance-cluster atlas not built" (§C) |
| V3 | delivered | ground objects from `.tmc` pages | **502** instances over 4 grass/reed files on this island |

### 14.4 Probes and particles

| # | class | resource | finding |
|---|---|---|---|
| P1 | **C (partial)** | `.brp` `Prop/ProbeGrid` → `cOcclusionProbeTex` (LSAO) | `OcclusionProbeVolume.cs:12-59` (Dimensions, GridOriginRS, VoxelSizeRS, per-voxel `Occlusion` float4); encoded `:90-102`, summed `:79-87`, uploaded `Dx12Viewer.OcclusionVolume.cs:101-137` as R8G8B8A8_SNorm 128×128×7, bound at **t22** `ShippedPlants.cs:394-395`, constants `:156-160`; engine `constants.fxh:331` (t22), `functions_lighting_base.fxh:382-385,743-788,826`. Delivered for shipped plants + terrain; absent from `Prop.hlsl` (root 64/64, no t22). Column-height producer `[r15+0x28]` NOT FOUND (CoarseHeightMap stands in, printed); directional turn uses placement rotation (INFERRED). Probe source `0x141efc0e0`, `0x141f36607` (`OcclusionProbeVolume.cs:8-9`) |
| P2 | **A** | `.rdp` particle/effect documents (every waterfall), `data/graphics/effects/**/*.rdp` | no reader (`IslandFileAudit.cs:148`; `IslandReferenceAudit.cs:288` "not needed"); shaders `particle.fx`, `constants_particle.fxh`, `functions_particle.fxh` ship. Visible case: `RO-WATER` "waterfalls" |
| P3 | delivered | `.brp` `LowPolyData` | `PropModels.cs:94-101` classifies a `.brp`-only prop as not drawable (no display mesh) |

### 14.5 Textures

| # | class | resource | finding |
|---|---|---|---|
| T1 | delivered | diffuse `<stem>_0.dds`, normal, `cModelMetallicTex` (R metallic, A AO) | `PropModels.ResolveTexture:1124-1152`, `TextureQuality.Resolve:47-60`, `Dx12Viewer.PropTextureBudget.cs:21-56`; shipped BC blocks with own mips (`UploadRawDds:87-121`), bound t0 / t3-4 / t2-3; level step `0x141ec1750`/`0x141ec1830` |
| T2 | **A** | `cHeightMap`, `cNightGlowMap`, `cWindRippleTex`, `cPropTintTex`, `cSeparateAOTex`, `cSpecularColor` | not read; `cHeightMap` (4,011 `.cfg`) highest value |
| T3 | **C** | TMMU budget / residency | `TextureMemoryBudget.cs:33-60` (`0x141dec590` budget, `0x141dece80` accept rule), `Accept` per texture (`Dx12Viewer.PropTextureBudget.cs:32-48`); engine `TextureManager_ResolveDowngradedPath 0x141ec1830` (coarsest level ≤2). **No eviction/idle downgrade**: `_propTextureResources` (`Dx12Viewer.cs:474`) is append-only, so the 150-frame downgrade never happens (`RO-TMMU-ORDER`). Blocker: sort key `0x141ceeaa0` and size fn `0x141dba420` undecompiled |

### 14.6 Where the chain breaks, and W1 (wind constants)

| stage | lost there |
|---|---|
| archive → reader | 10 material keys (M1-M6, M9 on the non-Plant path); `.rdp` (P2); `prop_sets.xml` contents (V1) |
| reader → decoded | `W`/`I` (R2), second `T` (R3, replaces UV0), `meta` records 1…N (R4), `cGlossinessFactor` (M8), `DIFFUSE_ENABLED` (M7) on `.prp` |
| decoded → uploaded | nothing: 279 meshes, 4,162 instances, 197 textures reached the GPU |
| uploaded → bound | `cPropTintTex` bound (M5); LSAO not in the ported `Prop.hlsl` (P1); `cWindDirection`/`cWindStrength`/`cAccumulatedWind` are written (`Dx12Viewer.ShippedPlants.cs:385`,`:952`) and `cNoiseTex2` is bound at global t7 (`WriteShippedGlobalTables`) as of 2026-11-29 |
| bound → shader term | parallax, self-shadow, wind ripples, night glow, prop tint (Plant), terrain-normal alignment for Terrain/Grass, skinning, VAT, particles |

**W1.** `RO-SHIPPED-PLANT` says "wind constants are not read yet (no sway)". Measured:

| constant | shipped source | viewer |
|---|---|---|
| `cWindStrength` | **engine writer CONFIRMED 2026-11-28:** `UpdateFrameConstants 0x141e678a0` loads `weather+0x28` (`141e67fe1`) and stores `cbPerFrame+0x100` (`141e68003`). Source object is the weather singleton `[0x1462bc7c8]`; ctor `FUN_141e73650` initialises `+0x28 = 0`. Animated from `<WeatherFeature><Wind>`, **not** ambient `<WindStrength>` (that value feeds `cWaveWindSpeed`) | parsed into water settings (`AmbientSettings.cs:60-61,194-195`), **wrong source**; never written to cbPerFrame |
| `cWindDirection` | **engine writer CONFIRMED 2026-11-28:** same function loads `weather+0x2c/+0x30` (`141e67fe6`/`141e67feb`) and stores `cbPerFrame+0xf8/+0xfc` (`141e67ff3`/`141e67ffb`). Ctor sets **`(1,0)`** (`+0x2c=1.0`, `+0x30=0`); **ambient `<WindDirection>` absence falls back to `(1,0)`**, not zero | never parsed or written |
| `cAccumulatedWind` | **engine writer CONFIRMED 2026-11-28:** `t = clock([weather+0x3c]) * 0.001` (`141e68027`/`141e68030`), `accum += dir * strength * t` (`141e6803d`/`141e68041`/`141e68057`), wrap 10000 (`141e680a1..`); stores `+0xf0/+0xf4` (`141e680c9`). Not stored in ambient | never written |
| `cNoiseTex2` (t7) | **`data/graphics/effects/noise/noise01.png`** — `FUN_141e66650` binds it to the `cNoiseTex2` material parameter by name; no `.prp`/`.cfg` key | path **HAVE**; **bound** at global t7 (`WriteShippedGlobalTables` → `WaterPass.Noise01SrvSlot`, 2026-11-29), with `RO-PROP-WIND` when the water pass or noise is absent |
| `cNoiseTex` | **`.../noise_tex_3_16.png`** — same binder (`FUN_141e66650`) | path HAVE; not bound |
| `cNoiseTex3D` | **`.../noise_3d.dds`** — same binder | path HAVE; not bound |
| `cBlueNoiseTex` | **`.../blue_noise_32.png`** — same binder | path HAVE; not bound |

Consequence: the **engine** drives `ComputeFieldWind` (`functions_prop.fxh:230-301`) from the live weather
object (`(1,0)`/0 at construction, then `<WeatherFeature><Wind>`); ambient `<WindStrength>` is **not** its
source. The **viewer** writes none of the three constants, so `cWindDirection * cWindStrength` is
zero: 2 `bush_moderate` meshes (302 instances) and the 486 farm props do not sway and
`colorBoost = 1 + 0*cWindColorBoost`. `ComputeWind` is commented out in `functions_prop.fxh:221-228`
per this audit (§C row 3). The four noise paths are now known (`FUN_141e66650`); binding `cNoiseTex2` alone
does not restore sway until the viewer writes the weather-driven constants (or the engine defaults
`(1,0)`/0 plus its `<WeatherFeature>` animation).

### 14.7 Not defects

| item | why |
|---|---|
| `cAdaptToTerrainNormal` | read (`PropDescriptor.cs:247`), `ToneMapW` bit 2, consumed (`Prop.hlsl:392,408,461`) |
| `cTerrainTexRepetition`, `cNormalSkirtHeight`, `cUseTerrainGrit`, `ENABLE_TERRAIN_MATERIAL` | read, uploaded, consumed (`Prop.hlsl:416-466`) |
| `DOUBLE_SIDED`, `cShadowAlphaRef`, `GLOW_ENABLED`, `cEmissiveColor` | delivered (`Dx12Viewer.Props.cs:238-247`, `Prop.hlsl:543-560`) |
| normal divisor 255 vs 127 | §4.3 |
| `.brp`-only props not drawn; 0 `_fusedprop`; no VAT | P3, V2, R5 |

### 14.8 Ranked fix list (root cost: the prop root signature is at the 64/64 DWORD limit)

| rank | fix | closes | population | effort |
|---:|---|---|---|---|
| 1 | **DONE 2026-11-28** — bind `cPropTintTex` at the fourth material SRV (`ShippedPlants.cs:324`, `:333-361`); missing `_0.dds` prints `RO-PROP-TINT-UNBOUND` + intensity 0 | M5 | 36 `.prp`; 302 instances here | fixed; also removes a debug-layer null-descriptor sample |
| 2 | `RdmMesh.Attributes.cs` keeps the first `T` as UV0 and the second as `Uv1`/`HasUv1` (2026-11-29); a shader still has to sample UV1 | R3 | 157 meshes | S |
| 3 | `cGlossinessFactor` in `ReadMaterial` | M8 | 82 files | S |
| 4 | `DIFFUSE_ENABLED` + ×0.5 | M7 | 24 materials / 17 files | S |
| 5 | parallax + self-shadow (port `functions_parallax.fxh:14-45`) | M1, M2, T2 | 5,037 / 5,173 / 4,011 / 5,106 `.cfg` | L (free 4 dwords: `ShadowBlock` to a CBV range, or drop unused `post.w`) |
| 6 | wind: write `cWindStrength`, derive `cAccumulatedWind` (`constants.fxh:29-30`), bind `cNoiseTex2` | W1, M3 | 302 instances here; 486 farm + 857 ripple `.prp` | M (path of `cNoiseTex2` unknown) |
| 7 | decode `W`/`I`, then skeleton | R2 | 612 / 2,787 files; 63 meshes here | M / L |
| 8 | `meta` records 1…N | R4 | 120 files / 1,139 meshes (harbour tanks, 258-part mining structures) | M |
| 9 | `prop_sets.xml` scatter | V1 | 12 sets / 227 specs | L |
| 10 | `.rdp` reader + particles; LSAO in `Prop.hlsl` | P2, P1 | waterfalls; every non-Plant prop | L |

## 15. Evidence residue

Claims whose evidence is cited only here: plant alpha `prop_plant.fx:325-339,569-573,631-640`; glow
`include/model_common.fxh:424-528` + `include/functions_lighting_base.fxh:178,283` + `include/functions.fxh:613-626`;
normal decode `prop_plant.fx:583-595`, `include/model_common.fxh:392-460`, `prop_terrain.fx:388,405-414`.

## 16. Viewer state (dated; leads, not current facts)

### 16.1 Data kept (2026-11-07)

`src\IslandEditor.Viewer\Assets\RdmMesh.cs:105`:

```csharp
public readonly record struct RdmVertex(Vector3 Position, Vector3 Normal, Vector2 Uv, Vector3 Tangent, Vector3 Bitangent, Vector4 Color0 = default, bool HasColor0 = false);
```

`COLOR0` kept as one float (foliage mask) uploaded `R32_Float`; `COLOR1` dropped. `PropMaterial`
(`src\IslandEditor.Viewer\PropDescriptor.cs`) parses `DiffusePath, NormalPath, MetallicPath, DiffuseColor,
AlphaRef, DoubleSided, Glow, Emissive`; of the live keys (`Opacity`, `GlossinessFactor`, `ForceAlphaBlend`,
`UseTerrainTint`, `BoostTerrainTint`, `TerrainTintIntensity`, `PropTint*`, `UseTerrainGrit`, `NormalSkirtHeight`,
`EnableTerrainMaterial`, `TerrainTexRepetition`, `PropTerrainDiffuse/Normal`, `FarmFieldWind`, `WindColorBoost`,
`DisablePlantGlossiness`, `AlignToTerrainNormal`) all are consumed except `Opacity`, `ForceAlphaBlend`,
`PropTint*`, `FarmFieldWind`/`WindColorBoost`, `DisablePlantGlossiness`; `GlossinessFactor` is not parsed.
`PropScene.Load` resolves diffuse, Terrain/Plant `cPropNormalTex`, model `cModelNormalTex` (`NORMAL_ENABLED=1`)
and `cModelMetallicTex` (`METALLIC_TEX_ENABLED=1`) by the `<stem>_0.dds` rule and counts resolved / NOT FOUND /
no-key per family. Symbols to prefer over lines: `PropShaderSource`, `_propPipeline`, `PropMaterial`, `RdmVertex`;
`src\IslandEditor.Viewer\PropModels.cs`; `src\IslandEditor.Viewer\Rendering\Dx12Viewer.cs`.

### 16.2 Planned prop pixel shader (2026-11-07 design)

Three entry points selected by `PropModel.Type` (§3); vertex layout 32 B → 60 B:

```
PropInput: POSITION(f32x3) NORMAL(f32x3) TEXCOORD0(f32x2)
           TANGENT(f32x3) BINORMAL(f32x3) COLOR0(R32_Float)                // 60 B
```

**Plant** (from §6):

```hlsl
float4 diff = GammaToLinear(diffuseTex.Sample(aniso, uv));
float  mask = input.color0.x;
float  camA = pow(abs(dot(normalize(cross(ddx(ws), ddy(ws))), normalize(camPos - ws))), 1.0 * mask);
float  aRef = cAlphaRef;                    // AirQualityAlphaRefModify is identity at high air quality
clip(diff.a * camA - aRef * 0.25);
float3 albedo = diff.rgb * ((mask > 0.0) ? instanceColor.rgb * cDiffuseColor : 1.0);
float3 N = normalWS; float gloss = 0.0;
if (normalMapEnabled) { float4 n = normalTex.Sample(aniso, uv); float3x3 m = float3x3(T, B, N);
    float3 ts; ts.xy = 2*n.xy - 1; ts.z = sqrt(1 - saturate(dot(ts.xy, ts.xy))); N = normalize(mul(ts, m)); gloss = n.a; }
clip(diff.a - aRef);
float3 lit = Lighting(albedo, N, gloss, 0.0, float3(0,0,0), aoDisabled: true);
out.rgb = lit * instanceColor.a;  out.a = instanceColor.a;
```

**SimplePBR** (from §7):

```hlsl
float4 diff = GammaToLinear(diffuseTex.Sample(aniso, uv));
clip(diff.a - 0.3);                                              // ALPHA_REF, not cAlphaRef
float3 albedo = diff.rgb * cDiffuseColor * instanceColor.rgb;
float4 n = normalTex.Sample(aniso, uv);
float3 ts; ts.xy = 2*n.xy - 1; ts.z = sqrt(1 - saturate(dot(ts.xy, ts.xy)));
float3 N = normalize(mul(ts, float3x3(T, B, N)));
float  gloss = saturate(n.a * cGlossinessFactor);   // DISABLE_GLOSS_FACTOR (prop_simple_pbr.fx:23): shipped gloss = n.a
float  glowA = FixBC7GlowArtifacts(n.b) * (glowEnabled ? 1 : 0);
float3 glow  = glowEnabled ? diff.rgb * cEmissiveColor : 0;
albedo *= 1.0 - saturate(glowA);
float3 lit = Lighting(albedo, N, gloss, metallicTex.r, glow, ao: metallicTex.a);
out.rgb = (lit + glow * glowA * cGlowBrightness) * alpha;  out.a = alpha;
```

**Terrain** (from §8): share the terrain-surface helpers in `src\IslandEditor.Viewer\Terrain\Terrain.cs` /
`TerrainMaterialColors.cs` / `TintAtlas.cs`, do not re-derive.

### 16.3 Pipeline states (2026-11-07)

Both prop PSOs were identical: `_propPipeline` with `RasterizerState = RasterizerDescription.CullNone`
(`Dx12Viewer.cs:2597`), `_propPipelineTwoSided` copies it and sets `CullNone` again (`:2598-2599`), so
`mesh.DoubleSided` changed nothing; `BlendState = BlendDescription.Opaque`,
`DepthStencilState = DepthStencilDescription.Default` (`:599-601`). Needed:

| PSO | cull | blend | depth |
|---|---|---|---|
| opaque | `Back` (front = CW, `FrontCounterClockwise = false`) | none | `LessEqual`, write on |
| opaque double-sided | `None` | none | `LessEqual`, write on |
| alpha (Plant `sbPlantAlpha`, SimplePBR `PropForceAlpha`) | as above | `ONE / INV_SRC_ALPHA` | `LessEqual`, write off |

`LessEqual` instead of the engine's `EQUAL` is a viewer deviation and must be reported.

### 16.4 `RenderOmission`s the viewer must keep printing

`clustered lighting` (`GetPointLighting`/`GetSpotLighting`, `include/functions_lighting_base.fxh:264-275`);
`shadow map` (`SampleShadowMap` / `psShadow2Obj`, `include/functions_shadow.fxh:189-205`);
`ambient occlusion / LSAO / SSAO` (`SampleAmbientOcclusion`; `DISABLE_SSAO_SAMPLING` for plants);
`global illumination` (`DISABLE_GLOBAL_ILLUMINATION` for Plant and Terrain); `environment cubemap`
(`EnvIrradiance`, `GetSpecularEnvironmentRadiance`, `include/functions_pbr_lighting.fxh:40-77`;
`BRDF_DISABLE_ENVMAP_REFLECTION` for plants); `atmospheric scattering` (`ApplyScattering`, `prop_plant.fx:642`,
`prop_terrain.fx:618`); `undiscovered mask` (`ApplyUndiscovered`, `prop_terrain.fx:616`); `air quality`
(`|cAirQuality|`; assume high quality); `prop visibility map` (`TestPropVisibility` / `SamplePropVisibilityMap`,
`include/functions_prop.fxh:162-209`); `LOD fade dithering` (`DitheredClip(pixelPos, FadeState, cPropFadeType > 0)`,
`FadeState = 1`); `MSAA alpha-to-coverage` (`SoftwareAlphaToCoverage`); `prop colour palette` (`Colors/Count`,
no instance field selects an entry, PROP-MODELS §9 #6); `isTree` (`PRPF_...0x40`); `water interaction`
(commented out, `prop_simple_pbr.fx:185-211`, `prop_terrain.fx:508-534`).

### 16.5 Terrain-family tint and terrain material (viewer status 2026-11-06)

`PropPS` applies `USE_TERRAIN_TINT` (`prop_terrain.fx:564-568`) to `<Type>Terrain` props (index 6) unless a
material authors `USE_TERRAIN_TINT 0`; tint atlas at `t8` (prop root table 7, after the height map and the two
irradiance cubes), decoded with the terrain surface's `UncompressTintColor` constants (prop `b1` block, dwords
20-39). `ENABLE_TERRAIN_MATERIAL` (`:416-491`) is ported: tri-planar at `PositionWS / cTerrainTexRepetition` (the
effect's declared default 4.0 when absent, reported), replaces albedo and normal, keeps the 8× high-pass of
the diffuse green against LOD 7, faded by `pow(LinearStep(h + cNormalSkirtHeight, h, y), 4)` under
`cAdaptToTerrainNormal`. Root table 1 is a per-mesh run `[t0 diffuse, t9 terrain diffuse, t10 terrain normal]`;
`toneMap.z` carries the repetition (0 = off), `ambientShare.w` the skirt height. Prop textures then uploaded
with a 2x2-box mip chain (square power-of-two only) so LOD 7 exists; shipped DDS mips not used (superseded by
T1, §C row 6). Grit overlay (`cUseTerrainGrit`, `:438-451`) and terrain-normal blend (`:493-506`) applied; the
grit map uses a wrap sampler instead of `cLinearMirrorSampler` (printed deviation). Props run the shipped aerial
perspective (`prop_simple_pbr.fx:175` ComputeScattering, `model_common.fxh:642` / `prop_terrain.fx:618`
ApplyScattering): the 512 B `b1` block carries `cbScattering` (dwords 48-75) plus `cCamPosition`, `cDayNight`,
`cTimeOfDay` (76-87), evaluated per pixel (shipped VS: per vertex).

### 16.6 Verification gates for a prop change

`SequenceCore --island-audit "<game>" <csv>` (no filter); `IslandViewer --dump-props` over all islands;
one headless frame per island (`IslandViewer --game "<game>" --island <stem> --screenshot <path.png> --size WxH`)
and one render per world size (64/128/192/256/384/768 WS); report table `docs/anno1800/audit/ALL-ISLAND-TESTS.md`.
Targeted checks: `bush_jungle_02_medium` (`packages\colony01_m_06\...\bushes\bush_jungle_02_medium.prp`:
`Type Plant`, `NORMAL_MAP_ENABLED 1`, `DOUBLE_SIDED 1`, `cAlphaRef 0.588`, `cUseTerrainTinting 1`, 32-byte mesh →
grazing-angle thinning, no culling, tinted canopy over untinted trunk, gloss from `normalTex.a`); a SimplePBR prop
with `GLOW_ENABLED 1` and `cAlphaRef 0.5`, e.g. `packages\moderate_3rdparty06_01\...\fences\chain_fence_02.prp`
(cutout at 0.3, emissive `diffuse.rgb * cEmissiveColor * normalTex.b`, albedo × `1 - Glow.a`).

## C. Corrections

| # | older claim | newer claim | evidence that decided | dates |
|---|---|---|---|---|
| 1 | `RO-PLACEMENT`: night glow blocked by "cDayNight/cTimeOfDay not recovered" | the viewer uploads both (`Dx12Viewer.Props.cs:910-911`, `ShippedPlants.cs:497-498`; neutral day identity + session time 0.484375); real blockers are the define + map, `cNightGlowBrightness`, per-instance state (M4) | viewer source lines | RO line → 2026-11-10 |
| 2 | §4.5 table: SimplePBR metallic = `cModelMetallicTex.r` (read as source fact) | no shipped source contains the branch (`model_common.fxh:618` `Metallic = 0`); only the compiled variant does (`03_psProp.asm:361`) | bytecode dump §5.5a | 2026-11-07 → 2026-11-07 (§4.5a) |
| 3 | ENGINE-PROP-SHADING §9.1: trunk/leaf `ComputeWind` (`include/functions.fxh:728-762`) is the default plant wind path | DELIVERY-PROPS W1: `ComputeWind` is commented out in `functions_prop.fxh:221-228`; field wind is the only 1800 plant wind path | later audit cites a shipped line; the two cite different files — not reconciled, see §O 9 | 2026-11-07 → 2026-11-10 |
| 4 | AUDIT-PROPS: 650/653 distinct prop paths exist, 3 `rocks_coast` `.prp` missing; 285 clean / 16 failing | `.prp` → `.brp` stem fallback resolves the trio (`LinkageAudit.cs:120`); with empty grids counted valid: 299 / 2 before, all resolve after | AUDIT-PROPS tail + gate | undated → later |
| 5 | M8: `cGlossinessFactor` on `.prp` should be read ("cheap accuracy") | the model effects define `DISABLE_GLOSS_FACTOR` (`prop_simple_pbr.fx:23`, `model_pbr.fx:8`), so the shipped gloss ignores the factor | shader source §5.5 | 2026-11-10 vs 2026-11-07 — the earlier, source-cited claim is kept; M8 stays recorded as a reader gap only |
| 6 | 2026-11-06 status: prop textures uploaded with a viewer 2x2-box mip chain, shipped DDS mips unused | T1: shipped BC blocks uploaded with the file's own mips (`UploadRawDds:87-121`) | DELIVERY-PROPS T1 | 2026-11-06 → 2026-11-10 |
| 7 | 2026-11-07 plan: prop vertex 32 B → 60 B | measured upload stride 56 B (`Dx12Viewer.Props.cs:341-371`) | DELIVERY-PROPS §2 | 2026-11-07 → 2026-11-10 |
| 8 | omission wording "the merged cluster meshes (`_fusedprop`) … are not built" | no `_fusedprop` files exist; clusters are runtime atlases → "distance-cluster atlas not built" | `RdaConsole list … fused` → 0; `distance_cluster_atlas_packer.fx:30-33` | 2026-11-10 |
| 9 | (shading §13.3) prop PSOs both `CullNone` | still the recorded state; a later change is not evidenced in these sources | — | 2026-11-07 (kept as dated lead) |

## O. Open

| # | question | status / tried |
|---|---|---|
| 1 | which technique / state slot the engine binds per prop (`sbPlantAlpha` vs `sbPlant`, `PropForceAlpha` vs `PropDefault`) | OPEN. Choosing code in the prop draw path `FUN_141f07a90` / `FUN_141f08440` (`RD3D-RENDERERS.md` §"0x02 props") not decompiled; `FORCE_ALPHA_BLEND` implies `PropForceAlpha`, `CPropObject::m_ForceZPrePass` is named in the `sbPropEqual` comment; neither mapping proven |
| 2 | material key map passed whole to the effect loader or filtered against the `material` block | OPEN. `FUN_141e9b9b0(path, &defines, …)` at `renderer.c:503940`; `defines` construction not traced |
| 3 | `.rdm` `interpretation` 2 vs 6 on `C4b` | OPEN; both 4×8 UNORM, neither un-biased; exporter hint |
| 4 | producer of packed `isTree` (`0x40`) / `AdaptTerrainHeight` (`0x01`) in `data2.w`/`data3.x` | OPEN; unpack proven (`include/functions_prop.fxh:77-117`) |
| 5 | `effectsEnabled` (`input.TexCoord.z`) for props | INFERRED always 1 (`psProp` passes `1`; models: `EffectsEnabled(modelConstant)`, `include/model_common.fxh:174`) |
| 6 | `cGlowBrightness` value | OPEN; `cbPerFrame` field `include/constants.fxh:127`, writer not traced |
| 7 | `GetMaxGeometryGloss` uses `ddx/ddy` of the vertex normal (`include/model_common.fxh:536`) — resolution-dependent | reproduced verbatim; intent undocumented |
| 8 | `prop_terrain.fx` `PropForceAlpha` empty technique (`:845-847`) | OPEN |
| 9 | where `ComputeWind` lives and whether any shipped plant variant calls it (`include/functions.fxh:728-762` vs commented `functions_prop.fxh:221-228`) | OPEN — §C row 3 |
| 10 | `cNoiseTex2` texture path | UNKNOWN; not a `.prp`/`.cfg` key, not in ambient documents; `constants.fxh:312` names only the slot |
| 11 | `cWindDirection` for `moderate_3rdparty06_01` | NOT FOUND in `Moderate_01.xml` (full 111-line dump); ships in 7 of 116 documents, all session/FPP |
| 12 | `cNightGlowBrightness` producer | **HAVE** — `0x141e79570`: `+0x150 = pow([ambient+0xc28], 2.2)`, `+0x154 = pow([ambient+0xc2c], 2.2)`; the viewer's missing write is a viewer gap, not an unknown producer |
| 13 | `.rdm` skin block (`root+0x0C`) layout | UNKNOWN; `RdmMesh.Reporting.cs:80-87` records 1 record × 32 B → 15 × 84 B, no field map |
| 14 | per-key island reachability beyond the two bushes | not measured; needs the 301-island placement scan joined per key (`READER-PRP §8` item 5) |
| 15 | LSAO column height `[r15+0x28]` | UNKNOWN; `OcclusionProbeVolume.cs:98`; CoarseHeightMap stand-in printed |
| 16 | TMMU sort key / size fn | UNKNOWN; `0x141ceeaa0`, `0x141dba420` undecompiled (`RO-TMMU-ORDER`) |
| — | `_fusedprop` meshes, VAT payloads, light probes in `.rdm` | **not in files** (D): 0 `fused` hits; stride == descriptor sum on 21,450/21,450 and 0 `cVtxAnim*` over 3,405 `.prp` + 7,927 `.cfg`; probes are `.brp ProbeGrid` |

## R. Reproduce

```powershell
$game = "C:\Program Files (x86)\Steam\steamapps\common\Anno 1800"
$out  = "$env:TEMP\opencode\propre-src"
.\tools\RdaConsole\bin\x64\Release\net10.0\RdaConsole.exe extract $game "data/shaders/fx"      $out
.\tools\RdaConsole\bin\x64\Release\net10.0\RdaConsole.exe extract $game "data/shaders/include" $out
$env:ANNO_LOCK_WAIT = "180"
.\tools\annore\ghidra.ps1 --project ghproj_renderers ptrstr 1451fd340 9   # effect paths
.\tools\annore\ghidra.ps1 --project ghproj_renderers ptrstr 1451f17f0 9   # type names
Select-String -Path "$env:TEMP\opencode\annore\corpus\renderer.c" -Pattern "prop_simple_pbr__1451fd340"   # corpus line 503941
.\tools\ShaderAudit\bin\Debug\net10.0\ShaderAudit.exe $game --dump "data/shaders/cache/<hash>.fxo" "$env:TEMP\propeffect"
# delivery numbers (§14.0)
IslandViewer $game moderate_3rdparty06_01 --size 64x64 --screenshot frame.png
%LOCALAPPDATA%\IslandEditor\log\runs\<session>\events.jsonl   # 'props', 'placement', 'shipped', 'texture' lines
$prp = "$env:TEMP\opencode\prp-population\all"        # 3,405 flat .prp, from file.db
$ps  = "$env:TEMP\opencode\propsets.txt"              # RdaConsole read … /prop_sets/prop_sets.xml
$amb = "$env:TEMP\opencode\windprobe"                 # 116 ambient documents
tools\RdaConsole\bin\x64\Release\net10.0\RdaConsole.exe list $game fused --all
```

`.rdm` descriptor walk (§4.2, ~20 lines of Python): `u32(0x10)` → root, `u32(root+4)` → meta, `u32(meta+4)` →
formatIdentifiers (header at `off-8`: count, stride; `meta+0x04` = formatIdentifiers, `meta+0x0C` = vertex
buffer); each record's `+0` is a container offset whose `off-8` header gives descriptor count/stride; each
descriptor is `u32 semantic, u32 storage, u32 interpretation, u32 componentCount`.

## Z. Proposed ledger rows

| item | state | evidence | owner |
|---|---|---|---|
| `Prop/Type` → effect table (`0x1451fd340` / `0x1451f17f0`) | have | §3 | DS |
| Plant / SimplePBR / Terrain pixel formulas | have (source) | §6–§8 | VW |
| `cPropTintTex` bound (M5) | **HAVE** (2026-11-28) — fourth material SRV, `RO-PROP-TINT-UNBOUND` + intensity 0 for missing files | §14.1 | VW |
| second UV kept (R3) | **PARTIAL** (2026-11-29) — UV0 is preserved (first `T`), and the second `T` is stored as `RdmVertex.Uv1`/`HasUv1`; no shader samples UV1 yet, so the 157 meshes that need UV1 still use UV0 | §14.2 | VW |
| `.rdm` `meta` records 1…N (R4) | **HAVE** (2026-11-29) — `RdmMesh.cs:208-251` loops every record, merges same-format records (rebased indices/materials/bounds), reports and skips cross-format records | §14.2 | DS/VW |
| skin `W`/`I` decode (R2) | missing | §14.2 | DS |
| parallax / self-shadow / `cHeightMap` (M1, M2) | missing | §14.1 | VW |
| wind constants + `cNoiseTex2` (W1, M3) | **HAVE** (2026-11-29) — `cWindDirection`/`cWindStrength`/`cAccumulatedWind` are written from the ambient document + scene clock (`Dx12Viewer.ShippedPlants.cs:385`, `:952`), and `cNoiseTex2` is bound at global t7 (`WriteShippedGlobalTables` → `WaterPass.Noise01SrvSlot`) | §14.6 | DS/VW |
| night glow (M4) | missing | §14.1 | VW |
| `.rdp` particle reader (P2) | missing | §14.4 | DS |
| LSAO in `Prop.hlsl` (P1) | **PARTIAL** (2026-11-29) — the shipped plants path has the LSAO volume (`Dx12Viewer.OcclusionVolume.cs`, `cLSAOFactor`/`cLSAOMaximum`); the ported `Prop.hlsl` path still lacks the term | §14.4 | VW |
| TMMU eviction / downgrade (T3) | missing; blocked on `0x141ceeaa0`, `0x141dba420` | §14.5 | DS |
| prop technique selection (`FUN_141f07a90` / `FUN_141f08440`) | OPEN | §O 1 | DS |
| `PropGrid` read on 301/301 islands | have | §2.2 | DS |

## N. Not carried

| tokens | reason |
|---|---|
| `prop_plant.fx:578` (trunk untinted), `clip(a-r)`, `AirQuality*`, `PRPF_...0x01`, `\bkey\b`, `.a7minfo` | wording variants of facts carried in §5.1, §6, §13, §16.6 |
| `colony01*`, `rocks_coast_01/02/03`, `<part>.prp/.rdm/.bfg/.ifo` | wording variants of §2.2 (New World stems, the tombstoned trio, the `.cfg` object model) |
| `<cPropTintTex>`, `_fusedprop.rdm`, `_lod1.rdm`, `data/graphics/**/<stem>_N.dds` | wording variants of M5, V2, R1 (a `.cfg` naming `_lod1.rdm` directly gets no ladder), T1 |
| per-island rows of the AUDIT-PROPS §8 appendix | carried compactly in §A from the same table (source file stays at `anno1800/archive/testings/AUDIT-PROPS.md`) |


## A. Appendix — PropGrid per island (301, from AUDIT-PROPS §8; `island` files/instances)

`benchmark_island` 79/13,547; `campaign_colony01_atoll_01` 73/7,563; `campaign_colony01_burnt_island_01` 73/1,727; `campaign_colony01_la_isla_01` 87/15,946; `campaign_colony01_prologue` 134/25,961; `campaign_colony01_prologue_deco` 15/13,592; 
`campaign_colony01_prosperity_01` 110/12,990; `campaign_moderate_enemy01_01` 83/16,905; `campaign_moderate_player01_01` 94/17,954; `campaign_moderate_pyrphorians01` 46/1,279; `colony01_3rdparty04_01` 125/5,712; `colony01_3rdparty05_01` 101/3,986; 
`colony01_c_01` 119/161,484; `colony01_d_01` 37/996; `colony01_d_02` 33/846; `colony01_d_03` 20/702; `colony01_d_04` 40/635; `colony01_d_05` 28/979; 
`colony01_d_06` 11/237; `colony01_d_07` 21/254; `colony01_d_08` 4/111; `colony01_d_09` 23/156; `colony01_d_10` 23/371; `colony01_d_11` 13/260; 
`colony01_d_12` 35/767; `colony01_d_13` 30/499; `colony01_d_14` 27/263; `colony01_d_15` 27/365; `colony01_d_16` 13/114; `colony01_d_17` 12/49; 
`colony01_d_18` 24/157; `colony01_d_19` 32/328; `colony01_d_20` 22/152; `colony01_dggj_01` 28/979; `colony01_dggj_02` 4/23; `colony01_dggj_03` 0/0; 
`colony01_dggj_04` 55/670; `colony01_dggj_05` 0/0; `colony01_dggj_06` 23/156; `colony01_dggj_07` 0/0; `colony01_dggj_08` 33/846; `colony01_dggj_09` 2/24; 
`colony01_dggj_10` 35/773; `colony01_dggj_11` 6/7; `colony01_l_01` 89/29,713; `colony01_l_01_river_01` 91/29,951; `colony01_l_02` 85/32,424; `colony01_l_02_river_01` 87/33,683; 
`colony01_l_03` 93/24,204; `colony01_l_03_river_01` 93/24,789; `colony01_l_04` 125/37,871; `colony01_l_04_river_01` 126/38,218; `colony01_l_05` 86/20,694; `colony01_l_05_river_01` 91/20,220; 
`colony01_l_06` 101/28,366; `colony01_l_06_river_01` 99/27,958; `colony01_l_07` 98/20,485; `colony01_l_07_river_01` 98/20,098; `colony01_l_08` 94/24,032; `colony01_l_08_river_01` 95/24,136; 
`colony01_m_01` 81/12,296; `colony01_m_01_river_01` 82/12,573; `colony01_m_02` 91/13,586; `colony01_m_02_river_01` 92/13,227; `colony01_m_03` 86/21,742; `colony01_m_03_river_01` 90/21,207; 
`colony01_m_04` 98/22,002; `colony01_m_04_river_01` 99/22,650; `colony01_m_05` 87/15,866; `colony01_m_05_river_01` 88/16,039; `colony01_m_06` 87/17,767; `colony01_m_06_river_01` 90/17,915; 
`colony01_m_07` 102/14,571; `colony01_m_07_river_01` 105/15,105; `colony01_m_08` 100/16,162; `colony01_m_08_river_01` 95/15,914; `colony01_m_09` 124/12,406; `colony01_m_09_river_01` 96/12,118; 
`colony01_m_10` 98/14,652; `colony01_m_10_river_01` 98/14,164; `colony01_s_01` 58/3,284; `colony01_s_02` 69/4,446; `colony01_s_03` 61/3,658; `colony01_s_04` 55/7,705; 
`colony01_s_05` 85/4,845; `colony01_s_06` 85/7,825; `colony01_s_07` 77/3,374; `colony02_3rdparty10_01` 65/2,764; `colony02_d_01` 19/129; `colony02_d_02` 21/136; 
`colony02_d_03` 26/162; `colony02_d_04` 20/184; `colony02_d_05` 25/107; `colony02_d_06` 27/259; `colony02_d_07` 16/97; `colony02_d_08` 25/237; 
`colony02_d_09` 28/200; `colony02_d_10` 27/233; `colony02_l_01` 55/2,644; `colony02_l_03` 55/2,636; `colony02_l_05` 37/1,479; `colony02_l_06` 48/1,018; 
`colony02_m_02` 55/3,306; `colony02_m_04` 44/1,804; `colony02_m_05` 55/1,362; `colony02_m_09` 41/875; `colony02_s_01` 43/725; `colony02_s_02` 33/1,187; 
`colony02_s_03` 36/710; `colony02_s_05` 38/1,388; `colony02_settlement_01` 46/598; `colony02_storyisland_01` 80/659; `colony02_storyisland_02` 122/1,811; `colony02_storyisland_03` 25/67; 
`colony03_3rdparty09_01` 62/191; `colony03_a01_01` 42/1,975; `colony03_a01_02` 59/2,807; `colony03_a01_02_mp` 59/2,807; `colony03_a01_03` 44/2,390; `colony03_a01_04` 51/2,850; 
`colony03_a01_05` 41/822; `colony03_a01_06` 45/569; `colony03_a01_07` 37/626; `colony03_a01_08` 31/1,657; `colony03_a02_01` 13/181; `colony03_a02_02` 12/227; 
`colony03_a02_03` 12/170; `colony03_a02_04` 11/56; `colony03_a03_01` 33/239; `colony03_d_01` 3/5; `colony03_d_02` 0/0; `colony03_d_03` 3/6; 
`colony03_d_04` 0/0; `colony03_d_05` 1/1; `colony03_d_06` 0/0; `colony03_d_07` 0/0; `colony03_d_08` 4/6; `colony03_d_09` 0/0; 
`colony03_d_10` 0/0; `colony03_d_11` 0/0; `colony03_d_12` 0/0; `colony03_d_13` 3/3; `colony03_d_14` 0/0; `colony03_d_15` 0/0; 
`colony03_d_16` 4/6; `colony03_d_17` 3/10; `colony03_d_18` 55/121; `community_island` 89/19,727; `community_island_river_01` 84/19,024; `ggj_l_01` 226/26,022; 
`hub_island_01` 80/1,548; `hub_island_02` 62/596; `hub_island_03` 73/997; `moderate_3rdparty02_01` 96/2,242; `moderate_3rdparty03_01` 115/3,991; `moderate_3rdparty06_01` 99/1,848; 
`moderate_3rdparty07_01` 48/522; `moderate_3rdparty08_01` 115/1,471; `moderate_battlesite_01` 66/962; `moderate_battlesite_02` 47/907; `moderate_battlesite_03` 66/1,532; `moderate_c_01` 115/62,306; 
`moderate_d_01` 23/210; `moderate_d_02` 23/216; `moderate_d_03` 35/430; `moderate_d_04` 28/202; `moderate_d_05` 28/206; `moderate_d_06` 33/297; 
`moderate_d_07` 22/129; `moderate_d_08` 26/210; `moderate_d_09` 31/488; `moderate_d_10` 19/200; `moderate_d_11` 49/432; `moderate_d_12` 17/82; 
`moderate_d_13` 34/200; `moderate_d_14` 20/154; `moderate_d_15` 23/192; `moderate_dst_01` 6/235; `moderate_dst_02` 8/140; `moderate_dst_03` 9/154; 
`moderate_dst_04` 7/245; `moderate_dst_05` 20/423; `moderate_dst_06` 18/259; `moderate_dst_07` 9/240; `moderate_dst_08` 17/201; `moderate_dst_09` 43/380; 
`moderate_dst_10` 23/361; `moderate_dst_11` 16/71; `moderate_encounter_01` 58/1,702; `moderate_l_01` 71/17,213; `moderate_l_01_river_01` 76/16,851; `moderate_l_02` 92/18,487; 
`moderate_l_02_river_01` 91/17,737; `moderate_l_03` 66/14,798; `moderate_l_03_river_01` 72/14,228; `moderate_l_04` 58/17,353; `moderate_l_04_river_01` 66/17,294; `moderate_l_05` 79/21,553; 
`moderate_l_05_river_01` 81/21,448; `moderate_l_06` 64/18,193; `moderate_l_06_river_01` 67/17,980; `moderate_l_07` 82/21,614; `moderate_l_07_river_01` 82/20,950; `moderate_l_08` 68/21,945; 
`moderate_l_08_river_01` 70/21,318; `moderate_l_09` 70/17,407; `moderate_l_09_river_01` 70/16,661; `moderate_l_10` 73/21,626; `moderate_l_10_river_01` 76/19,995; `moderate_l_11` 89/22,525; 
`moderate_l_11_river_01` 91/21,508; `moderate_l_12` 82/17,605; `moderate_l_12_river_01` 83/17,514; `moderate_l_13` 68/17,112; `moderate_l_13_river_01` 76/16,660; `moderate_l_14` 72/17,400; 
`moderate_l_14_river_01` 81/16,668; `moderate_m_01` 80/11,692; `moderate_m_01_river_01` 74/11,434; `moderate_m_02` 62/9,092; `moderate_m_02_river_01` 67/9,165; `moderate_m_03` 68/10,885; 
`moderate_m_03_river_01` 70/10,675; `moderate_m_04` 74/11,637; `moderate_m_04_river_01` 73/11,447; `moderate_m_05` 68/12,349; `moderate_m_05_river_01` 73/12,336; `moderate_m_06` 67/13,147; 
`moderate_m_06_river_01` 69/12,801; `moderate_m_07` 78/11,294; `moderate_m_07_river_01` 83/10,816; `moderate_m_08` 81/11,308; `moderate_m_08_river_01` 76/11,156; `moderate_m_09` 95/11,145; 
`moderate_m_09_river_01` 74/10,773; `moderate_s_01` 62/2,692; `moderate_s_02` 65/3,181; `moderate_s_03` 67/3,969; `moderate_s_04` 67/2,627; `moderate_s_05` 56/1,618; 
`moderate_s_06` 73/3,022; `moderate_s_07` 64/2,365; `moderate_s_08` 60/1,279; `moderate_s_09` 71/2,262; `moderate_s_10` 58/3,784; `moderate_s_11` 66/2,749; 
`moderate_s_12` 59/1,645; `moderate_strandedsailor_01` 62/1,597; `scenario02_blocker_01` 0/0; `scenario02_d_01` 19/129; `scenario02_d_02` 21/145; `scenario02_d_03` 23/159; 
`scenario02_d_05` 25/103; `scenario02_d_06` 26/258; `scenario02_d_07` 16/95; `scenario02_d_08` 25/269; `scenario02_d_09` 26/238; `scenario02_d_10` 28/239; 
`scenario02_d_11` 27/169; `scenario02_l_01` 79/8,528; `scenario02_s_01` 45/2,796; `scenario02_s_02` 47/2,327; `scenario03_3rdparty04_01` 125/5,649; `scenario03_d_01` 37/996; 
`scenario03_d_01_aa` 37/976; `scenario03_d_02` 33/846; `scenario03_d_02_aa` 36/835; `scenario03_d_03` 20/702; `scenario03_d_04` 40/635; `scenario03_d_04_aa` 44/617; 
`scenario03_d_05` 28/979; `scenario03_d_07` 21/254; `scenario03_d_09` 23/156; `scenario03_d_10` 23/371; `scenario03_d_11` 13/260; `scenario03_d_12` 35/767; 
`scenario03_d_12_aa` 41/752; `scenario03_d_13` 30/499; `scenario03_d_14` 27/263; `scenario03_d_15` 27/365; `scenario03_d_16` 13/114; `scenario03_d_17` 12/49; 
`scenario03_d_17_aa` 19/59; `scenario03_d_18` 24/157; `scenario03_d_19` 32/328; `scenario03_d_20` 22/152; `scenario03_d_20_aa` 26/164; `scenario03_l_04` 96/33,950; 
`scenario03_m_01` 82/9,293; `scenario03_m_01_river_01` 84/12,449; `scenario03_s_01` 56/3,297; `scenario03_s_02` 70/4,160; `scenario03_s_03` 62/3,589; `scenario03_s_04` 54/7,646; 
`scenario03_storyisland_01` 67/828; `scenario03_storyisland_02` 50/872; `scenario03_storyisland_03` 58/3,039; `scenario03_storyisland_04` 61/3,345; `scenario03_storyisland_05` 55/7,037; `trader_island_01` 97/950; 
`trader_island_02` 66/666; 
