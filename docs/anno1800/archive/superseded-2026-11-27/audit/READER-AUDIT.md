# Reader audit — the viewer's data readers vs the decompiled engine

Game: 1800        Topic: audit
Status: current
Last verified: 2026-11-07 (mtime)
Supersedes: -        Superseded by: -

Scope: the six readers named in the task. For each: **what is proven** (address + the line that
proves it), **what is assumed**, and **the exact fix**. Ordered by risk, silent mis-parse first.

Method: corpus grep first (`annore\corpus\range_144280000_1442a0000.c`, `renderer.c`,
`named.c`), then PyGhidra (`ghproj_stream`, disposable) for what the corpus does not contain.
Every byte-level claim was re-measured on the 730 `.rdm` files extracted under
`%TEMP%\opencode\app-build3\workspace\rda-resources\68944D96…\` (props, units, vehicles, flags,
ships) and on the shipped config XML in `%TEMP%\opencode\annore\`.

Nothing in `src\` was modified.

**Line numbers** are from the snapshot this audit read. `src\IslandEditor.Viewer` was being edited by
other sessions while the audit ran, so `Terrain.cs`, `AmbientSettings.cs`, `EngineQualitySettings.cs`,
`Dx12Viewer.cs` and `PropModels.cs` were re-read and re-numbered at the end; the quoted expression
next to each number is the stable anchor if they drift again.

---

## 0. Risk table

| # | reader | file:line | defect | class | reachable today? |
|---|---|---|---|---|---|
| 1 | `.prp` | `PropDescriptor.cs:113,115,116` | `cAlphaRef`, `GLOW_ENABLED`, `cEmissiveColor` are not engine keys — absent from the whole image; the viewer now prints a `RenderOmission` for each and uses the engine's `ALPHA_REF 0.3` for `SimplePBR` | invented key | **yes**, drives the cutout on non-`SimplePBR` families |
| 2 | terrain map | `TerrainMaterialColors.cs:438` | material map assumed to span the whole island grid; engine indexes in terrain-texel space | assumed mapping | yes |
| 3 | `.rdm` | `RdmMesh.cs:579` | packed-vector decode `2b/255-1` is not traced to any instruction (reported once as a `RenderOmission`) | typed-in constant | yes |
| 4 | `.rdm` | `RdmMesh.cs:479-485` | binding by semantic id ignores `interpretation@+8`; engine selects the converter on it | latent | no |
| 5 | `.rdm` | `RdmMesh.cs:526` | unknown storage gives `Vector3.Zero`; rejected only by the stride check, with a misleading message | wrong diagnostic | no |
| 6 | `.rdm` | `RdmMesh.cs:238` vs `:431` | meta stride guard `0x2C`, reads to `0x30` | latent OOB | no (stride 92) |
| 7 | lighting | `AmbientSettings.cs:63-74` | area crossfade (`+0x88`/`+0x8c`) not implemented, not reported | unreported omission | static render only |
| 8 | quality | `EngineQualitySettings.cs:69` | `CompiledDefaultLodDistances` declared, never used; comment claims a fallback | dead code | no |
| 9 | quality | `EngineQualitySettings.cs:398`, `Terrain.cs:539` | tier order typed in; `"UltraHigh"` is the fallback when `engine.ini` names no tier | typed-in game value | only if `QualitySetting` is absent |
| 10 | `.rdm` | `RdmMesh.cs:629` | model-name hop is a heuristic (engine reads 1 byte here) | name only | yes, harmless |
| 11 | `.prp` | `PropModels.cs:145-160` | prefers `<stem>.prp` over the declared file; engine queues both | policy, documented | yes |
| 12 | tint | `SoftwareRasterizer.cs:237` | per-channel YCC decode collapsed to one scalar `gain = 2*max(...)` applied to r,g,b; the GPU path is per-channel | approximation | yes (software rasteriser only) |

Rows 1–3 are the output-affecting defects. Rows 1 and 3 are now named in a `RenderOmission` on
every run (the invented `.prp` keys; the inferred packed-normal divisor); row 2 — the material-map
mapping — is not yet reported. Rows 4–6 are latent — not reachable on the 730 shipped meshes, but
they will mis-parse the first modded or character mesh that hits them. Rows 7–12 are
provenance/labelling defects: they do not change pixels today, but they are exactly the "plausible
value with no address" the AGENTS rules forbid.

---

## 1. `RdmMesh.cs` — the `.rdm` reader

Engine reference: `FUN_144287560` @ `0x144287560` (entry `FUN_144287460`), plus the four helpers
that actually consume the fields. The block walk the viewer implements is correct; the defects are
all in *validation* and *decode*, not in field order.

### 1.1 Proven (do not re-derive)

| viewer line | claim | proof |
|---|---|---|
| `RdmMesh.cs:70-72` | root at `+0x10`, count `+0x14`, stride `+0x18` | `0x144287560`, corpus `range_144280000_1442a0000.c:5529-5536` (`puVar4 = *param_2; uStack_e8 = puVar4[2]`), writer `0x144288360` (ENGINE-STREAMING.md:344-358) |
| `:79` | `meta = root+0x04` | `0x144287560:5592-5603` — the loop reads the block at `uStack_130._4_4_` (= root+0x04) and calls `FUN_144288e80` per element |
| `:87-92` | meta `+0x00` modelName, `+0x04` vertIds, `+0x08` indexFormat, `+0x0C` vertex, `+0x10` index, `+0x14` meshInfo | `FUN_144286700` @ `0x144286700` reads `param_3[3]`→`meta+0x44` vertexCount (`:4877-4887`), `param_3[4]`→`meta+0x48` indexCount (`:4888-4898`), `param_3[0]` (`:4904`), `param_3[1]` (`:4940`), `param_3[2]` (`:4976`), `param_3[5]` (`:5007`). The writer `FUN_144286be0` @ `0x144286be0:5141,5164,5182` writes the same six in the same order |
| `:94-96` | `count` at `payload-8`, `stride` at `payload-4` | `FUN_144284610` @ `0x144284610:3160-3163`; every block read in `0x144287560` does this |
| `:108-124` | descriptor list = `u32(vertIds payload)` → `(count,stride)` container of 16-byte records; `stride = Σ size(type)·count` | `FUN_144289e70` @ `0x144289e70:7423-7463` takes `record+0x00` as the container offset, reads its count/stride, copies `count × 0x10` bytes into `meta+0x20`; `FUN_1423a4200` @ `0x1423a4200:28` computes `sizeTable[rec+4] * rec+0xC` |
| `:199` | descriptor = `semantic@+0`, `type@+4`, `interpretation@+8`, `count@+0xC` | type/count: `0x1423a4200:28` and `0x1423a4140:69`; semantic: `FUN_1423a4330` @ `0x1423a4330:47` (`if (*piVar6 == iStack_50)`) matches `param_5[0]` (= file `+0x00`) against the shader's declaration. Measured on all 730 files: semantics are `0,1,2,3,4,…` in order |
| `:352-362` | `3→2 B, 5→4 B, 6→2 B, 7→4 B` | size table `DAT_1454daf50` = `[1,1,2,2,4,4,2,4,8,4]` for ids 0…9 (hex dump, `0x1454daf50`). Ids 3/5/6/7 give 2/4/2/4 |
| `:126` | `indexFormat payload` first `u32` = element type | `FUN_144286700:4994-5003` copies a 20-byte record and stores its **first dword** at `meta+0x40`; writer `0x144286be0:5179` writes `meta+0x40` as that record's first dword |
| `:142-143` | meshInfo `start@+0`, `count@+4`, `material@+8` | `FUN_144286700:5037-5055` copies three dwords per `0xC` element into `meta+0x60`; `rd3d::CLowPolyData::Add` @ `0x141cd9050` reads that vector at `meta+0x60` (corpus `renderer.c:132872`) |
| `:184-185` | boundsMin `meta+0x1C`, boundsMax `meta+0x28` | `FUN_14239bd60` @ `0x14239bd60:123-156`: mins of `meta+0x7C/+0x80/+0x84` and maxes of `meta+0x88/+0x8C/+0x90`, which `FUN_144286700:4899-4903` maps from record `+0x1C..+0x30` |
| `:306-322` | format name byte counts (`N4b` for `type 5, count 1`) | byte check: `tree_city_cypress_01_lod0` descriptor `[1,5,6,1]` ↔ `.prp` `N4b`; `[5,5,2,1]` ↔ `C4b` |

Empirical coverage (730 files): version `1` 730/730; root stride 48 (508) / 52 (222); meta stride
92 (730); elementType 3 (730); descriptor types `{5,6,7}`; interpretations `{0,2,4,6}`; meshInfo
`(1,28)` 708, `(2,28)` 22. **Every storage type the viewer implements covers every shipped mesh.**

### 1.2 Assumed / defective

```
RdmMesh.cs:479-485 — "storage != F32 means packed bytes, decoded 2b/255-1" — the interpretation field (descriptor+0x08) is read into Descriptor and never used. Engine: FUN_14239c860 @ 0x14239c860 selects the per-component converter from `*(int*)(param_1+0x24)` = interpretation (corpus `out_cvt2.c:96-118`: cases 1/2/4/5 → `LAB_1423adfd0`, case 6 → `FUN_1423adfe0`), i.e. interp 6 is the only packed path.
```
Measured: 717 meshes have normal `(type 5, interp 6)`, 4 have `(type 7, interp 0)`. So the shortcut
is right *today*, and wrong the first time a normal is stored as `type 5, interp 2` (the colour
interpretation, which occurs on 129 meshes for the `C4b` channels).

**Fix**: gate the packed decode on `Interpretation == 6` and error (or leave the normal unset +
`RenderOmission`) for any other non-F32 interpretation.

```
RdmMesh.cs:579 — `2f/255f - 1f` — UNKNOWN. No instruction in the .rdm path was found that contains this constant. The only packed-vector decoder recovered is FUN_1423adfe0 = 2x/127 - 1 with the divisor 127.0f at 0x14550de04 (`DIVSS XMM0,[0x14550de04]` @ 0x1423adfd0/0x1423adfe0; inverse FUN_1423ae020 = (x*0.5+0.5)*127, 0x14550d700 = 0.5f), and that belongs to the LowPolyData converter (0x141cd9050), not to the prop draw.
```
Measured against geometry (204-vertex cypress, area-weighted face normals, 546 indices): mean
`dot(vertexN, faceN)` = **0.876** for `2b/255-1` and `(b-128)/127`, **0.639** for `2b/127-1`. The
data therefore supports /255 and rejects /127, but cannot separate `2b/255-1` from `b/127-1`
(max component difference 0.008). The .rdm prop vertex shader that would settle it is not located
(no `.fx`/`.fxh` sources are extracted under `data\`).

The value is kept and `ReadNormal` prints one `RenderOmission` per process naming the inference
("mean dot(vertexN, faceN) 0.876, vs 0.639 for 2*b/127-1; no address"). The remaining work is to
locate the prop vertex shader's UNORM decode and cite `file:line`, or to find the constant.

```
RdmMesh.cs:526 — `_ => Vector3.Zero` / `Vector2.Zero` — the engine's size table covers ids 0..9 (`0x1454daf50`); the viewer implements only 3,5,6,7. Because ComponentBytes() returns 0 for an unknown id, the declared-stride check rejects such a mesh — so the zero branches are not reachable — but the diagnostic is "descriptor stride 0 does not match vertex block stride N", which names the wrong problem.
```
**Fix**: make `ComponentBytes` return -1 for an unknown id and reject with
`error = $"unsupported storage {storage}"` before the stride comparison; never return a zero vector.

```
RdmMesh.cs:238 — `metaStride < 0x2C` — the guard, but :431 reads meta+0x28..0x30, i.e. the record must be ≥ 0x34. A 0x2C-stride meta would read 8 bytes past the record (inside the file, so Fits() does not catch it).
```
**Fix**: `metaStride < 0x34`.

```
RdmMesh.cs:629 — model-name hop (`count == 1 && stride != 1` → follow `u32(payload)`) — engine: FUN_144284850 @ 0x144284850:3316-3329 copies `count` elements of **1 byte** with `stride` advance, so for the shipped `(count 1, stride 28)` block the engine's ModelName is a single garbage byte. The hop recovers the intended string (`0x1AB → 0x1CF`, `count 25, stride 1`). Harmless (name only) but it is a heuristic, not engine behaviour.
```
**Fix**: label it as inferred in the comment. No behavioural change.

---

## 2. `PropDescriptor.cs` — the `.prp` tokeniser

Engine reference: `FUN_141f05280` @ `0x141f05280` (root fields) and `FUN_141ca9ff0` @ `0x141ca9ff0`
(per-material keys, corpus `renderer.c:101851`).

### 2.1 Proven

| viewer line | claim | proof |
|---|---|---|
| `:30-31` | root element `Prop`, children by name | shipped `cypress_tree_01.prp` starts `<Prop><Type>…`; `0x141f05280` reads `VertexFormat`/`MeshFileName` from that node |
| `:32` | `MeshFileName` | `renderer.c:502739` — `FUN_140077c70(param_2,"MeshFileName",param_1+0x48)` |
| `:75` | `VertexFormat` | `renderer.c:502738` — `FUN_140077b40(param_2,"VertexFormat",param_1+0x238)` |
| `:59-69` | `Colors/Count/Color<i>.r/g/b` | `renderer.c:502896` (`FUN_14008c250(param_2,"Colors",0)`), `:502899` (`"Count"`), and the `Color%d.r/g/b` stores at `+i*0x10` (PROP-MODELS.md:162-165) |
| `:74` | `Type` | `0x141f05280` stores it as an index at `param_1+0x18` from a 9-entry name table (PROP-MODELS.md:167) |
| `:48-50` | `cPropDiffuseTex`, `cModelDiffTex`, `cPropNormalTex`, `cModelNormalTex`, `cModelMetallicTex` | all five literals exist in the image (file offsets `0x51EBF48`, `0x51E9B98`, `0x52097D0`, `0x51EBEE0`, `0x51EBF00`); `cModelMetallicTex` is referenced by name from `FUN_141e60ef0`, `FUN_141cd5930`, `0x141cd5b20`, `0x141cd5d10` (ghidra `xref`), and `cModelNormalTex`/`cPropNormalTex` appear as call literals at `renderer.c:129459,129554,129637` and `:397978` |
| `:53` | `DOUBLE_SIDED` | referenced by `rd3d::CLowPolyData::Add` @ `0x141cda081` (corpus `renderer.c:132562`) |
| `:147-189` | the `</>`-terminated grammar | every shipped `.prp` closes every element with a bare `</>` (PROP-MODELS.md:73-83); `XDocument` rejects it |

### 2.2 Assumed / defective

```
PropDescriptor.cs:113 — `cAlphaRef` — UNKNOWN key. Scan: all 430,808,600 bytes of Anno1800.exe searched for the exact ASCII bytes `cAlphaRef` and for the UTF-16LE encoding → 0 hits; `AlphaRef` → 1 hit (file offset 0x51EA646) inside `DetailAlphaRef`, a different feature.
PropDescriptor.cs:115 — `GLOW_ENABLED` — same scan → 0 hits (ASCII and UTF-16LE); `GLOW` only occurs inside `PHOENIX_BEGIN_EFFECT_GLOW`.
PropDescriptor.cs:116 — `cEmissiveColor` — same scan → 0 hits; `Emissive` → 0 hits.
```
The fields **are** in the shipped data (`cypress_tree_01.prp` has `<cAlphaRef>0.738000</>`), so the
file is real — but no engine path looks them up, and the engine does look keys up by literal
(`0x141ca9ff0` builds each name with `FUN_14004f950(…, "cOpacity")`, `"DIFFUSE_ENABLED"`,
`"HEIGHT_MAP_ENABLED"`, `"USE_DISPLACEMENT_MAPPING"`, `"ALPHA_BLEND_ENABLED"` — `renderer.c:101861-101918`).

The viewer now reports each key once (`PropDescriptor.ReportOnce`, a `RenderOmission` naming the
full-image scan and the value used). The cutout threshold is the engine's own `ALPHA_REF 0.3`
(`include/model_materials.fxh:39`) for `SimplePBR` and the authored `cAlphaRef` for the other
families (`Dx12Viewer.cs:3095`); `GLOW_ENABLED` / `cEmissiveColor` are parsed and not read by any
pass (`Dx12Viewer.cs:962-963` reports the missing specular/emissive term). What is still open is
the reader: the engine's own cutout key is `ALPHA_BLEND_ENABLED` / alpha-to-coverage
(`0x141ca9ff0:101900-101930`).

```
PropDescriptor.cs:179-186 — the tokeniser decides "leaf" by testing for `</>` at the next `<`. A malformed or differently-closed document silently produces a shifted tree (the engine would fail the read). Values containing `<` are truncated at :175.
```
**Fix**: none required for shipped data; add a depth check (`stack.Count != 1` at EOF → error) so a
truncated file is reported instead of half-parsed.

```
PropModels.cs:145-160 — prefers `<stem>.prp` over the declared file — not engine behaviour: 0x141e91ed0 queues the .prp and the .brp as two jobs of different type at the same priority (ENGINE-STREAMING.md:479-484), so the engine has no preference.
```
This is a deliberate, documented substitution (PROP-MODELS.md §8 step 1) and the right one for a
viewer; keep it, but it is a policy, not a parse, and should not be cited as engine-derived.

---

## 3. `PropModels.cs` — the prop chain

```
PropModels.cs:108-123 — the .rdm's own meshInfo material index is now consulted: `Materials[mesh.MaterialIndex]`
when the index is in range, otherwise `Materials[0]` plus a RenderOmission. When a .rdm carries several
instances whose material indices differ, the PropGrid prop draw still binds one material per prop and
prints a RenderOmission naming the per-instance split it does not apply (PropModels.cs:137-139).
```
Measured: 22 of the 730 shipped meshes have a second meshInfo instance with `material = 1`. The
material index is exposed by `RdmMesh.MaterialIndex` (`RdmMesh.cs:58`) and by
`RdmMeshInstance` (`RdmMesh.cs:80`), so the binding no longer relies on "instance 0 happens to be
material 0".

```
PropModels.cs:713-722 — `<psd>`/`<png>` → `<stem>_0.dds` — the shipped art is a three-resolution split-mip
chain, `<stem>_{diff,norm,height}_{0,1,2}.dds` (`_0` 1024x1024/11 mips, `_1` 512, `_2` 256 for a 1024
material). Which level the engine selects is not established (docs/anno1800/audit/RDA-DATA-00-11.md §6.3), so
the viewer resolves `_0` and reports the resolved path; the lookup is a `TryFind` that prints NOT FOUND
rather than substituting.
```
No action beyond keeping that report.

Everything else in this file (the `PropScene` assembly, the unresolved list, the empty-model
placeholder) is plumbing with no format assumptions.

---

## 4. Terrain materials — the per-pixel splat path

Engine reference: `psBakeSplat` (`01_psBakeSplat.asm`, `terrain_baking.fx`) and
`functions_terrain_internal.fxh`, as decoded in `docs/anno1800/engine/ENGINE-TERRAIN-SURFACE.md`. Terrain is a
**per-pixel material path**: `MaterialIDs2`/`MaterialAlphas2` and the shipped material
diffuse/normal/spec arrays are sampled in the shader. There is no CPU whole-island albedo atlas.

### 4.1 Proven

| viewer line | claim | proof |
|---|---|---|
| `Dx12Viewer.cs:387-392` | `alpha[k]/31` — 5-bit weights | `functions_terrain_internal.fxh:431`; asm `01_psBakeSplat.asm:206-220` (`and 31`, `ubfe 5,5/10/15/20`, `*0.032258` = 1/31) |
| `Dx12Viewer.cs:401-412` | bilinear over the four neighbouring material texels | `functions_terrain_internal.fxh:107-168` (weights `(1-fx)(1-fy), fx(1-fy), (1-fx)fy, fx·fy`) |
| `Dx12Viewer.cs:434` | `uv = islandXZ / Repetition` | `terrain_baking.fx:77-137` → `texCoord = PositionWS / repetition` (ENGINE-TERRAIN-SURFACE.md:391) |
| `Dx12Viewer.cs:496` | map texel = `world.xz * padding2` (the map spans the whole island grid) | the engine samples the material maps in **terrain-texel space** (`texelPos / cTrnMatIDBlockSize`, ENGINE-TERRAIN-SURFACE.md:428), so this is equivalent only if the map covers the island at that block size — see §4.2 |
| `Dx12Viewer.cs:556` | a 0.02 threshold exists, applied per material | `terrain_baking.fx:298` `clip(coverage - 0.02)`, asm `01_psBakeSplat.asm:346-348` |
| `TintAtlas.cs:196-206` | neutral encoded tint texel | see §5 |

### 4.2 Current behaviour and the remaining gaps

The splat loop implements the engine's composite: `GetCoverageFromInfo` sums each material's alpha
over the six slots of the 2x2 material-map texels (`functions_terrain_internal.fxh:147-170`), the
`clip(coverage - 0.02)` is applied per material (`terrain_baking.fx:298`), the splat alpha is
`BlendSplat(diffuse.a, coverage, AlphaSharpness)` (`functions_terrain.fxh:25-32`,
`terrain_baking.fx:361`), and the material is composited alpha-over in the set's splat order
(`0x141de6f50` / `0x141de70be`). Diffuse, normal and spec maps are sampled triplanar with the shipped
`Repetition` and the world-space normal transform; the cliff normal is composited from `GritMap2.g`
with `BlendSplat(..., CliffAlphaSharpness)` (`terrain.fxh:1098-1167`).

Two gaps remain. The normal-space gap is printed as a `RenderOmission`; the material-map mapping is
not yet reported.

```
TerrainMaterialColors.cs:731 — the engine blends the cliff and material normals into the baked
tangent-space normal, which also carries the height-gradient bump (`terrain.fxh:1090-1187`). The
viewer composes the same layers in WORLD space, has no tangent-space array and no baked height
array, and uses `(tangent, bitangent, normal) = (X, Z, Y)` instead of the mesh TBN. Printed as a
RenderOmission.
```

```
TerrainMaterialColors.cs:438 / Dx12Viewer.cs:496 — the material map is mapped as
`world / (gridWidth*unitScale) * map.Width`. The engine indexes the map in terrain-texel space
(`texelPos / cTrnMatIDBlockSize`, ENGINE-TERRAIN-SURFACE.md:428) and its texelPos is the terrain's
own vertex texel, not an island-normalised coordinate. Equivalent only if
`map.Width == gridWidth / blockSize` on every island.
```
**Fix**: derive the mapping from the map's own dimensions and `MaterialIdBlockSize` (both in
`TerrainMaterialMap`) instead of from the grid extent, or print a one-time check
`map.Width * blockSize == gridWidth` and a `RenderOmission` when it fails.

```
TerrainMaterialColors.cs:867 — `Average()` (texels with alpha < 128 excluded) is the viewer-side
fallback for the per-vertex colour when the material map has no data. The engine never averages a
diffuse; Terrain.cs:1650 reports how many vertices used it.
```
Acceptable; keep it labelled.

---

## 5. `TintAtlas.cs` — tint atlas layout

Engine reference: `psTerrain` / `cNodeTintMap`, decoded in `docs/anno1800/island/TINT-COMPOSITION.md`.

### 5.1 Proven

| viewer line | claim | proof |
|---|---|---|
| `:196-206` | neutral encoded texel is `(128,128,128)`, alpha opaque | TINT-COMPOSITION.md:126-138 — decode is `2*c`, so `2*0.5 = 1.0`; `:239-245` prescribes exactly this fill |
| `:109-267` | one whole-island atlas: every shipped level is drawn at its own world rectangle, coarsest first, finest overwrites | `TintAtlas.Build`; `TINT-COMPOSITION.md:57` for the page→atlas mapping |
| `:155-178` | the atlas uses the finest shipped level whose edge fits the D3D12 16384 max 2D texture edge (768 WS → level 1, 12288×12288) | `TintAtlas.cs:159-174`; the level-0 edge is `32 × world WS` |
| `:53` | bilinear **before** decode | TINT-COMPOSITION.md:227 — the engine samples a DXT1 page with a linear filter, so filtering encoded values is correct |
| `:267-283` | mean is the *encoded* mean, labelled "(128 = neutral)" | TINT-COMPOSITION.md:251 asks for exactly this label |
| `:36-53` | bilinear with clamped edges | the engine uses `cLinearMirrorSampler` (`functions_terrain.fxh:488`); clamp vs mirror differs only outside `[0,1]`, where the atlas never samples |

The layout itself is clean: no assumption in this file is unproven.

### 5.2 Assumed / defective (downstream of the atlas)

The GPU decode is faithful. `psTerrain` `:384-393` (TINT-COMPOSITION.md:96-106) is
`r10.x = Y + 0.701·Vb`, `r10.z = Y + 0.886·Vr`, `r10.y = Y - 0.172·Vr - 0.357·Vb`, then `c = 2c`,
then `pow(c, 2.2)`. `Dx12Viewer.cs:97-114` computes exactly that: the `*0.5+0.5` puts the signed
square back into `[0,1]`, `cr = ycc.z - 0.5` and `cb = ycc.y - 0.5` halve it, and
`1.402·(0.5·Vb) = 0.701·Vb`, `1.772·(0.5·Vr) = 0.886·Vr`, `-0.344·(0.5·Vr) = -0.172·Vr`,
`-0.714·(0.5·Vb) = -0.357·Vb`. Verified term by term against the asm above; no change needed.

```
SoftwareRasterizer.cs:230-240 — collapses the per-channel YCC decode to one scalar `gain = 2*max(R, G, B)` and multiplies r, g and b by it. The engine's decode is per channel: the three values differ whenever the chroma is non-zero.
```
Measured impact: over all 821 shipped pages `|chroma| ≤ 0.03` (TINT-COMPOSITION.md:154), so the
three channels agree to ≤1.5 % and the scalar collapse is invisible **on this data set**. It is still
not the engine's decode. **Fix**: keep the per-channel values (the coefficients at
`SoftwareRasterizer.cs:237` are already right) and multiply `r`, `g`, `b` by their own decoded
channel instead of by the max; label the current scalar form as an approximation.

The GPU path's last step is `albedo = saturate(albedo * tint)` (`Dx12Viewer.cs:679-681`), matching
the engine's `mul_sat` (`psTerrain:394`, `terrain.fxh:1403`). No change needed there.

---

## 6. `EngineQualitySettings.cs` / `AmbientSettings.cs` — graph and settings parsing

### 6.1 `EngineQualitySettings` — proven

| viewer line | claim | proof |
|---|---|---|
| `:77-93` | `level = first i with dist² < d[i]²`, `5` = not drawn | `FUN_141e50380` @ `0x141e50380:18-30` — `pfVar2 = (float*)(DAT_1462bc5e8 + 0xd4)`, `if (param_3 < *pfVar2) { iVar5 = iVar4; break; }`, default `iVar5 = 5` |
| `:128-153` | `QualityLevel0..4`, `LODDistances/LOD0..4`, `ViewDistance`, `TerrainCacheSizeFactor` | the shipped `enginesettings.xml` uses full closing tags (`<LOD0>…</LOD0>`), so the regex is right for this file (unlike `.prp`); field names verbatim |
| `:167-172` | missing factor → 1 | neutral identity default, per the AGENTS rule |

### 6.2 `EngineQualitySettings` — assumed / defective

```
EngineQualitySettings.cs:77-93 — the rule omits four further decisions that live in the same function: the max-level clamp `*(int*)(+0x80)` (:31-34), the `5 → 4` when the flag is off (:35-37), the min-object-size cull `param_4 < *(float*)(lVar1+0xb8)` (:64-66), and the fade weight from `+0x9c` with a `10000.0` offset (:39-59).
```
**Fix**: implement at least the max-level clamp and the `5 → 4` flag (both are pure integer rules),
or state in the comment that they are omitted.

```
EngineQualitySettings.cs:69 — `CompiledDefaultLodDistances` (20/60/140/200/400) is declared and never referenced; the comment claims it is used when the document is absent, but Load() returns null instead (the grep over src\IslandEditor.Viewer shows only the declaration).
```
**Fix**: use it as the documented fallback (labelled "compiled default") or delete it.

```
EngineQualitySettings.cs:398 — `TierOrder = ["Low","Medium","High","VeryHigh","UltraHigh"]` — a typed-in game value; the document names its tiers only `QualityLevel0..4`. Terrain.cs:539 takes the preset from `engine.ini RenderEngine.QualitySetting` and falls back to `TierOrder[^1]` ("UltraHigh") when that setting is absent.
```
**Fix**: read the tier name from the shipped settings source that actually names it (engine.ini /
profile), or print `RenderOmission  quality tier: name→index order not read from a shipped file`.

### 6.3 `AmbientSettings` — proven

| viewer line | claim | proof |
|---|---|---|
| `:63-74` | `pow(graph(t) * variance, 2.2)` | `FUN_141c719f0` @ `0x141c719f0` — gradient sampled at `renderer.c:65146` (AmbientGraph) and `:65154` (DiffuseGraph, `lVar7+0x1e4`), then `renderer.c:65160-65167`: `*(param_1+0x90) = *(param_1+0xa0) * *(param_1+0x90)` (AmbientVariance × gradient), then `0x141e79570` applies `pow(·, 2.2)` with `2.2f` at `0x14550da78` (hex `cd cc 0c 40`) |
| `:291-316` | interpolate `rgb*a`, clamp at both ends | `FUN_141fc95f0` @ `0x141fc95f0` (corpus `renderer.c:635497`): `out = a[i]·rgb[i]·f + a[i-1]·rgb[i-1]·(1-f)`; first key `t >= t0` → key 0; no key → last key |
| `:111-113` | `<Time>`, `<AmbientVariance>`, `<DiffuseVariance>` from the **local** document | `FUN_141c70b20` @ `0x141c70b20` (corpus `renderer.c:64592`): `"GlobalName"`, `"TimeEnabled"`→`+0x88`, `"AmbientVariance"`→`+0xa0`, `"DiffuseVariance"`→`+0xc0` |
| `:128-130` | `<AmbientGraph>` then `<DiffuseGraph>` then `<Atmosphere>` bound the sections | shipped `moderate_global_03.xml` is in exactly that order (verified) |
| `:184-185` | `<t>/<c.r>/<c.g>/<c.b>/<c.a>` key shape | same file |
| `:110-154` | every field name read | each occurs exactly once in the shipped `Moderate_01.xml` (verified), so the first-match regex is unambiguous for this document |

### 6.4 `AmbientSettings` — assumed / defective

```
AmbientSettings.cs:63-74 — the area crossfade is missing. 0x141c719f0:65159 and :65170-65200 blend a second graph sample when `*(char*)(param_1+0x88)` (TimeEnabled) is set, with weight `+0x8c`; TimeEnabled is 0 in Moderate_01, so a static render is unaffected, but the branch is neither implemented nor reported.
```
**Fix**: print one `RenderOmission  ambient: TimeEnabled area crossfade (+0x88/+0x8c) not implemented`.

A document without `<Time>` is already handled: `Shade` returns null and the caller prints its
omission instead of evaluating at a typed-in time (`AmbientSettings.cs:76-84`).

```
AmbientSettings.cs:84-91 — `TowardLight = -LightDirection` — correctly labelled in the code as an interpretation, and the doc agrees it is unresolved which sign the shader uses (`cbPerFrame+0x130` is the vector, `+0x140` its exact negation — ENGINE-LIGHTING.md:210-216). Keep the label; do not upgrade it to "proven".
```
No change beyond keeping the existing label.

```
AmbientSettings.cs:158-175,213-224 — `Rgb()`/`Vector()` require `<r><g><b>` in that exact order with no intervening element. Shipped files comply; a reordered document returns null and the caller prints NOT FOUND, so the failure is loud.
```
No change.

---

## 7. What is clean (so it is not re-audited)

* `.rdm` block framing, all six meta offsets, the descriptor record (`semantic/type/interp/count`),
  the type→size table, bounds, meshInfo, and the vertex stride check: proven by
  `0x144287560`, `0x144286700`, `0x144286be0`, `0x144289e70`, `0x1423a4200`, `0x1423a4140`,
  `0x14239bd60`, `0x1454daf50`.
* The `.rdm` version byte is checked: a version other than 1 is rejected with
  `RDM version N: only version 1 (little-endian) is implemented` (`RdmMesh.cs:196-204`).
* The index element type is implemented for both shipped values: `3` = u16 and `5` = u32
  (`RdmMesh.cs:312-318`), and a u32 block whose indices exceed 65535 is uploaded as `R32_UINT`
  (`RdmMesh.cs:500-514`).
* The meshInfo material index reaches the prop draw (`RdmMesh.MaterialIndex`, `PropModels.cs:108-123`).
* The `.prp` grammar and every root/`Colors` key: proven by `0x141f05280`.
* The tint atlas layout, neutral texel, and filter order: proven by TINT-COMPOSITION.md's asm
  citations.
* The lighting graph evaluation: proven line by line by `0x141fc95f0` and `0x14550da78`.
* The LOD distance rule: proven by `0x141e50380`.

---

## 8. Reproductions

```
# corpus first (seconds)
Select-String -Path %TEMP%\opencode\annore\corpus\range_144280000_1442a0000.c -Pattern "144287560"
Select-String -Path %TEMP%\opencode\annore\corpus\renderer.c -Pattern "cModelMetallicTex"

# PyGhidra (one open session, ~10 s per query; disposable project)
$env:ANNO_LOCK_WAIT=180
.\tools\annore\ghidra.ps1 decomp 1423a4330 1423a4200 1423a4140 14239bd60 14239c860 --project ghproj_stream
.\tools\annore\ghidra.ps1 hex 1454daf50 64 --project ghproj_stream      # type -> byte size
.\tools\annore\ghidra.ps1 hex 14550de04 4 --project ghproj_stream       # 127.0f (packed vector divisor)
.\tools\annore\ghidra.ps1 hex 14550da78 4 --project ghproj_stream       # 2.2f (gamma)
.\tools\annore\ghidra.ps1 xref cModelMetallicTex DOUBLE_SIDED --project ghproj_stream
```

Byte measurements were taken with a throwaway script over the 730 extracted `.rdm`
(`%TEMP%\opencode\annore\rdmdump.py`) and over `Moderate_01.xml` / `moderate_global_03.xml` /
`enginesettings.xml`.

The current code decodes `P4h_N4b_G4b_B4b_T2h_C4b_C4b` for `tree_city_cypress_01_lod0`, matching
the `.prp` `VertexFormat`; any older run that reports `P4h_N1b_G1b_B1b_T2h_C1b_C1b` predates the
`count*4` byte-count rule and the name hop and must not be cited.

## 9. Not covered here (needs its own pass)

* `TerrainMaterialMap` / `IslandMaterialSet` (in `IslandEditor.Core` / `IslandEditor.Sequence`):
  the `MaterialIDs2`/`MaterialAlphas2` block decode that `TerrainMaterialColors` consumes. Its
  output is trusted by §4 and was not re-derived.
* `TerrainMesh`'s `CellPages` / `PageSpanByLevel` / `TintPageSize`, which `TintAtlas` consumes.
* The prop vertex shader's UNORM decode, which is the only way to settle §1.2 row 3.
