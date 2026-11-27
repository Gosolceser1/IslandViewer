# Material-set cross-reference — shipped data vs viewer code

Game: 1800        Topic: engine
Status: current
Last verified: 2026-11-11 (doc)
Supersedes: -        Superseded by: -

Date: 2026-11-11. Game: Anno 1800. This document compares, field by field and formula by
formula, **what the shipped data says** with **what the viewer's code does**, and names every
place the two differ.

It is not a summary of intentions. Every row cites the shipped file+line (or the shipped value
count) and the viewer file+line, and the "verified" rows were additionally checked against one
real run's log output.

## 0. Method and sample

| what | how | result |
|---|---|---|
| material-set population | `SequenceCore --find <game> "material_sets/"` | **20 shipped sets** |
| every material in every set | `SequenceCore --extract` each set, parsed independently of the viewer | **527 materials** |
| per-set field table | machine-generated | 20 rows, checked in as `docs/anno1800/engine/material-sets-2026-11-11.csv` |
| field/value agreement | one full run on `colony01_dggj_11` (its set is `south_america_01.xml`), log lines compared to the XML | see §3 |
| formula agreement | shipped shader source `reference/shaders/1800/data/shaders/` | see §4 |

Sample-size statement: every claim below about "the shipped sets" covers all **20 sets / 527
materials**, not `south_america_01` alone. Where a field occurs in only some sets, the count is
given.

Regenerating the table (no viewer involved, so it cannot inherit a viewer assumption):

```powershell
$seq = "src\IslandEditor.Sequence\bin\Release\net10.0\SequenceCore.exe"
$md  = "C:\Program Files (x86)\Steam\steamapps\common\Anno 1800"
& $seq --find "C:\Program Files (x86)\Steam\steamapps\common\Anno 1800" "material_sets/"
foreach ($path in <each archive path printed above>) {
    & $seq --extract $md $path "$env:TEMP\sets\$($path -replace '.*/','').fc"
}
```

The extracted `.fc` is already the decompressed FileDB text (it begins `<MaterialSet><ShaderType>`),
so it is parsed directly — `--doc-text`/`--doc-tree` are for `rd3d.data`-style documents and reject
these bytes with `FileDbFormatException: fin de fichier invalide`.

The viewer-side readers that were read in full:

- `src/IslandEditor.Sequence/IslandSceneLoader.cs:560-630` — set resolution, material blocks, the
  four texture slots.
- `src/IslandEditor.Viewer/Terrain/TerrainMaterialColors.MaterialSetParser.cs:15-45` — per-material
  `Repetition`, `AlphaSharpness`, `GritEnabled`, `GritDirection`, `GritSlopeThreshold`.
- `src/IslandEditor.Viewer/Terrain/TerrainMaterialColors.SlopeLayers.cs:118-156` — Grit/Cliff layers;
  `:22-66` — `CliffNormalTexture`.
- `src/IslandEditor.Viewer/Terrain/TerrainMaterialColors.cs:296-317` — `ShaderType`, header print.
- `src/IslandEditor.Viewer/Shaders/Terrain.hlsl` — the consumers.

## 1. Bottom line

**The reader layer is faithful.** Every field the viewer reads produces exactly the value the
shipped document carries, on all 527 materials (no `Repetition` missing, none zero; no
`AlphaSharpness` missing). The structural assumption the loader makes — "the terrain materials
are the ones with a `FileName`, the object entries are the ones without" — is *exactly* equivalent
to the shipped per-material `<Type>` field, with **0 mismatches in 527** (§2.3).

**Three places the viewer does not do what the shipped shader does.** Two are in the grit/cliff
coverage maths and are small but real; one is the mirrored-patch schedule. All three are listed
with evidence in §5. No other deviation was found in the material-set or terrain-surface path.

## 2. Field inventory and status

Status key: **MATCH** = read and used as the shipped shader/data uses it; **READ, UNUSED** = parsed
but nothing consumes it; **NOT IMPLEMENTED** = shipped non-empty data that draws nothing;
**N/A = 0** = the field exists in the schema but every shipped set sets it to 0/empty, so there is
nothing to render.

### 2.1 Set-header fields

| field | shipped (`data/config/engine/material_sets/*.xml`) | viewer reader | viewer consumer | status |
|---|---|---|---|---|
| `ShaderType` | `0` in 16 sets, `1` in `arctic_01`, `2` in the 3 `colony02` sets | `TerrainMaterialColors.cs:315-317` | `Terrain/TerrainVariant.cs` → effect choice | **MATCH** |
| `GritDiffuseTexture` | non-empty in **19/20** sets | `SlopeLayers.cs:120` | `Terrain.hlsl:780` `gritTex` | **MATCH** |
| `GritTiling` | e.g. `8.0` | `SlopeLayers.cs:121` | `Dx12Viewer.Terrain.cs:680` `_gritTilingRec = 1/Tiling` → `Terrain.hlsl:780` | **MATCH** |
| `GritAlphaSharpness` | e.g. `10.0` | `SlopeLayers.cs:122` | `Dx12Viewer.Terrain.cs:692` → `Terrain.hlsl:781` | **MATCH** |
| `GritSlope` | e.g. `0.1` | `SlopeLayers.cs:123` | `Terrain.hlsl:783` (`+ cGritSlope`) | **MATCH** |
| `CliffDiffuseTexture` | non-empty in 19/20 | `SlopeLayers.cs:120` | `Terrain.hlsl:740-741` (and `:765`) | **MATCH** |
| `CliffTiling` | e.g. `4.0` | `SlopeLayers.cs:121`, `:25` | `Dx12Viewer.Terrain.cs:1055` `_cliffTilingRec = 1/Tiling` → `Terrain.hlsl:738-739` | **MATCH** |
| `CliffAlphaSharpness` | e.g. `5.0` | `SlopeLayers.cs:122` | `Terrain.hlsl:765` | **MATCH** |
| `CliffSlope` | e.g. `0.2` | `SlopeLayers.cs:123` | `Terrain.hlsl:766` | **MATCH** |
| `CliffNormalTexture` | non-empty in **17/20** | `SlopeLayers.cs:24` | `Terrain.hlsl:742-743` `cliffNormalMap` | **MATCH** |
| `SlushDiffuseTexture` / `SlushNormalTexture` / `SlushHeightTexture` | **non-empty in 8/20** (`terra_01`, `terra_01_st`, `terra_01_old`, `terra_01_campaign_uncle`, `terra_01_reu_michael`, `terra_01_rolf_test`, `terra_01_johannes_test`, `a_test_rolf`) | none | none | **NOT IMPLEMENTED — and correctly so.** The shipped `BlendTerrainSlush` (`functions_terrain.fxh:488-539`) has **no call site anywhere in the 1800 shader tree**: the only hit for its name is its own definition. The constants (`cSlushTilingRec`/`cSlushAlphaSharpness`/`cSlushSlope`, `constants.fxh:158-160`), the coverage map (`cTerrainSlushTex`, `:280`) and the two textures (`:284-285`) are declared and the blend function is written, but `terrain.fx` never invokes it. Implementing it would be inventing a feature the engine does not render. |
| `SlushTiling` / `SlushAlphaSharpness` / `SlushSlope` | present in all sets | none | none | **NOT IMPLEMENTED** (same layer) |
| `SubSurfaceTexture` | non-empty in **3/20** (`arctic_01`, `arctic_01_test`, `p_test_01`) | `TerrainMaterialColors.SlopeLayers.cs` `LoadSubSurfaceLayer` (added 2026-11-11) | `prop_terrain.fx:548-559` / `terrain.fxh:1318` `AddArcticTerrainIceEffect` | **loads, not blended.** Measured on `arctic_01` (`colony03_a01_01`, 51,904,512 spec texels): **ice (spec.r) mean 0.008**, **snow (spec.g) mean 0.664** — the ice blend is a visual dead end. The live arctic gap is instead `GetArcticTerrainSubSurfaceScattering` (`functions_terrain.fxh:719-757`), and that one is **blocked**: it calls `GetShadowDelta` → `SampleCascadedShadowmapDelta` over `SHADOW_MAP_CASCADE_COUNT = 4` (`functions_shadow.fxh:9,350-374`), while the viewer has a single shadow map. Cascade selection needs the per-partition `SplitDistance`, which is listed as **open** in `ENGINE-SHADOW-CPU-PARTITIONS.md` §7. Substituting the single-cascade factor would mean inventing `sssThickness`, so it is not done. |
| `SubSurfaceTiling` / `SubSurfaceDistortion` / `SubSurfaceDepth` | present in all sets | none | same `prop_terrain.fx` ice effect (`:548-559`) | **NOT IMPLEMENTED** (same feature) |
| `VegetateDiffuseTexture` | non-empty in **3/20** (the 3 `colony02` sets) | `Dx12Viewer.ShippedTerrainDraw.cs:138-140` (shipped-effect path only) | that path only | **NOT IMPLEMENTED** in the default path |
| `CliffDisplacementEnabled` | present in **1/20** (`terra_01_johannes_test`), value `0` | none | none | **N/A = 0** |
| `Constraint` | present in **2/20** (test sets), all `0` | none | none | **N/A = 0** |

### 2.2 Per-material fields

| field | shipped (all 527 materials) | viewer reader | viewer consumer | status |
|---|---|---|---|---|
| `ID` | 527/527 | `IslandSceneLoader.cs:578`; `MaterialSetParser.cs:23` | `MaterialIDs2` lookup, `t19` table | **MATCH** |
| `FileName` | 449 set, 78 empty | `IslandSceneLoader.cs:583` | texture chain | **MATCH** |
| `ObjectFileName` | 72 set, 455 empty | `IslandSceneLoader.cs:584` | `ReportObjectFiles` (prints, draws nothing — correct: they are `.prp`) | **MATCH (reported, not drawn)** |
| `Repetition` | 527/527 present, **0 zero, 0 missing** | `MaterialSetParser.cs:28` | `Terrain.hlsl:582` `positionWS / params.x` | **MATCH** |
| `AlphaSharpness` | 527/527 present | `MaterialSetParser.cs:29` | `Terrain.hlsl:598`, `:701` `BlendSplat(..., sharpness)` | **MATCH** |
| `GritEnabled` | `1` in **26 materials across 10 sets** (`0` elsewhere) | `MaterialSetParser.cs:33-36` | the two splat loops, `Terrain.hlsl:599-602`, `:706-708` | **MATCH** |
| `GritDirection` | present in 515/527; absent in all 12 of `andre_wip` | `MaterialSetParser.cs:41` | `Terrain.hlsl:537` | **MATCH** (absence printed as NOT FOUND, never defaulted) |
| `GritSlopeThreshold` | same as above | `MaterialSetParser.cs:42` | `Terrain.hlsl:537` | **MATCH** |
| `GroundType` | empty in every shipped set that has it | `IslandSceneLoader.cs:585` | none | **READ, UNUSED** (no shipped value, so nothing lost) |
| `Type` | `0` × 449, `1` × 78 | none | none | **EQUIVALENT** — see §2.3 |

### 2.3 `<Type>` is redundant with the file slots — proven, 0 mismatches in 527

`<Type>` is not read. That is safe **for the shipped population**, and this is the check that
proves it rather than assumes it:

| combination | count |
|---|---|
| `Type=0`, `FileName` set, `ObjectFileName` empty | **449** |
| `Type=1`, `FileName` empty, `ObjectFileName` set | **72** |
| `Type=1`, `FileName` empty, `ObjectFileName` empty | **6** |
| `Type=0` without `FileName`, or `Type≠0` with `FileName` | **0** |

The viewer's test at `TerrainMaterialColors.cs:382` (`material.TerrainFile == null` → skip) is
therefore identical to the engine's `<Type> != 0` split over every material the game ships. If a
future set used `Type` for a third meaning this would stop being true, which is why the test is
recorded here rather than assumed.

## 3. Values checked against a real run, not just against the reader

Island `colony01_dggj_11` → `data/config/engine/material_sets/south_america_01.xml`. Left = the
shipped document (read independently with `SequenceCore --extract`, 11,407 B), right = what the
viewer printed at load.

| shipped value | viewer line |
|---|---|
| `ShaderType = 0` | `variant  ...  ShaderType 0 -> terrain` |
| 37 `<Material>` blocks | `material set  ...  37 material(s)` |
| 29 with `FileName` / 8 without | `material set  29 terrain layer(s); 8 object entr(y/ies) ... skipped` |
| `GritSlope 0.100000`, `CliffSlope 0.200000` | `grit  set header (runtime layers): GritSlope 0.100000  CliffSlope 0.200000` |
| `GritEnabled=1` on ids **12** and **25** | `grit  per-material: 2/37 material(s) ... ids 12, 25` |
| id 12: `GritDirection 1`, `GritSlopeThreshold 0.2` | `grit  material 12: GritDirection 1  GritSlopeThreshold 0.2` |
| `CliffDiffuseTexture t_mountain_01_diff.png`, `CliffTiling 4`, `CliffAlphaSharpness 5`, `CliffSlope 0.2` | `Cliff layer ... t_mountain_01_diff_0.dds  512x512  tiling 4  sharpness 5  slope 0.2` |
| `CliffNormalTexture t_mountain_01_norm.png`, `CliffTiling 4` | `CliffN layer ... t_mountain_01_norm_0.dds  512x512 BC1  tiling 4` |
| 29 materials each naming 4 texture slots | `albedo  29/29 material diffuse(s) decoded; 29 have Repetition/AlphaSharpness` |

9 of 9 checked values agree exactly. The `<stem>_0.dds` resolution rule
(`SlopeLayers.cs:128-129`, `IslandSceneLoader.cs:621-626`) is what turns `..._diff.png` into
`..._diff_0.dds`, and both files resolve.

## 4. Formula cross-reference (shipped shader vs `Terrain.hlsl`)

The registry entry is the ground truth here — these are the shipped sources, not a reconstruction.

| # | quantity | shipped | viewer | verdict |
|---|---|---|---|---|
| 1 | material alpha unpack (5-bit) | `functions_terrain_internal.fxh:80-86` — `/31.0` per 5-bit field | `Terrain.hlsl:435-440` — `/31.0f` per 5-bit field | **MATCH** |
| 2 | material ID unpack | `functions_terrain_internal.fxh:62-68` — shifts `0,5,10,15,20,25`, mask `31` | `Terrain.hlsl:428-434` same shifts/mask | **MATCH** |
| 3 | coverage from 2×2 texels | `functions_terrain_internal.fxh:147-168` — bilinear over 4 texels × 6 slots | `Terrain.hlsl:445-465` same | **MATCH** |
| 4 | splat alpha | `functions_terrain.fxh:25-32` `saturate(sharpness*(saturate(a)-1) + (sharpness+1)*coverage)` | `Terrain.hlsl:342-345` character-identical | **MATCH** |
| 5 | per-material UV scale | `terrain_baking.fx:302,317` `texCoord = PositionWS / repetition`, `.y` negated | `Terrain.hlsl:582-583` `positionWS / params.x`, `texCoord.y = -texCoord.y` | **MATCH** |
| 6 | per-material grit mask | `functions_terrain_internal.fxh:183-190` `pow(saturate(1 - saturate(abs(gritDirection - N.y)) + slopeThreshold), 16)` | `Terrain.hlsl:537` identical | **MATCH** |
| 7 | grit/splat draw order | `0x141de6f59` (`GritEnabled==0` loop) then `0x141de70be` (`==1` loop) | `TerrainMaterialColors.cs:479-483,539` `_orderNoGrit.Concat(_orderGrit)` | **MATCH** |
| 8 | triplanar weights (material splat) | `functions_terrain.fxh:37-51` `w = abs(N)`, `AbsPow(w, 16*alphas)`, `w /= sum` | `Terrain.hlsl:358-364` same, plus a zero-sum guard (shipped would divide by zero; viewer returns the Y axis) | **MATCH** (guard is a viewer-safety deviation, cannot fire on shipped data) |
| 9 | grit albedo projection | terrain effect takes the `#else` branch of `functions_terrain.fxh:410-439` → **XZ only**, because `TRI_PLANAR_TERRAIN_GRIT` is defined **only** by `prop_terrain.fx:9`, never by `terrain.fx`/`terrain_arctic.fx`/`terrain_africa.fx` | `Terrain.hlsl:780` samples `world.xz` only | **MATCH** — the viewer's single projection is the correct one for terrain; triplanar grit is a **prop** feature |
| 10 | near-camera detail texture | `terrain.fxh:33` `// #define DETAIL_TEXTURE_ENABLED` — **commented out** | not implemented | **MATCH** — correctly absent |
| 11 | cliff albedo on terrain | `terrain.fxh:1264` passes `sampleCliff = false`; `:1161` albedo lerp is commented out | `Terrain.hlsl:772` blends the **normal** only | **MATCH** |
| 12 | cliff dual-planar tilt factor | `terrain.fxh:1125-1127` `lerpFactor = saturate(lerp(0.5, abs(normalize(vN.xz).y), 4))` ≡ `saturate(4c-1.5)` | `Terrain.hlsl:744-748` `c = abs(N.z)/length(N.xz)`, `l = saturate(4c-1.5)` | **MATCH** |
| 13 | cliff dual-planar sample UVs | `terrain.fxh:1104-1107` `(-PositionWS.y, PositionWS.z) * cCliffTilingRec` | `Terrain.hlsl:738-739` `(-world.y, world.z) * cliffTilingRec` | **MATCH** |
| 14 | cliff slope gate | `terrain.fxh:1151-1156` uses **`input.NormalWS.y`** (the vertex normal) | `Terrain.hlsl:766` uses `geometryNormal.y` (the vertex normal) | **MATCH** |
| 15 | **grit slope gate** | `functions_terrain.fxh:452,467` uses **`normalWS.y`**, and at `:1264` that argument is the *perturbed* normal set at `:1228` | `Terrain.hlsl:783` uses `geometryNormal.y` — the *unperturbed* normal | **DEVIATES** — see §5.1 |
| 16 | **cliff dual-planar weight normalisation** | `terrain.fxh:1133-1135` `w /= (w.x + w.y)` — convex | `Terrain.hlsl:751-756` `w /= length(w)` — L2 | **DEVIATES** — see §5.2 |
| 17 | arctic spec-on-grit | `terrain.fxh:1268` `AdjustArcticTerrainSpecOnGrit`; `functions_terrain.fxh:662-667` | `Terrain.hlsl:786-795`, incl. shipped gloss pair `0.75/0.8` | **MATCH** |
| 18 | tundra inverts the cliff gate | `terrain.fxh:1259-1262` `invertCliff = true` under `ENABLE_TUNDRA_SHADING` | no inversion anywhere | **MATCH as far as the source shows** — `ENABLE_TUNDRA_SHADING` is defined by **no** shipped terrain source (`terrain.fx`, `terrain_arctic.fx` only defines `ENABLE_ARCTIC_SHADING:3`, `terrain_africa.fx`) and appears in no recorded define table (`TERRAIN-DEFINES-RE.md`, `SHADER-DEFINE-TABLE.md`). If the compiled `terrain_arctic` effect sets it, this row becomes a deviation — see §7. |

## 5. The deviations

### 5.1 The grit flatness gate reads the wrong normal (REAL, fixed 2026-11-11)

Shipped: `functions_terrain.fxh:467` computes the gate from `normalWS.y`, and `normalWS` there is
the function's 4th parameter, which `terrain.fxh:1264` fills with the variable set at
`terrain.fxh:1228`:

```
1228:  normalWS = normalize(MUL(normalTS, tangentMtx));   // baked normal array + bump, world space
1264:  float2 gritCoverage = BlendTerrainGrit(albedo.rgb, gloss, nonMirroredPosWS, normalWS, ...);
 467:  float normalFactor = pow(saturate(normalY + cGritSlope), 16);   // normalY = normalWS.y
```

Viewer: `Terrain.hlsl:783` uses `geometryNormal.y`, and `geometryNormal` is the
`ComposeTerrainMaterials` parameter (`Terrain.hlsl:624`, passed at `:1004` and `:1186`) — the
interpolated vertex normal after the global-normal blend, i.e. **before** the material normal maps
are applied.

So the shipped grit layer's flatness gate is evaluated against the surface *including its material
normal detail*; the viewer evaluates it against the smooth surface. Because the gate is
`pow(saturate(N.y + slope), 16)`, a change in `N.y` of a few percent near the threshold moves the
grit coverage a lot. The cliff gate (row 14) is **not** affected: the shipped cliff block
explicitly uses `input.NormalWS.y` (`:1151`), which is what the viewer passes.

**Fixed 2026-11-11.** `Terrain.hlsl:783` now uses `materialNormal.y`. Measured on
`colony01_dggj_11`, 1280×720, `--distance 30 --pitch 25 --yaw 20 --target 72,2,60 --scene-time 1000
--no-props`: **7,746 / 230,400 sampled pixels change (3.36 %), max channel delta 354/765,
mean 1.18**, and every changed pixel lies in the terrain band (y 90–532 of 720) — sky and
foreground untouched. The change is real and confined to the grit layer.

### 5.2 The cliff dual-planar weights are normalised by the wrong norm (REAL, small)

```
terrain.fxh:1131-1135            Terrain.hlsl:749-756
w = AbsPow(w, 16 * float2(...));   weightX = pow(abs(1-l), 16*aX);
weightSum = w.x + w.y;             weightZ = pow(abs(l),   16*aZ);
w /= weightSum;   // convex        weightLength = sqrt(wx*wx + wz*wz);
                                   weightX /= weightLength; weightZ /= weightLength;
```

The shipped pair is a convex combination (sums to 1); the viewer's is an L2-normalised pair (norm
1, sums to up to √2). For the **normal** this cancels inside `normalize(cliffNormalX*wx +
cliffNormalZ*wz)`, so the cliff normal blend is unaffected. For the **coverage**
(`Terrain.hlsl:765` `BlendSplat(cliffAlphaX.a*wx + cliffAlphaZ.a*wz, ...)`) it does not: with both
diffuse alphas equal, the viewer's coverage is up to 1.41× the shipped value on a 45° border.

**Fixed 2026-11-11.** `Terrain.hlsl:751-761` now divides by `weightX + weightZ`, the shipped
expression. Measured on the same fixed frame: **1 / 230,400 sampled pixels change, max 7/765** —
i.e. the difference only exists in the narrow slope band where both weights are comparable, exactly
as the algebra predicts. Kept because it is now term-for-term the shipped formula at zero visual
cost.

### 5.3 Mirrored terrain patches are not implemented (documented, opt-in path only)

`Dx12Viewer.ShippedTerrainDraw.cs:390-392` fills `cTrnChunkOffsetFlip` with `(0,0,1,1)` and says
"the viewer has no mirrored patches". For non-mirrored chunks that is exactly right
(`ApplyIslandMirroring`, `terrain.fxh:158-180`, returns the position unchanged). If a shipped chunk
carries non-zero mirror bytes at chunk `+0x08/+0x09`, its geometry would be placed unmirrored.
This is in the **opt-in** shipped-effect path (`ISLAND_SHIPPED_TERRAIN=1`), not the default
renderer, and it is not quantified here — the mirror-byte population was not counted (§7).

## 6. Documentation corrections

`docs/anno1800/engine/ENGINE-TERRAIN-PARITY-BAKE.md:40` says the cliff-normal block is gated on
"`ENABLE_DUAL_PLANAR_CLIFF_NORMALMAP` is not defined by `terrain.fx`". `terrain.fx` does not define
it, but it includes `../include/terrain.fxh` at `terrain.fx:49`, and that header defines it
**unconditionally** at `terrain.fxh:63`. So every terrain permutation compiles the block, which is
what the viewer's runtime message has always said. The conclusion in that document (the viewer ports
it) is right; the reason given was wrong and is corrected in place.

## 7. Not verified / open

1. **`ENABLE_TUNDRA_SHADING` in the compiled `terrain_arctic` effect.** The source of all three
   terrain effects does not define it, and it is absent from the recorded define tables. Settling
   it needs the effect's `GlobalDefines` for `terrain_arctic` — the same route that produced
   `TERRAIN_BAKED_TEX_SIZE = 512`. If it is set, the arctic cliff gate inverts
   (`terrain.fxh:1259-1262`) and row 18 of §4 becomes a deviation.
2. **The mirror-byte population.** How many shipped chunks carry non-zero `+0x08/+0x09` is not
   counted here, so the size of §5.3 is unknown.
3. **Slush.** 8/20 sets ship `SlushDiffuseTexture` and `rd3d.data` ships a `SlushMap`, but no part
   of the shipped shader source read for this document consumes them (the `Slush*` slots appear in
   the schema only). Whether the engine has a slush renderer was not investigated; the viewer
   renders none.
4. **`cCliffTilingRec = 1/CliffTiling` and `cGritTilingRec = 1/GritTiling`** are consistent with the
   `Rec` naming and with how the shader multiplies, but the writer in the exe that computes them
   was not read; they are **INFERRED**, not proven.
5. §5.1 and §5.2 were **source-level** deviations; both are now fixed and measured against a fixed
   frame (§5.1: 3.36 % of the frame, terrain band only; §5.2: 1 pixel).
