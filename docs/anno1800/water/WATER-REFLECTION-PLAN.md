# Planar reflection: what the engine does, and the plan to port it

Game: 1800        Topic: water
Status: current
Last verified: 2026-11-12 (doc)
Supersedes: -        Superseded by: -

Date: 2026-11-12. Status: **not implemented**; this is the plan with the evidence that exists, so the
port starts from measured facts instead of a guess. Anno 1800 only.

## 1. What the engine does

From the shipped source and the capture inventory:

| piece | evidence |
|---|---|
| The reflection is a **separate run** of the scene, not a screen-space effect | `anno-editor-trunk/work/INVENTORY-1800.md` pass list: "22–26 Reflections: model, prop, terrain, cloth, particle", run 6, `RT774` + `DT775`; run 7 is `water_reflection.fx` |
| The run draws into `RT_REFLECTION_MAP_COLOR` + `RT_REFLECTION_MAP_DEPTH`, then a post pass softens it | `water_reflection.fx` (full file): `cTexture0` = the colour map, one `cMipMapLevel`, 10 point taps with a 2-texel upward shift and a downward smear (1, 2, 4, 7, 10 texels), RGB averaged over taps with `alpha >= 0.001`, alpha averaged over all 10 |
| The water samples it with the **main camera's** view-projection, with the lookup point's Y negated | `water_ocean.fx`: `output.PositionReflectTS = MUL(float4(PosWS.x, -max(0, PosWS.y), PosWS.z, 1), cMtxViewProjTex)` (vertex), then `:413-414` divide by `.z` |
| Water-side use | `water_ocean.fx:413-429`: `reflectionCoord = positionReflectTS.xy + normal.xz * reflectionOffsetFactor`; a depth-sampled offset `(0, saturate(dot(cCamDirection.xz, normal.xz)) * 0.5 * reflectionDepth)`; `DecompressLDR`; `planarReflection = |normal.y|^(1 + roughness * 32)`; `reflectionMapAlpha = min(0.9, reflectionMap.a * planarReflection) * (reflectHorizonFactor * 0.4 + 0.6)`; `reflectionColor = lerp(reflectionSky, reflectionMap, reflectionMapAlpha)` |
| Resolution and format | **full back-buffer size**, `R16G16B16A16_FLOAT` + `D32S8_TYPELESS` depth, **3 mips** (measured; `cScreenReflectResFactor` 0.5 is the SSR chain, not this) |
| Mips | the water samples the **raw** map at LOD `roughness` (1.0..2.25); the blur writes a **separate temp target** that no draw in the captured frame samples |

**The open question, settled from the capture and the exe** (`docs\anno1800\water\ENGINE-REFLECTION.md`;
capture frame 100367 events 16115 / 16710 / 16669 / 16681, read with `tools/rdc/rd_event.py`):

| fact | value |
|---|---|
| reflection draws | **109**, events 16115..16656, all into one `R16G16B16A16_FLOAT 3840x2160` target + `D32S8` depth |
| what they draw | **terrain only** in this frame — every draw uses the same pixel-shader variant (RenderDoc `ResourceId::1734`), no hull/domain stage |
| the camera | `cCamPosition.y` = **-42.6019974** vs the main pass's **+42.6019974**; `cCamLookAt.y` likewise negated; `cMtxView` row 1 negated |
| **decisive** | `cbTerrainRenderParams` — including `cTrnIslandMatrix0`, the island→world matrix — is **identical** in both draws, so there is **no `-1` scale on Y in the geometry**: it is a **mirrored camera**, not mirrored geometry |
| the mirror plane | exactly **y = 0** (the eye is exactly negated) — the engine's sea level |
| another field | `cbCamera` carries `cMtxViewProjUnmirrored`, measured in the reflection draw as the same camera with the Y row un-negated — it exists only because the camera is mirrored |
| the projection | **oblique-clipped at the water plane** (INFERRED from the constants: `ndc.z = (-0.9783581*y + 0.2084579*z - 42.5861282) / z`); the code that builds it was not located |
| `water_reflection.fx` | two draws of 6 vertices (events 16669, 16681), `cMipMapLevel` **0** and **1** — but see the correction below |
| targets | `RT_REFLECTION_MAP_COLOR` (774) `R16G16B16A16_FLOAT` **3840x2160, 3 mips**; `RT_REFLECTION_MAP_DEPTH` (775) `D32S8_TYPELESS`, read as `Texture2D<float>`; `RT_REFLECTION_MAP_TEMP` (776) `R16G16B16A16_FLOAT` 3840x2160, 3 mips |
| the blur | 2 x `DrawInstanced(6)` into **776**, `cTexture0` = 774, `cMipMapLevel` is root constant **12** |
| **correction** | **the water samples the RAW map (774)**; the blur writes 776 and **no draw in this frame samples 776** |
| `cScreenReflectResFactor` 0.5 | **not** this target — it belongs to the half-res screen-space chain (targets 417-422 at 1920x1080) |

**Pass order** (exe): `DefineRenderPassIO` (`0x141c389b0` → `0x141c3d9f0`) registers **pass 8 five times** in
this order: **model (stage 0) → prop (2) → terrain (1, `TerrainReflectionPassCallback` `0x141c39500`) →
cloth (5) → particle (10)**. Terrain submits scene groups 3 and 4 with techniques 7/8. The target is chosen
by the *technique* (`RenderTarget = RTT_REFLECTION`), not by a "begin pass" call.

Earlier readings that this corrects: the planar map is **full resolution** (not 0.5x); the water reads the
**raw** map; and "mirror the geometry / negate world Y" is **falsified** — port the **camera mirror** plus
the oblique near plane and the double-sided CW/CCW state blocks (`terrain.fxh:2296-2297`).

## 2. Port plan (each step separately verifiable)

1. **Reflection target**: `R16G16B16A16_FLOAT` at the **client size** (full back buffer) with 3 mips,
   plus a `D32S8` depth target, plus the temp colour target the blur writes. Sizes come from the client;
   `cScreenReflectResFactor` does **not** apply to this pair.
2. **Reflection run**: draw the opaque content with the **mirrored camera** — eye and look-at with
   `y → -y`, the view matrix's second row negated, `cMtxViewProjUnmirrored` kept — and an
   **oblique near plane at y = 0**. `cbTerrainRenderParams` stays *unchanged* (this is what falsifies
   the "mirror the geometry" reading). Culling follows the sign flip (`terrain.fxh:2296-2297` draws
   both). The viewer already has the draw loops, so this is a second recording with a mirrored camera.
3. **Soften pass**: port `psWaterReflection` verbatim (10 point taps, the 2-texel shift, the
   `alpha >= 0.001` RGB average, alpha over all taps) into `Shaders/WaterReflection.hlsl`, two draws
   (`cMipMapLevel` 0 and 1, root constant 12) into the temp target. The water then samples the **raw**
   map — the engine's own frame does not read the blurred one.
4. **Water binding**: bind the **raw colour map** and the reflection depth at two new t-registers,
   compute `positionReflectTS` in `WaterPS` from the surface point exactly as `:413-429` does, and
   replace `reflectionColour = reflectionSky` with the shipped `lerp(reflectionSky, reflectionMap, alpha)`.
5. **Print**: the full-resolution target, the three mips, that the blur target is built but not sampled
   (the engine's frame does not sample it either), and anything not bound. The engine also crops the
   map to the water area; the viewer can skip the crop and say so.

## 3. What must not happen

- Do not substitute a screen-space reflection or a cube-map reflection for the engine's mirrored-camera
  run, and do not "mirror the geometry" instead: the capture proves the camera is mirrored and
  `cbTerrainRenderParams` is unchanged (`ENGINE-REFLECTION.md` §1).
- Do not fake the water-side depth offset: it reads the reflection depth, which the run must produce.
- No reflection where the water is not drawn (the map's alpha is the water mask; `min(0.9, ...)` is
  the engine's clamp, not the viewer's).

## 4. Acceptance

- A frame at a low camera angle shows the island mirrored in the sea, with the reflection shrinking
  with distance and breaking up on wave slopes.
- A/B: `ISLAND_NO_WATER_REFLECTION=1` (diagnostic) removes it; the frame diff is confined to water.
- Whole-population gate re-run (301 islands) with the same exit-code and DX12 columns as the surf gate.
