# Invented detail in `src\IslandEditor.Viewer` — audit and replacements

Game: 1800        Topic: audit
Status: current
Last verified: 2026-11-07 (mtime)
Supersedes: -        Superseded by: -

Scope: every file named in the task brief. `src\` was **not** modified for this audit; nothing here
is a patch, it is a list with the real source that replaces each invented item.

Rule applied (`AGENTS.md`): a value may only come from a shipped file field, a shipped shader
`file:line`, or a decompiled `address + line`. Anything else is `NOT FOUND` and must print
`RenderOmission` and fall back to the engine's neutral default (0 / 1 / identity), never a plausible
number.

---

## 0. Evidence base actually used

| evidence | how obtained | coverage |
|---|---|---|
| shipped HLSL **source** | `RdaConsole extract "<game>" "data/shaders/fx"` and `"data/shaders/include"` → `%TEMP%\opencode\inv-audit\shaders` | **89 `.fx` + 67 `.fxh`** extracted (1,357,107 B + 927,294 B) |
| shipped ambient XML | `RdaConsole extract … "data/config/engine/ambientsettings/local"` + `global` | 89 + 27 files |
| shipped material set | `RdaConsole read … data/config/engine/material_sets/terra_01.xml` | 11,606 B |
| shipped quality tiers | `RdaConsole read … data/config/engine/enginesettings/default.xml` | 3,863 B |
| decompiled addresses | the existing docs (`ENGINE-LIGHTING`, `ENGINE-STREAMING`, `ENGINE-WATER`, `ENGINE-PROP-SHADING`, `ENGINE-TERRAIN-SURFACE`, `TINT-COMPOSITION`, `ENGINE-ATMOSPHERE`), which cite `renderer.c` lines and `0x…` addresses | **cited, not re-verified in this audit** — marked as such on each line |

Everything marked **PROVEN** below was read out of the extracted file at the line given. Everything
marked **cited** comes from an existing doc that carries an address; I did not re-run Ghidra, and the
line says so. Nothing is inferred silently.

Files under `%TEMP%` only; no extracted shader was copied into the repo.

**Line numbers were read at 2026-11-03 21:00.** Another session is editing `src\IslandEditor.Viewer`
concurrently (`EngineQualitySettings.cs` changed while this audit was being written), so prefer the
symbol names (`PSMain`, `PropPS`, `WaterPS`, `_lightScale`, `_cliffSlope`, `TierOrder`,
`SampleMaterialTextures`, `LoadSlopeLayer`, `Average`) over the numbers when they disagree.

### If only three things get fixed

1. **P0-2 / P0-3** — `ambient + diffuse·N·L` is not the engine's shading. The ambient weight is the
   literal `(0.30, 0.37, 0.40)` at `functions_pbr_lighting.fxh:356-360`; using it is a two-line change
   and removes a ~3× ambient error on both terrain and props.
2. **P0-4** — `1/max(ambient+diffuse)` is a number the engine does not have; the neutral `1` plus a
   `RenderOmission` is both more honest and closer (`posteffect_aa_bloom.fx:409-413` is the only
   normaliser, and its value is UNKNOWN).
3. **P0-8** — the tone map is right but ungated; `<ToneMappingEnabled>` is a shipped field
   (`Moderate_01.xml:95`) and `posteffect_aa_bloom.fx:476` gates on it.

### Already gone (do not reintroduce)

`AGENTS.md` lists four past failures. Three are **no longer in the code**: the `140/360` fog, the
`0.4507…` ambient, and the `saturate((slope − 0.15) · 5)` cliff mask (replaced by a hardcoded
`cliffWeight = 0`). The fourth, `1/max(ambient+diffuse)`, **is still live** — finding **P0-4**.
`PngWriter.cs` is a PNG *writer* for screenshots, not a decoder; the LUT *reader* uses
`StbImageSharp` (`ColorGradingLut.cs:43`), which is the engine's own library, so that rule is
satisfied.

---

## 1. P0 — game-content inventions that change the picture

These are values or formulas the viewer invented where the engine's own formula is available. Each
one has a replacement source, and the replacement is what the current viewer uses:

- **P0-1** — the tint is decoded per channel by `UncompressTintColor` (`functions_terrain.fxh:95-126`),
  not collapsed to a scalar gain.
- **P0-2 / P0-3** — terrain and props use `EnvIrradiance` (`functions_pbr_lighting.fxh:367-370`) and
  `GetAnalyticalLighting`, not `ambient + diffuse·N·L`.
- **P0-4** — `1/max(ambient+diffuse)` is gone; `lightScale` is now a presence bit for the tint atlas
  (`Dx12Viewer.cs:659-662`).
- **P0-8** — the tone map is gated on `post1.w` = `<ToneMappingEnabled>` (`Dx12Viewer.cs:1352`).
- **P0-9** — the PSOs use the default back-face rasterizer; the plant exception is a shader state.

The sections below keep the shipped source each replacement reads, which is the part that must not
be lost.

### P0-1 — the tint decode is collapsed to a scalar gain (loses chroma, loses the per-channel clamp)

`Dx12Viewer.cs:100` — `float gain = 2.0f * max(max(luma + 0.701f*cb, luma - 0.172f*cr - 0.357f*cb), max(luma + 0.886f*cr, 0.0f));` takes the **max of the three reconstructed channels** and multiplies all three output channels by it. The engine reconstructs a **colour** and multiplies per channel.
**Real source — PROVEN:** `include/functions_terrain.fxh:95-126` `UncompressTintColor` →
`tintYCC.xz = 2·s.xz − 1; tintYCC.xz *= |tintYCC.xz|; tintYCC.xz = tintYCC.xz·0.5 + 0.5;
tintRGB = YCCtoRGB(tintYCC.yxz); tintRGB = max(tintRGB,0); return GammaToLinear(result·2);` with
`include/functions.fxh:900-913` `YCCtoRGB` (`r = y + 1.402·cr`, `g = y − 0.344·cb − 0.714·cr`,
`b = y + 1.772·cb`) and the caller `terrain.fxh:1415` (`tint = SampleTintMap(...)`,
`functions_terrain.fxh:145-154`).
**Impact today is small but real:** on the shipped pages R and B are pinned at 0.48–0.52
(`TINT-COMPOSITION.md` §4), so `|chroma| ≤ 0.03`; the *structure* is still wrong and the `max(...)`
also drops the per-channel `max(·,0)` clamp.
**Same defect in the CPU path:** `SoftwareRasterizer.cs:211-221`.

### P0-2 — the terrain shade is `ambient + diffuse·N·L`; the engine's ambient is `(0.30, 0.37, 0.40) · albedo · cLgtAmbient` through a BRDF

`Dx12Viewer.cs:104-105` — `float ndl = saturate(dot(n, lightOrColor)); float3 shade = (ambientShare + diffuseShare * ndl) * lightScale;` This is a flat ambient added at full weight, plus a Lambert term with no shadow, no AO, no specular, no gloss and no π/4 factor.
**Real source — PROVEN:** `include/functions_pbr_lighting.fxh:356-360` —
`float3 EnvIrradiance(float3 dir)` returns **`float3(0.30, 0.37, 0.40)`** only when
`USE_COMPLEX_LIGHTING` is undefined. **CORRECTED 2026-11-05: the engine DOES define it for the terrain
effect**, so the game takes the complex branch and samples `cPrefilteredDiffuseCube0/1`. Evidence:
`FUN_141da5990` (terrain registrar) calls `FUN_141e9b9b0` at `0x141da62a5` with the shader manager
`[0x1462bc728]`, and that function copies the global define vector `[RSI+0x58]` onto the effect
(`0x141e9bc11` → `0x141e9bca6 CALL 0x141cfe320`); the vector carries `USE_COMPLEX_LIGHTING` when
`CEngineSettings+0xea != 0` (`0x141e7928f CMP byte [RAX+0xea],0x0`), and the constructor default
`0x7fffffff` makes it on. The earlier "defined nowhere in the 156 files" was true only of the *shader
source* — the define is injected by code. Full table in `docs/anno1800/engine/TERRAIN-DEFINES-RE.md`. It feeds
`functions_pbr_lighting.fxh:54`: `diffuse = EnvIrradiance(N_rotated) * diffuseColor * cLgtAmbient * ambientOcclusion`.
The directional half is `functions_lighting_base.fxh:1003-1021` `ComputeDirectionalLighting`
(`lightColor = shadow * cLgtDiffuse`, `lightDirWS = -cLgtDirection`) → `GetAnalyticalLighting`
(`functions_pbr_lighting.fxh:292-…`), called from `functions_lighting_base.fxh:257`, inside
`PbrLighting` = `functions_lighting_base.fxh:156`, which is what `terrain.fxh:1560` calls.
**Net effect:** the viewer's ambient is ~3.3× too strong and unweighted per channel; the direct term
is unshadowed and unattenuated.
**Blocked part:** shadow map (`functions_shadow.fxh:189-205`), AO and the environment cubemap have no
input in the viewer — those must stay `RenderOmission` (they are already named in
`ENGINE-PROP-SHADING.md` §13.4). The `(0.30,0.37,0.40)` triple and the `π·0.25` diffuse factor are
**not** blocked: they are literals.

### P0-3 — the prop shade is the same invented `ambient + diffuse·N·L`

`Dx12Viewer.cs:198-199` — `float ndl = saturate(dot(n, lightDirection.xyz)); float3 shade = (ambientShare.rgb + diffuseShare.rgb * ndl) * toneMap.w;` with the comment at `:145-147` asserting this is "the same proven `ambient + diffuse * max(N.L, 0)`".
**Real source — PROVEN:** prop shading is the same `PbrLighting` stack, not a Lambert term:
`prop_plant.fx:626` `output.Color.rgb = PbrLighting(brdfInput, pbrInput);` and, for SimplePBR,
`prop_simple_pbr.fx:236` `psPbrDefault(...)` → `model_common.fxh:621`
`psBase.LitResult = PbrLighting(brdfInput, pbrInput);` — both reach
`functions_lighting_base.fxh:156` / `:226` / `:257`, with `functions_pbr_lighting.fxh:54` and
`:356-360` for the ambient half. Plant adds foliage-mask alpha and a two-stage clip
(`prop_plant.fx:547-648`, `ENGINE-PROP-SHADING.md` §5), SimplePBR adds glow and gloss
(`model_common.fxh:392-460`, §6) and cuts on the hardcoded `ALPHA_REF`
(`prop_simple_pbr.fx:328` → `model_materials.fxh:39` `#define ALPHA_REF 0.3`).

### P0-4 — `1/max(ambient+diffuse)` light scale

`Terrain.cs:612` (log line) and `Dx12Viewer.cs:667-669` — `_lightScale = 1/max(ambient+diffuse)`, applied at `Dx12Viewer.cs:105` and `:199`. This is a normalisation the engine does not have; `AGENTS.md` now names it explicitly as a recorded failure.
**Real source — PROVEN:** `fx/posteffect_aa_bloom.fx:409-413` — `if (cUseEyeAdaptation) color.rgb *= cExposureBuffer[0];`. That eye-adaptation buffer is the engine's only brightness normaliser.
**Status:** the buffer's **value is UNKNOWN** (no doc recovered it). Per `AGENTS.md` the correct
behaviour is therefore the neutral default (`lightScale = 1`) plus a `RenderOmission`, not a derived
divisor. The current code derives a number that happens to look right.

### P0-5 — the whole fog model

`Terrain.cs:69-70` (`FogColor`/`FogDensity`), `Terrain.cs:616-617` (filled from
`<WeatherFogColor>`/`<WeatherFogDensity>`), `Dx12Viewer.cs:36-39` (`cameraPosition`, `fogDensity`,
`fogColor` in the cbuffer), `:285-286`, `:1405-1409`, and the never-read constants in `PSMain`.
**Real source — PROVEN shader, cited absence:** the engine has no fog colour/density. What the viewer
calls fog is per-vertex atmospheric scattering: `include/functions_scattering.fxh:60`
`ComputeScattering`
(`depth = saturate((dist − cScatteringStart)·cScatteringFactor)`, `amount = pow(abs(depth), cScatteringDistanceFalloff)`,
`extinction = 1 − amount`, `inscattering = amount·sky`), applied at `functions_scattering.fxh:119-128`
(`color = color * extinction + inscattering * (sample + 0.5)`) per `ENGINE-ATMOSPHERE.md` §5.2. `WeatherFogColor`/`WeatherFogDensity` are the
*weather fog banks*, a separate small effect (`ENGINE-ATMOSPHERE.md` §0.1), not this.
**Status:** the constants are dead (no HLSL line reads them), so today this is a wrong model that
renders nothing. Delete the fields rather than grow them (`ENGINE-ATMOSPHERE.md` §5.1).

### P0-6 — the cliff layer is sampled with the wrong tiling and multiplied by a hardcoded zero

`Dx12Viewer.cs:111-113` — `float cliffWeight = 0.0f; float4 cliffA = cliffTex.Sample(tintSampler, input.world.xz * cliffTilingRec); albedo = lerp(albedo, cliffA.rgb, cliffWeight);`
`Dx12Viewer.cs:288` — `private float _cliffSlope = 2f;` (invented default; uploaded at `:1411` but never read by the shader).
**Real source — PROVEN:** the cliff **albedo** is tiled by `cGritTilingRec`, not `cCliffTilingRec`:
`include/functions_terrain.fxh:333` `float3 texCoord = positionWS.xyz * cGritTilingRec;` feeding
`:359` `SAMPLETEXTURE2D_UPSCALED_GRAD(cCliffDiffuseTex, …, texCoord.xz, …)`. The weight is
`functions_terrain.fxh:369` `gritCoverage.y = BlendSplat(cliffAlbedo.a, gritCoverage.y, cCliffAlphaSharpness)`,
then `:387` `normalFactor = pow(saturate(normalY + cCliffSlope), 16)`, `:393` `normalFactor = 1 − normalFactor`,
`:396` `gritCoverage.y *= normalFactor`, `:399` `albedo = lerp(albedo, cliffAlbedo.rgb, gritCoverage.y)`,
with `BlendSplat` at `functions_terrain.fxh:25-32`.
Shipped values (`terra_01.xml:2-16`, **PROVEN**): `GritTiling 4.0`, `GritAlphaSharpness 8.0`,
`GritSlope 0.2`, `CliffTiling 4.0`, `CliffAlphaSharpness 5.0`, **`CliffSlope 0.15`**, `SlushTiling 8.0`.
So `_cliffSlope = 2f` is wrong by 13×; in `terra_01` `GritTiling == CliffTiling == 4.0`, which is why
the tiling error is invisible in the current screenshot and will appear on the next material set.
**What is genuinely blocked:** `gritCoverage` comes from `cTerrainGritTex` = the shipped `GritMap2`
block (`.r` grit, `.g` cliff), whose int16 word→channel encoding is not decoded
(`ENGINE-TERRAIN-SURFACE.md` §5.4). Keep the omission, drop the wrong tiling and the wrong default.

### P0-7 — the water surface is a flat quad of the deep colour, with no exposure and no tone map

`Dx12Viewer.cs:137-140` — `WaterPS` returns `pow(saturate(lightOrColor), 1/2.2)`; `Water.cs:55-58` feeds `lightOrColor` from `<Water><WaterColorDeep>` only.
**Real source — PROVEN:** `fx/water_ocean.fx:443-449` —
`baseWaterColorDeep = lerp(POLLUTED_WATER_DEEP_COLOR, cWaterColorDeep, cWaterQuality)` (`:39-41` give the
polluted constants), `waterColor = baseWaterColorDeep * (0.5 + nightFactor·0.5) * (0.55 + shadowFinal·0.45)`,
then `:454` `viewDepthRange = cWaterViewDepth·(1 − 0.85·waterInfos.r)`, `:517` absorption, plus the
fresnel/reflection/refraction chain in §4 of `ENGINE-WATER.md`.
**Two separate defects:** (a) the missing shading chain — a `RenderOmission` that is **never printed**
(`ENGINE-WATER.md` §7 D requires it); (b) the water pass skips the exposure + `ToneMappingLite` steps
that the terrain pass applies at `Dx12Viewer.cs:116-123`, so the sea is the only surface that is not
tone mapped. The engine's water goes through the same `psBloomCombineAA` as everything else
(`posteffect_aa_bloom.fx:465-478`).

### P0-8 — `<ToneMappingEnabled>` is ignored

`Terrain.cs:613-615` — `mesh.Exposure = ambient?.Exposure ?? 1f; mesh.ToneMapMaxLinear = … ?? 0.8f; mesh.ToneMapWhite = … ?? 1.3f;` and `Dx12Viewer.cs:116-123` applies the tone map **unconditionally**.
**Real source — PROVEN:** `fx/posteffect_aa_bloom.fx:476` — `if (cToneMappingEnabled) color.rgb = ToneMappingLite(color.rgb);`, and the flag is a shipped field: `data/config/engine/ambientsettings/local/Moderate_01.xml:95` `<ToneMappingEnabled>1</>`.
The tone map itself (`Dx12Viewer.cs:118-123`) is **correct** — it matches
`posteffect_aa_bloom.fx:41-59` term for term (`p = −(w·(o−1) − o·o + o)/(w−1)`, per channel,
`gamma > o` branch), and the order `LinearToGamma` → `×cExposure` → `ToneMappingLite` matches
`:465` → `:473` → `:477`. Only the gate is missing.

### P0-9 — cull mode is `CullNone` everywhere; the engine default is back-face

`Dx12Viewer.cs:552` (terrain PSO), `:574` (water), `:625` and `:635-636` (both prop PSOs).
`Dx12Viewer.cs:635-636` is additionally a no-op: `_propPipelineTwoSided` is created from the same
`propDescription` with `CullNone` set **again**, so `mesh.DoubleSided` (`:938`) changes nothing.
**Real source — cited:** engine default `CullMode = CCW → D3D12_CULL_MODE_BACK`
(`RD3D-PASSBIND.md:484`, `ENGINE-PROP-SHADING.md:216`, `RD3D-PSO-CACHE.md` `+0x1cc` = 0).
Plant is the exception and it is **PROVEN**: `fx/prop_plant.fx:1051,1062,1073,1085,1097`
`CullMode = NONE;` on `sbPlant`, `sbPlantWithoutZPrePass`, `sbPlantAlpha`, `sbPlantShadow`,
`sbPlantNormalsDepth`. `terrain.fx` declares no rasterizer state at all, so terrain takes the default.
**Fix shape:** three states — terrain/SimplePBR/Terrain props = `Back`; Plant = `None`; the
`DoubleSided` flag then actually selects something.

---

## 2. P1 — invented defaults and fallbacks (numbers typed in)

Each of these is a literal with no shipped source. `AGENTS.md` allows only the neutral default
(0 / 1 / identity) plus a `RenderOmission`.

### P1-1 — `_cliffSlope = 2f`
`Dx12Viewer.cs:288` — invented slope threshold, 13× the shipped `<CliffSlope>0.15` — **real:** `terra_01.xml:10` `<CliffSlope>0.150000</>`, read into `TerrainMaterialColors.SlopeLayer.Slope` (`TerrainMaterialColors.cs:472,501`). With no cliff layer the neutral value is 0.

### P1-2 — tone-map fallbacks borrowed from one island
`Terrain.cs:63-64` — `ToneMapMaxLinear = 0.8f`, `ToneMapWhite = 1.3f` as the **defaults**, i.e. `Moderate_01`'s shipped numbers hardcoded for every island. — **real:** each island's own `<ToneMappingMaxLinear>`/`<ToneMappingWhite>` (`Moderate_01.xml:96-97`). If absent: `RenderOmission`, and the engine's neutral is `ToneMappingEnabled = 0` → no tone map (identity), not `0.8/1.3`.

### P1-3 — ambient forced to white when the light *direction* is missing
`Dx12Viewer.cs:1391-1392` — `Vector3 ambient = _hasLight ? _ambientShare : Vector3.One; Vector3 diffuse = _hasLight ? _diffuseShare : Vector3.Zero;` — a flat **white** ambient (1,1,1) is an invented colour, and it also throws away the graph-derived colours when only `<LightDirection>` is missing. — **real:** the two colours are independent of the direction (`functions_pbr_lighting.fxh:54` uses `cLgtAmbient`; `functions_lighting_base.fxh:1006` uses `cLgtDirection`). Neutral fallback is `ambient 0 / diffuse 1`, which is what `Terrain.cs:610` *prints* and what `Terrain.cs:747-748` *sets* — so **the log line and the shader currently disagree**.

### P1-4 — `Time ?? 0.5f`
`AmbientSettings.cs:68` — `graph.Evaluate(Time ?? 0.5f)` — a made-up time of day. — **real:** `<Time>` is present in every local ambient document (`Moderate_01.xml:4` `<Time>0.447917</>`). Missing → `RenderOmission`; neutral is not a number here.

### P1-5 — `WeatherFogColor`/`WeatherFogDensity` as "fog"
`AmbientSettings.cs:142-143` — parses the weather-fog bank fields into the (dead) fog constants. — **real:** wrong knob, see P0-5 (`ENGINE-ATMOSPHERE.md` §0.1). The fields are real and shipped (`Moderate_01.xml:64-65`) — they are just not fog.

### P1-6 — water colour parse returns black on failure
`Water.cs:82-85` — `Parse` returns `0f` when `float.TryParse` fails, so a malformed `<WaterColorDeep>` silently becomes black water. — **real:** the file ships `0.054902 / 0.160784 / 0.270588` (`Moderate_01.xml:84-86`); on failure the pass must be skipped and reported like the other `NOT FOUND` branches at `Water.cs:50-54`.

### P1-7 — the material average samples every texel
`TerrainMaterialColors.Average()` no longer tests `alpha >= 128`: every texel is averaged, because
the engine samples a diffuse and never averages it (`terrain_baking.fx:317-320`). The whole
`Average()` is a declared collapse; `MaxSamplesPerTexture` is a declared viewer sampling budget and
the log reports it.

### P1-8 — the stream budget is the engine's hard 80 MiB
`Dx12Viewer.EngineResidencyBudget` is the engine's hard `0x5000000` = **80 MiB** with LRU eviction
(`0x14f9937f0`; `0x14f993842 CMP [RDI+0x24],0x5000000`). The shipped `<TerrainCacheSizeFactor>`
(1.05/1.15/1.25/1.40/1.55, `enginesettings/default.xml:8,25,42,59,76`) is reported as data, not
multiplied by the viewer's chunk bytes; `--stream-budget <MiB>` overrides the budget for a test.
`TerrainMesh.StreamBudgetBytes` no longer exists. The viewer's byte count is its own 44 B/vertex
layout, which is why the factor is not applied to it.

### P1-10 — a zero-length packed normal becomes +Y
`RdmMesh.cs:282` — `return normal.LengthSquared() > 1e-6f ? Vector3.Normalize(normal) : Vector3.UnitY;` — `+Y` is a plausible value, not a neutral one. — **real:** the bytes are the source (`PROP-MODELS.md` §4.4, `2·b/255 − 1`); a degenerate normal should be `NOT FOUND` + `RenderOmission`. The unpack rule itself (`RdmMesh.cs:271-283`) is **PROVEN** correct.

### P1-11 — `SkyCube` claims to be the source of the ambient colour
`SkyCube.cs:6-8` — "Averages the ambient document's diffuse sky cubemap, which is the engine's actual source for the ambient light colour". — **real (contradicted):** the ambient colour is `pow(AmbientGraph(t)·AmbientVariance, 2.2)` from the **global ambient XML** (`ENGINE-LIGHTING.md` §1: `0x141c719f0` → `0x141e79570` → `0x141e678a0`); the cubemap is the *specular* environment and, when `USE_COMPLEX_LIGHTING` is off, is not even sampled (`functions_pbr_lighting.fxh:356-360`). The class is also **dead code** (no caller). Delete it or re-document it as a diagnostic mean.

### P1-12 — `EngineQualitySettings.TierOrder` names are labelled inferred
`EngineQualitySettings.cs:398` (`TierOrder`) — `["Low","Medium","High","VeryHigh","UltraHigh"]` is
labelled in the code as the inferred English label table (`:419`); the document only says
`QualityLevel0..4` (`enginesettings/default.xml:3,20,37,54,71`). No visual effect: the labels are
log text, and the LOD choice uses the document's own per-tier distances.

---

## 3. P2 — omissions that are false, and omissions that are missing

`AGENTS.md`: every omission the viewer prints must stay labelled `RenderOmission`, and an omission
that is no longer true must be removed.

### P2-1 — the colour-grading LUT is sampled
`ColorGradingLut` decodes the shipped LUT (`StbImageSharp`, the `(0,0)-(1024,32)` rect) and the
post chain samples it; `ToneMappingLite` (`posteffect_aa_bloom.fx:41-59`) remains the display
transform. `AmbientSettings.LutPath` is no longer parsed and dropped.

### P2-2 — the light-colour omission contradicts the shader
`Terrain.cs:610` — "using the proven structure with ambient 0 / diffuse 1" — while
`Dx12Viewer.cs:1391-1392` actually uploads ambient 1 / diffuse 0 in that case. See **P1-3**.

### P2-3 — no omission for the water pass
Nothing prints that the sea is a flat quad with one colour. — **required by** `ENGINE-WATER.md` §7 D; the engine's surface is `water_ocean.fx:230-832` (see P0-7).

### P2-4 — no omission for the clear colour
`Dx12Viewer.cs:212-218` — the comment says the clear colour "is reported as a `RenderOmission` at run time", but no `Console.WriteLine` does it (the only `RenderOmission` strings in the file are at `:110` and `:215`, both comments). — **real:** the game clears to the sky/atmosphere (`ENGINE-ATMOSPHERE.md` §5.2). Either print it or drop the claim.

### P2-5 — no omission for the prop families
`PropDescriptor.cs:48-55` parses `NormalPath`, `MetallicPath`, `Glow`, `Emissive`, and `PropModels.cs:91-95` resolves **only** the diffuse. Nothing is printed about the normal map, metallic, glow/emissive, or the `Colors` palette (`PropDescriptor.cs:58-70`, parsed and unused). — **real:** the live keys and their consumers are `ENGINE-PROP-SHADING.md` §12/§13.1; the required omission list is §13.4.

### P2-6 — no omission for the software fallback
`SoftwareRasterizer.cs` shades nothing: it interpolates the **vertex colour** (`:202-204`), applies the
tint gain (`:205-221`) and gamma-encodes (`:235-239`) — no N·L, no exposure, no tone map. So
`--software` output is not comparable with the GPU path even though the class comment at `:5-9`
claims "the visual test sees the same content either way". — **real:** `posteffect_aa_bloom.fx:465-478` for the missing post steps; the lighting is P0-2.

### P2-7 — the terrain splat uses the engine's per-material clip and `BlendSplat`
`Dx12Viewer.PSMain` applies `clip(coverage - 0.02)` per **material id**, exactly as `fx/terrain_baking.fx:298` does for the pass's single baked material (`:287`), and sharpens the coverage with `BlendSplat(diff.a, coverage, AlphaSharpness)` (`:361`, `BlendSplat` = `functions_terrain.fxh:25-32`). The coverage comes from `GetCoverageFromInfo` (`functions_terrain_internal.fxh:147-170`) over the six slots of the 2×2 material-map texels, weighted by the bilinear factors.

### P2-8 — material diffuse UV follows the engine's V orientation
`Dx12Viewer.SampleMaterialTextures` maps world XZ to `positionWS / Repetition` with `texCoord.y` negated and the XZ projection `(1, -1)` — the same mapping the per-vertex colour fallback uses. The evidence is `fx/terrain_baking.fx:317-320` (V flip) plus `:82` (XZ projection `(1,-1)`). The former positive-Z mapping described by this audit is no longer present.

### P2-9 — the `cliffWeight` comment claims the slope factor is the only blocker
`Dx12Viewer.cs:106-110` — accurate about `GritMap2`, but it does not mention that the tiling is also wrong (P0-6) or that the shipped `CliffSlope` is 0.15 (P1-1). Keep the omission, fix the two literals around it.

### P2-10 — tint atlas mean is printed in encoded units
`TintAtlas.Build` prints the atlas mean labelled `encoded` with the note `128 = neutral`, so the ~0.5 luma is not read as a colour. The neutral encoded texel is 128 (`TINT-COMPOSITION.md` §3); the same number previously caused the magenta misreading.

---

## 4. P3 — viewer-only, keep (explicitly cleared)

Listed so these are not re-audited as inventions. None of them is game content.

| item | why it is viewer-only |
|---|---|
| `Camera.cs` — `PitchLimit`, `OrbitSensitivity`, `ZoomStep`, `Damping`, neutral yaw 0, derived fallback fit and near/far | editor camera controls are viewer-only. When `data/config/game/camera.xml` is available, `EngineCameraPreset` supplies default `Height`, `Pitch` and `Fov`; yaw remains runtime state and is explicitly omitted. |
| `Camera.cs:121,134` — pan in world units per pixel | derived from FOV and viewport height, standard projection math |
| `Dx12Viewer.cs:25-48,149-159` — the 48-dword `cbuffer Camera` and the 52-dword `cbuffer PropConstants` | viewer ABI. The **values** in them must trace (and P0-1/2/3/4/8 say which do not). Fix the stale class doc at `:18` ("20 root constants") |
| `Dx12Viewer.cs:539-545` — 44-byte terrain vertex (`POSITION/COLOR/TEXCOORD/NORMAL`) | viewer vertex format; the engine's is a different page payload |
| `Dx12Viewer.cs:973-1000` — `ExtractFrustum` / `SphereInFrustum` | standard view-projection plane extraction, no game constant |
| `Dx12Viewer.cs:928-936,1032-1065` — prop sphere cull and camera-driven chunk residency | the engine culls on the GPU (`prop_culler.fx`, a compute shader) and streams 80 MiB by LRU; the viewer's *mechanism* is its own, the *budget* is P1-8 |
| `Dx12Viewer.cs:1744-1815` — double-click unproject + Möller–Trumbore | editor picking |
| `Dx12Viewer.cs:1660-1731,1817-1820` — mouse/keyboard/wheel handlers; `Win32Window.cs`, `ViewerApp.cs`, `Program.cs`, `Probe.cs` | harness |
| `TintAtlas.Build` — the D3D12 16384 max 2D texture edge | a hardware limit used only to **reject** the finest shipped tint level whose whole-island atlas cannot exist as one texture; the chosen level and the page grid are printed. The **tile layout** (each page at its own world rectangle, `TerrainMesh.TintSpanByLevel`) is engine-derived (`TINT-COMPOSITION.md` §1) |
| `TintAtlas.cs:199-207` — fill 128 | **not** invented: it is the neutral encoded texel (`TINT-COMPOSITION.md` §3, `functions_terrain.fxh:105` `*0.5+0.5`) |
| `Terrain.cs:751` — magenta `(1,0,1)` `MissingData` | declared diagnostic sentinel, printed as `RenderOmission` (`Terrain.cs:765,820`). Keep, but it does appear in screenshots |
| `Terrain.cs:66-67,747-748` — `AmbientShare = 0`, `DiffuseShare = 1` defaults | the neutral structure when the graph did not resolve; printed (`:610`) |
| `Terrain.cs:61` — `Exposure = 1f` | multiplicative identity, i.e. the allowed neutral default |
| `Water.cs:66-70` — one-grid-width water margin | declared at `:66-68` and printed at `:78`; the engine ocean is unbounded (`water_ocean.fx:1047` camera-centred patch) |
| `SoftwareRasterizer.cs:12` — background `(140,173,209)` | same viewer clear colour as `Dx12Viewer.cs:218`; needs the P2-4 omission, then fine |
| `RdmMesh.cs:108-233` — descriptor-driven vertex layout, `2·b/255−1` packed vectors, index element type 3 | **engine-derived**: `PROP-MODELS.md` §4.4 (semantic/storage/interpretation/count, strides 24/32, byte-exact example) |
| `PropDescriptor.cs:27-80` — `.prp` pseudo-XML tokeniser and element names | **engine-derived**: `FUN_141f05280` / `FUN_141ca9ff0` read these exact keys (`PROP-MODELS.md` §3.3, `ENGINE-PROP-SHADING.md` §12) |
| `EngineQualitySettings.Load` (`:118-164`) — LOD/tier parsing | **engine-derived**: `enginesettings/default.xml` fields + the `FUN_141e50380` distance rule cited at `:33-39,68-76` |
| `EngineQualitySettings.CompiledDefaultLodDistances` (`:46`) — `20/60/140/200/400` | cited to `0x141C720F0`; used only when the document is absent |
| `AmbientSettings.cs:289-313` — `Evaluate` clamps `t` at the ends | the engine does not clamp `f` (`ENGINE-LIGHTING.md` §2); clamping is a guard against the engine's own out-of-range read. Keep, note it |

---

## 5. UNKNOWN — could not prove, do not fill in

| question | what was tried | state |
|---|---|---|
| the value of `cExposureBuffer[0]` (the engine's brightness normaliser) | only the consumer is proven (`posteffect_aa_bloom.fx:409-413`); no doc or config field carries it | **UNKNOWN** → neutral `1` + `RenderOmission` (P0-4) |
| the absolute sea level / whether the ocean plane is exactly `y = 0` | `cMtxOceanWorld` places the grid (`water_ocean.fx:86`) but its height offset was not recovered; `y = 0` is used as the reflection mirror (`ENGINE-WATER.md` §7 B3, `constants.fxh:235`) and as the shadow ground plane (`ENGINE-SHADOWS.md:292`) | **INFERRED** — `Terrain.cs:755 seaLevel = 0f` and `Dx12Viewer.cs:700-708` are consistent with the mirror but not independently proven |
| `GritMap2`/`SlushMap` int16 → `.r`/`.g` coverage | `ENGINE-TERRAIN-SURFACE.md` §5.4 / §11: 64×64 blocks, 8 and 4 int16 words measured, word→(texel, channel) not recovered | **UNKNOWN** → keep the cliff/grit omission (P0-6) |
| `cWaterQuality`, `cGridLen`, `cDisplacementScale` | `ENGINE-WATER.md` §8.7 | **UNKNOWN** → the water chain stays an omission |
| `cGammaAdjust` (the final `GammaAdjust` of the post chain) | `ENGINE-ATMOSPHERE.md` §4.2: not in `enginesettings/default.xml` | **UNKNOWN** → identity, and the viewer does not apply it |
| whether the ambient tier vector at `settings+0x198` is ever copied into `+0x90` | `EngineQualitySettings.cs:36-38` states it is open | **UNKNOWN** — the LOD choice is unaffected (both give the same table) |
| the `EngineQualitySettings` tier *names* | see P1-12 | **INFERRED** from the LOD numbers |

---

## 6. Reproduction

```powershell
$game = "C:\Program Files (x86)\Steam\steamapps\common\Anno 1800"
$out  = "$env:TEMP\opencode\inv-audit"

# 156 shipped shader sources (89 .fx + 67 .fxh)
tools\RdaConsole\bin\x64\Release\net10.0\RdaConsole.exe extract $game "data/shaders/fx"      $out\shaders
tools\RdaConsole\bin\x64\Release\net10.0\RdaConsole.exe extract $game "data/shaders/include" $out\shaders

# the values quoted above
Select-String $out\shaders\data\shaders\include\functions_terrain.fxh   -Pattern "UncompressTintColor|BlendSplat|cGritTilingRec|cCliffSlope"
Select-String $out\shaders\data\shaders\include\functions_pbr_lighting.fxh -Pattern "EnvIrradiance|0.30, 0.37, 0.40"
Select-String $out\shaders\data\shaders\fx\posteffect_aa_bloom.fx      -Pattern "ToneMappingLite|cExposure|cToneMappingEnabled"
Select-String $out\shaders\data\shaders\fx\water_ocean.fx               -Pattern "baseWaterColorDeep|viewDepthRange"
Select-String $out\shaders\data\shaders\fx\terrain_baking.fx            -Pattern "clip\(coverage|BlendSplat|texCoord.y = -"

tools\RdaConsole\bin\x64\Release\net10.0\RdaConsole.exe extract $game "data/config/engine/ambientsettings/local" $out\amb
tools\RdaConsole\bin\x64\Release\net10.0\RdaConsole.exe read    $game "data/config/engine/material_sets/terra_01.xml" $out\mat\terra_01.xml
tools\RdaConsole\bin\x64\Release\net10.0\RdaConsole.exe read    $game "data/config/engine/enginesettings/default.xml" $out\mat\enginesettings.xml
```

No file under `src\`, `docs\` (other than this one) or any depended-on tool was modified. No debugger
was attached. Extracted shaders stay in `%TEMP%`.
