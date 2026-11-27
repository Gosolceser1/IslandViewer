# Document corrections — 2026-11-13B: the waterfall particle pass exists

Game: 1800        Topic: audit
Status: current
Last verified: 2026-11-13 (mtime)
Supersedes: -        Superseded by: -

Purpose: several delivery documents still said the viewer cannot draw particles or waterfalls. A
waterfall particle pass now exists, so those claims were corrected in place, dated, with the superseded
text kept (per `AGENTS.md` §"Decompiling rules" rule 10: an earlier document is a lead, and a claim is
demoted, never deleted). This file is the ledger of those corrections; the sibling ledger
`docs/audit/CORRECTIONS-2026-11-13.md` covers reverse-engineering claims.

Every fact below was re-established **from the source at the time of the edit**, not from another
document. Labels follow `AGENTS.md` §"Decompiling rules" rule 7: **CONFIRMED** (the shipped code or data
agrees), **INFERRED**, **NOT FOUND** (with the scan named).

## 0. What the pass actually does, verified in source

| # | fact | evidence | label |
|---|---|---|---|
| 0.1 | One scene record per placed emitter: `WaterfallScene.Load` walks every static placement, resolves each GUID through every shipped `assets.xml` (`IslandAssetIndex.ReadMatching(stream, "waterfall")`) to a `.cfg`, then every `PARTICLE` entry to its `.rdp`, applying the placement's `Position`/`Direction`/`Scale` and the emitter's `Offset`/`Rotation`/`TransformScale`/`Colour`/`Alpha`/`TimeScale` | `src/IslandEditor.Viewer/Water/WaterfallScene.cs:63-195` (per-emitter construction `:157-191`) | CONFIRMED |
| 0.2 | Five baked textures per distinct `.rdp`: position, rotation, scale, colour, born — `width = FrameCount`, `height = ParticleCount`, column = frame, row = particle, sample `(c − start) mod FrameCount`, colour and scale zeroed outside the life, born row `(material, j/N, lifetime, 255)` | `src/IslandEditor.Viewer/Water/WaterfallTextures.cs:26-33` (shape), `:59-159` (build), `:147-156` (born) | CONFIRMED |
| 0.3 | World→texture position mapping is **`(world − Center) / Extent`**, mapped to 0..1 by `·0.5 + 0.5`; the shader inverts it with `(sample*2 − 1) * Extent + Center` | viewer: `WaterfallTextures.cs:107-116`; shader: `src/IslandEditor.Viewer/Shaders/Waterfall.hlsl:72`; shipped rule: `reference/shaders/1800/data/shaders/include/functions_particle.fxh:601-608` (`centerOS = (positionSample.xyz*2−1) * ParticleExtents; centerOS += ParticleCenter`) | CONFIRMED |
| 0.4 | One `DrawInstanced(6, ParticleCount)` **per emitter**, no vertex buffer, no index buffer; the quad is built from `SV_VertexID` | `src/IslandEditor.Viewer/Passes/WaterfallPass.cs:166-173` (loop and `DrawInstanced(6, …)` at `:172`), `Shaders/Waterfall.hlsl:59-127` | CONFIRMED |
| 0.5 | Bindings per stream: t0 position, t1 rotation, t2 scale (+material in `.w`), t3 colour, t4 born, t5 authored atlas, t6 one `(u0,v0,du,dv)` texel per material | `WaterfallPass.cs:92-123` (`WriteStream`), `:240-251` (SRV creation), `Shaders/Waterfall.hlsl:31-40` | CONFIRMED |
| 0.6 | Draw state: standard alpha blend, `CullNone`, depth test on, depth write off, `LESS_EQUAL`; facing `R16G16B16A16_FLOAT` colour + `D32_Float` depth | `WaterfallPass.cs:64-75` (PSO), `:273-281` (depth state) | CONFIRMED |
| 0.7 | Frame position: after the ocean (`_water.Draw`), the river ribbons (`DrawRivers`) and the transparent props (`DrawProps(decalPass: true)`), before eye adaptation — the engine's "Particles After Transparent" | `Rendering/Dx12Viewer.Frame.cs:611, 625, 641, 646-647`, comment `:643-645`; `docs/anno1800/water/ANNO1800-WATER.md` (old ENGINE-WATERFALLS §6.3) | CONFIRMED |
| 0.8 | Diagnostic env vars: `ISLAND_NO_WATERFALLS=1` skips the whole pass (frame A/B), `ISLAND_WATERFALL_NODEPTH=1` disables the depth test | `Rendering/Dx12Viewer.Waterfalls.cs:28-32`; `Passes/WaterfallPass.cs:277` | CONFIRMED |
| 0.9 | Measured contribution: the pass changes 3,919 pixels (0.86 % of the frame) on `colony01_c_01`, one waterfall-shaped cell at 39 % | `docs/anno1800/water/ANNO1800-WATER.md (old ENGINE-WATERFALLS):662-667` (a run recorded there, not re-run for this document) | CONFIRMED (as recorded) |
| 0.10 | Only waterfall particle pass in `src/`: no other class draws a particle system | search for `ParticlePass` and `DrawParticles` over every `.cs` in `src/` → the only hits are `WaterfallPass` and its call sites | CONFIRMED |

### Shader-side rules these reproduce (already proven, re-read for this ledger)

| # | shipped rule | evidence | label |
|---|---|---|---|
| S.1 | `FetchPositionData`: `centerOS = (sample.xyz*2−1) * ParticleExtents + ParticleCenter` | `functions_particle.fxh:594-611` (`mad` at `:601`, `*= ParticleExtents` at `:605`, `+= ParticleCenter` at `:608`) | CONFIRMED |
| S.2 | `FetchRotationData`: `rotation = sample*2−1` — a **quaternion**, consumed by `RotateWithQuaternion`, which uses `.w` | `functions_particle.fxh:615-624` (`mad(rotationSample, 2, −1)` at `:621`); `functions.fxh:298-306` (`result = p + 2·cross(q.xyz, cross(q.xyz,p) + q.w·p)`) | CONFIRMED |
| S.3 | `FetchScaleDataAndMaterialID`: `scale = sample.xyz * ParticlePerInstanceScaleMax` — the `.cfg`/`.rdp` `MaxScale` is that per-config maximum; `materialID = sample.w * 256.0` | `functions_particle.fxh:638-651` (`scale = scaleSample.xyz` `:643`, `*= ParticlePerInstanceScaleMax` `:646`, `materialID = scaleSample.w * 256.0` `:650`); the field value comes from `P+0x10` = `MaxScale` (`docs/anno1800/water/ANNO1800-WATER.md` (old ENGINE-WATERFALLS §3.5-3.6)) | CONFIRMED |

This settles what the observed **255 byte** in the scale stream is: the per-axis normaliser
(`byte/255` = 1.0), not `MaxScale`. That is why the two numbers differ in every one of the 20 shipped
waterfall `.rdp` documents.

## 1. Corrected claims, one row each

| # | document | old text (superseded) | new text | evidence | label |
|---|---|---|---|---|---|
| 1 | `docs/anno1800/rendering/RENDERING-DELIVERY-STATUS-2026-11-12.md:37` | "**`.rdp` (particles) unread**" in the vegetation/props/animation status row | struck through; row now says the waterfall `.rdp` subset is read and drawn, and the other particle families still have no consumer | §0.1-0.7 above | CONFIRMED |
| 2 | same file `:50-52` | "**Particles (`.rdp`) are unread by the viewer** (`DELIVERY-PROPS`), so the 831 particle paths have no consumer at all — including the effects behind the **4,765 waterfall placements** … The waterfall geometry and placement data exist; what draws them does not." | "**Waterfall particles (`.rdp`) are read and drawn — corrected 2026-11-13.**" plus the chain (scene → textures → pass → draw) and the named remaining gaps (soft-particle fade, shadow multiply, night darkening, `ColorBoost`, scattering, the `.rdm` mesh); the old paragraph is kept verbatim under "Superseded text (2026-11-12)" | `WaterfallScene.cs:63-195`, `WaterfallTextures.cs:59-159`, `WaterfallPass.cs:92-173`, `Waterfall.hlsl:59-147`, `Dx12Viewer.Frame.cs:611,625,641,646`, `docs/anno1800/water/ANNO1800-WATER.md (old ENGINE-WATERFALLS):662-667` | CONFIRMED |
| 3 | `docs/anno1800/water/ANNO1800-WATER.md (old WATER-ANIMATION-SPEC-2026-11-12):109-110` (§1.7) | "**What the viewer does**: nothing — no particle pass, no waterfall mesh; reported as `RO-WATER` per island (measured: 21 visual objects on `moderate_l_01_river_01`)." | "**What the viewer does (corrected 2026-11-13): the particle side is implemented, the mesh side is not.**" plus the resolution chain, the `(world − Center)/Extent` mapping and its shader inverse, the quaternion decode, the bindings t0-t6, one `DrawInstanced(6, ParticleCount)` per emitter, its place in the frame, the draw state, the measured A/B, and a second bullet listing the still-true gaps; old text kept under "Superseded text (2026-11-12)" | `WaterfallScene.cs:63-195`; `WaterfallTextures.cs:59-159,107-116`; `Waterfall.hlsl:72,74,59-127`; `WaterfallPass.cs:92-123,166-173,64-72`; `Dx12Viewer.Frame.cs:643-646`; `functions_particle.fxh:601-608,615-624`; `functions.fxh:298`; `docs/anno1800/water/ANNO1800-WATER.md (old ENGINE-WATERFALLS):662-667` | CONFIRMED |
| 4 | same file `:154-157` (§1.7 correction of 2026-11-12) | "only a `.rdp` particle system would, and its semantics are not recovered" | the mesh conclusion stands, but a dated note says the `.rdp` semantics **are** recovered (`docs/anno1800/water/ANNO1800-WATER.md` (old ENGINE-WATERFALLS §3)-§6) and the pass is implemented | `docs/anno1800/water/ANNO1800-WATER.md` (old ENGINE-WATERFALLS §2.2) (`FUN_141edac80` reader), §3 (`FUN_141edb0f0` texture build), §4 (`FUN_141edba50` rotation), §6 (the draw) | CONFIRMED |
| 5 | same file `:171` (port-order table, step 9) | "`.rdp` particle pass … spray/foam streams draw" (no status) | acceptance cell now reads "— **done 2026-11-13**" with the implementing files and the A/B | as row 3 | CONFIRMED |
| 6 | same file `:373-375` ("Not next") | "Not next (no evidence exists to port): waterfalls (`waterfall_*.cfg` / `.rdp` particle streams are not in any capture …)" | text kept; a dated note says the waterfall **particle** item is superseded (recovered from the exe + shipped `particle.fx`, not from a capture), while the capture statement itself stands; splashes/`underwater.fx`/`cPropBlurredVisibilityTex` remain not next | `docs/anno1800/water/ANNO1800-WATER.md` (old ENGINE-WATERFALLS §2)-§6 | CONFIRMED |
| 7 | `docs/anno1800/water/ANNO1800-WATER.md:79` (row 20) | "read and counted (`Program.Viewer.cs:342-352`), `RO-WATER` printed; **no tessellation, no mesh, no pass**" | struck through and replaced by the current chain: `RiverMesh.cs:36-166` ribbon, `Dx12Viewer.Frame.cs:625` `_water.DrawRivers`, `RiverFlowMap.cs:144-226` flow map; **coastlines stay undrawn**; class cell now "C for coastlines only" | `src/IslandEditor.Viewer/Water/RiverMesh.cs:36-166`; `Rendering/Dx12Viewer.Frame.cs:625`; `Water/RiverFlowMap.cs:144-226` | CONFIRMED |
| 8 | `docs/anno1800/water/ANNO1800-WATER.md` §2 tally and §3 trace block | "**C (5):** … splines." and `splines  parsed -> no mesh  (no pass)` | tally gets a dated correction paragraph; the §3 line now reads "parsed -> ribbon mesh + flow map, drawn by the ocean pass (was "no pass", 2026-11-13)" | as row 7 | CONFIRMED |
| 9 | `docs/anno1800/water/ANNO1800-WATER.md` (no row existed) | — (the audit simply had no waterfall/particle row, which read as "absent") | new **row 21** "waterfall particle streams (`.rdp`)": class "delivered on the islands measured", with reader, uploader, pass, frame position, shipped shader evidence, and the open items | §0.1-0.9 above | CONFIRMED |
| 10 | `docs/anno1800/water/ANNO1800-WATER.md` (new §11) | — | dated §11 "the waterfall/particle side is no longer absent": the four-row old→new table for this document, and the statement that no §2 water row changes because the water surface's own inputs are untouched | §0 above; `WaterfallPass.cs:92-173` | CONFIRMED |
| 11 | `docs/anno1800/water/ANNO1800-WATER.md (old WATERFALL-EFFECT-DATA):8-11` | "**No waterfall renderer exists yet**; this document is about the data only." | struck through and superseded-dated: the renderer exists (`WaterfallTextures.cs` + `WaterfallScene.cs` + `WaterfallPass.cs` + `Waterfall.hlsl`), and the two rows that were UNKNOWN here are settled | as row 3 | CONFIRMED |
| 12 | same file `:130` (§3 row `MaxScale`) | "the largest particle size in the document … whether the renderer multiplies the normalised scale by it is **UNKNOWN**" | "**the per-config maximum particle size** (`ParticlePerInstanceScaleMax`) … the factor the normalised scale texel is multiplied by: `scale = sample.xyz * MaxScale`"; the old observation kept struck through, with the 255-byte explanation | `functions_particle.fxh:638-651`; `docs/anno1800/water/ANNO1800-WATER.md` (old ENGINE-WATERFALLS §3.5-3.6) | CONFIRMED |
| 13 | same file `:139` (§3 row `T_Scales`) | "3 bytes per sample: one per axis, `byte / 255` … the multiplication by `MaxScale` is unproven" | `byte / 255`, **then multiplied by `MaxScale`**: `scale = sample.xyz * MaxScale`; world size `(byte/255)·MaxScale·emitterScale` | `functions_particle.fxh:643,646`; `docs/anno1800/water/ANNO1800-WATER.md` (old ENGINE-WATERFALLS §3.6) (`:319-321`) | CONFIRMED |
| 14 | same file `:138` (§3 row `T_Rotations`) | "3 bytes per sample … **UNKNOWN** (§6)" | three **half-angles** `h = byte·π/255`, byte 0 → X / 1 → Y / 2 → Z, all negated, `q = qY(−2h1)·qZ(−2h2)·qX(−2h0)`, stored `(x,y,z,w)·0.5+0.5` in `R8G8B8A8_UNORM` | CPU decode `FUN_141edba50` `0x141edbb06…0x141edbc3x` and the unique composition (`docs/anno1800/water/ANNO1800-WATER.md` (old ENGINE-WATERFALLS §4.1)-§4.2); consumer `functions_particle.fxh:615-624` → `functions.fxh:298` | CONFIRMED |
| 15 | same file §6, `T_Scales` bullet | "Whether the renderer uses `byte/255` alone or `byte/255 × MaxScale` is **UNKNOWN**; the reader exposes the normalised value and the shipped `MaxScale` separately and never multiplies them." | "**CONFIRMED 2026-11-13: `byte/255 × MaxScale`**", with the shipped line, the `P+0x10` fill and the worked `waterfall_bottom_flow` example (255 axis = 0.869222 world units before the emitter scale); the reader keeping them separate is explicitly still its contract | `functions_particle.fxh:638-651`; `docs/anno1800/water/ANNO1800-WATER.md` (old ENGINE-WATERFALLS §3.5-3.6) | CONFIRMED |
| 16 | same file §6, `T_Rotations` bullet | "three bytes per sample, and **the mapping is UNKNOWN** … Candidates rejected: a normalised direction … and three Euler angles in `1/256` turns" | the confirmed half-angle/quaternion rule, the full evidence chain, and the old paragraph kept as "Superseded (2026-11-12)" — including the note that **both old rejections were correct** and are consistent with the half-angle answer | as row 14 | CONFIRMED |
| 17 | same file `:201` §6 heading | "Colours, scales and the UNKNOWN rotation stream" | "Colours, scales and the rotation stream (rotation was UNKNOWN until 2026-11-13)" | as row 14 | CONFIRMED |
| 18 | same file `:333` §9 items 1, 4, 6 | "`T_Rotations` encoding … meaning not established"; "`T_Scales` → world size relation … undecided"; "No engine function was traced for `.rdp`" | items 1 and 4 struck through and marked **RESOLVED 2026-11-13 — CONFIRMED** with the same evidence; item 6 corrected: the reader is `FUN_141edac80` and the texture builder `FUN_141edb0f0`, so the baked tracks **are** replayed (only a runtime re-simulation layered on top stays unevidenced). Items 2, 3, 5, 7-10 are untouched and still open | `docs/anno1800/water/ANNO1800-WATER.md` (old ENGINE-WATERFALLS §2.2)-§4 | CONFIRMED |

Nothing else in those four documents was changed, and no claim was deleted: each superseded passage is
still readable, quoted or struck through, with the date of the correction. Line numbers in the "document"
column are the lines **as they stand after the edit**, except where a range is unchanged (`:37`,
`:50-52`, `:79`); the quoted old text identifies each row independently of them.

## 2. Still open after this correction (do not read as delivered)

1. **The waterfall draw was not gated over the population.** One A/B on one island is a smoke check, not
   the all-island gate of `AGENTS.md` §"Test the whole population"; the pass itself has no per-island
   CSV yet.
2. **Look terms omitted in the particle shader**, each listed in `docs/anno1800/water/ANNO1800-WATER.md (old ENGINE-WATERFALLS):636-637`
   (port-plan items 13-14, both `O`): soft-particle depth fade (`SoftParticlesEnabled 1` in
   `waterfall_01.cfg`), shadow-map multiply (`ReceiveShadows 1`), night darkening (`DarkenAtNight 1`),
   `ColorBoost`, and the scattering term. `Shaders/Waterfall.hlsl` reads none of them.
3. **`Additive` is plumbed but inert.** `WaterfallPass.cs:232` writes `slot[33] = emitter.Additive`, the
   HLSL declares `emitterFlags.y` (`Waterfall.hlsl:28`) and never branches on it, and the PSO has one
   fixed alpha blend (`WaterfallPass.cs:66`). Harmless on the shipped data — every waterfall material is
   `Additive 0` (`docs/anno1800/water/ANNO1800-WATER.md (old ENGINE-WATERFALLS):521`) — but a config with `Additive 1` would draw as alpha.
4. **The born table is uploaded (t4) and never sampled** (`Waterfall.hlsl:35`); the phase comes from
   `frac(SceneSeconds / loop)` instead (`WaterfallPass.cs:209-219`, printed as `RO-WATERFALL
   waterfall.clock`).
5. **Emitters whose `.rdp` path does not contain "waterfall" are skipped without a log line**
   (`WaterfallScene.cs:140-143`) — e.g. duckweed/fountain streams a config may also play. That is a
   silent skip, not a printed omission.
6. **The waterfall mesh family is still drawn by no pass** (`waterfall_01.rdm`,
   `animated/waterfall_01.cfg`); the placements behind the island waterfalls are particle-only
   (`WATER-ANIMATION-SPEC` §1.7), so this is a different asset family, not a gap in the same effect.
7. **Stale text outside the four corrected documents, left untouched on purpose** (this task was scoped
   to documentation): two source comments still say there is no particle pass —
   `src/IslandEditor.Sequence/IslandFileAudit.cs:148` ("the viewer still has no particle pass") and
   `src/IslandEditor.Sequence/IslandReferenceAudit.cs:288` ("the viewer has no particle pass") — plus
   `src/IslandEditor.Viewer/App/Program.Viewer.cs:371-374` ("the draw itself is not implemented yet") and
   `:416-417` ("the placed water splines … are still drawn by no pass"). Also
   `src/IslandEditor.Sequence/WaterfallEffect.cs:553` still calls the `MaxScale` multiplication UNKNOWN,
   contradicted by S.3 above. These are code comments; they need their own change and a build.

## 3. How to re-verify

```powershell
# source facts (no build needed)
Select-String -Path src/IslandEditor.Viewer/Rendering/Dx12Viewer.Waterfalls.cs -Pattern "ISLAND_NO_WATERFALLS|DrawInstanced|Upload2D"
Select-String -Path src/IslandEditor.Viewer/Passes/WaterfallPass.cs          -Pattern "DrawInstanced|WriteStream|DepthWriteMask"
Select-String -Path src/IslandEditor.Viewer/Shaders/Waterfall.hlsl           -Pattern "positionSample|rotationTexture|scaleSample"

# shipped shader rules
Select-String -Path reference/shaders/1800/data/shaders/include/functions_particle.fxh -Pattern "FetchPositionData|FetchRotationData|FetchScaleDataAndMaterialID|ParticlePerInstanceScaleMax"

# the frame A/B (needs a run against the real <game>\maindata)
IslandViewer.exe <island> --target 314,8,404 --distance 25            # baseline
$env:ISLAND_NO_WATERFALLS = "1"; IslandViewer.exe <island> --target 314,8,404 --distance 25
# expect: "water    waterfall draw: skipped (ISLAND_NO_WATERFALLS=1 diagnostic)" and a pixel diff
```
