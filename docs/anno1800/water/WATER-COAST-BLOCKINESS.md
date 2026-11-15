# The blocky shallow-water edge — cause, the exact shader change, and the engine's coast terms

Game: 1800        Topic: water
Status: current
Last verified: 2026-11-13 (doc)
Supersedes: -        Superseded by: -

Date: 2026-11-13. Game: Anno 1800. Scope: `cWaterInfoMap` sampling and the coast/foam terms of the
ocean surface pass (`Shaders/Water.hlsl` in `src/IslandEditor.Viewer`).

**Nothing in `src/` was changed.** This is the analysis plus the patch text; the shader edit is in §2.3
and is three lines of HLSL plus the constants it needs.

## 0. Verdict in one paragraph

The blockiness is **ours, not the data**. The shipped grid resolution is exactly what the engine uses
(2 WS per cell, on the same world-aligned lattice — §3), so the 384×384 grid over the 768 WS island is
not the cause. The cause is that our `WaterInfo` **texel-fetches** the map (`Texture.Load`, point, no
filtering) while the engine **bilinearly samples it with a clamp sampler**
(`functions_water.fxh:51` = `SAMPLETEXTURE2D_LOD(cWaterInfoMap, cLinearClampSampler, …)`, and
`defines.fxh:150` makes that `SampleLevel`), and that our out-of-grid branch invents a value the engine
never produces: the engine's map is a **session-wide grid, pre-filled with `(r,g,b,a) = (1,1,0,0)`**
(`0x141d18d70`, fill dword at `0x141d18dd4`), into which each island copies only the cells its
**layer bitmask** marks (`0x141d19000` gated at `0x141d19126` by `0x141dd9610`). There is no
"no cell" case in the engine. Our branch returns `(1,0,0,0)`, i.e. it also zeroes the coast-wave term
`g`, and our flow map has no background at all (it clamp-repeats the island's border).

## 1. How the engine samples `cWaterInfoMap`

All four channels come from one texture fetch (`functions_water.fxh:45-52`):

```hlsl
float4 GetWaterInfos(in float3 positionWS)
{
	// WaterInfoData: Depth			Water depth (distance to the seabed) / wave-height (small/large wave-set choice)
	//				  Waves			Coast waves
	//				  Beach			Beach vs cliffs on coast
	//				  Foam			Static foam
	return SAMPLETEXTURE2D_LOD(cWaterInfoMap, cLinearClampSampler, positionWS.xz * cWaterInfoCoord, 0);
}
```

| property | shipped behaviour | evidence |
|---|---|---|
| sampler type | **linear min/mag/mip, clamp address** — `DEFINESAMPLER(cLinearClampSampler, LINEAR, CLAMP, NEVER, s3)` | `include/constants.fxh:353`; `include/defines.fxh` `DEFINESAMPLER` block (`constants.fxh:353` is the declaration, the macro is in `defines.fxh`) |
| the fetch itself | `SAMPLETEXTURE2D_LOD(...) → Texture.SampleLevel(Sampler, Coords, MipLevel)` — **bilinear, mip 0, no point fetch** | `include/defines.fxh:150` (contrast `defines.fxh:160`, `TEXELFETCH2D` = `Load`, documented as "without any filtering") |
| coordinate mapping | **no matrix**: `positionWS.xz * cWaterInfoCoord`, a world→UV scale carried in `cbWater` | `functions_water.fxh:51`, `include/constants_water.fxh:23` (`float2 cWaterInfoCoord`) |
| what the scale is | `1 / cbPerFrame.cTerrainSize.zw` in **9/9** captured frames — `1/2048` or `1/2368`, i.e. the reciprocal of the **session** world size, not of an island | `docs/audit/CAPTURE-WATER-EVIDENCE.md:282,303`; `docs/audit/CAPTURE-CROSSREF-1800.md:97,122` |
| texture format / size | single mip, format id **6** = `R8G8B8A8_UNorm`, dims = `*(terrain+8)/2` × `*(terrain+0xc)/2` — 1184×1184 for a 2368 WS session, i.e. **2 WS per cell** | `0x141d193b0` (`MOV dword [RSP+0x58],0x6` at `0x141d19444`), `0x141d18d70` (`0x141d18dab-0x141d18db1`: `MOV EAX,[RDX+8]` / `SAR EAX,1`) |
| edge behaviour past the map | clamp: the border cell repeats forever | same `:51` + `constants.fxh:353` (`CLAMP`) |
| is there a "past the island grid" case? | **No.** The map is one session-wide grid. `0x141d18d70` sizes it from the terrain and **fills every cell** with one dword; `0x141d19000` then blits each island's `WaterInfos` cells into it, gated per cell by a bitmask | `0x141d18d70` + `0x141d18dd4`/`0x141d18e2e`; `0x141d19000` + `0x141d19126`/`0x141d1912d` |
| is the ocean bounded? | No — the shipped sea is a patch cascade in world space, blended to a perlin height field past 320 WS; nothing clips it to an island | `water_ocean.fx:83-86` (per-patch `cMtxOceanLocal` → `cMtxOceanWorld`), `:135-136` (`PATCH_BLEND_BEGIN/END`), `:151` |

The 5-tap depth average in the vertex shader is the only place the grid is smoothed further, and it is
sampled the same way:

```hlsl
const float avgDist = 25;
float4 waterInfoN = GetWaterInfos(positionWS + float3(0, 0, avgDist));   // …S, E, W
float waterDepthAvg = (output.WaterInfos.r + waterInfoN.r + … ) * 0.2;   // water_ocean.fx:96-103
```

## 2. Is the blockiness ours? Yes.

### 2.1 What our shader does (`src/IslandEditor.Viewer/Shaders/Water.hlsl:330-352`)

```hlsl
float4 WaterInfo(float2 worldXZ)
{
	if (waterEdge.w < 0.5f)
	{
		return float4(0.0f, 0.0f, 0.0f, 0.0f);
	}
	if (any(worldXZ < waterFootprint.xy) || any(worldXZ >= waterFootprint.zw))
	{
		// … "there is no cell to read" …
		return float4(1.0f, 0.0f, 0.0f, 0.0f);
	}
	uint infoWidth, infoHeight;
	waterInfoTex.GetDimensions(infoWidth, infoHeight);
	return waterInfoTex.Load(int3(int2(worldXZ / max(waterFootprint.zw, 1e-3f) * float2(infoWidth, infoHeight)), 0));
}
```

Three differences from the shipped lines, in order of visual weight:

1. **`Load` (point) instead of `SampleLevel` (bilinear).** Every cell boundary is a hard step of `r`,
   `b`, `g` and `a` at 2 WS spacing; on screen that is the rectangles. `r` drives the wave-set blend
   (`functions_water.fxh:79`), the normal scale (`water_ocean.fx:269`), the depth ranges (`:454-455`)
   and the transparency ramp (`:680`) — so the step is a step in wave amplitude *and* in colour.
2. **The out-of-grid value is wrong in `g`, and the branch should not be a branch.** The engine's
   background cell is `(1,1,0,0)` (§4.2, evidence below); ours is `(1,0,0,0)`. `g` is the coast-wave
   weight that the surf step multiplies with the flow map's coast distance
   (`water_physical_waves.fx:229,244-246,253`), so a zeroed `g` removes the coast-wave envelope
   everywhere the island grid does not reach.
3. **No layer mask.** The engine never lets an island write a cell its mask rejects
   (`0x141dd9610` bit test at `0x141d19126`), so cells the island does not claim keep the fill. We
   upload all 147,456 cells and read them unconditionally, so wherever the payload is 0 we read
   `(0,0,0,0)` — `r = 0` (small-wave set), `b = 0` (cliff/foam treatment) — instead of `(1,1,0,0)`.
   *Hypothesis, marked as such:* on `colony01_c_01` only 203,947 of 589,824 payload bytes are non-zero
   (`docs/anno1800/water/data/water-islands-1800.csv`, `colony01_c_01`: `infosSize 384x384`,
   `infosBytes 589824`, `infosNonZero 203947`), which is consistent with a populated coastal band plus
   zero filler. The test that settles it is in §6.2.

The same defect class exists one function down: `FlowData` (`Water.hlsl:354-362`) clamp-samples the
flow map with no background, so outside the island the flow direction and the coast distance
`flowData.b` are the island's border texel instead of the engine's fill `(127,127,255,0)`
(§4.2). `flowData.b` gates the open-sea roughness (`water_ocean.fx:279`), the 90 % scatter fade
toward shores (`:569`), the foam drift (`:606`) and the surf step's coastal mask
(`water_physical_waves.fx:174`).

### 2.2 It is *not* a half-cell offset

The mapping is right to the texel, on both sides:

- engine: `uv = world * cWaterInfoCoord`, `cWaterInfoCoord = 1/sessionWorldSize`, map = sessionWorldSize/2
  cells → texel coordinate = `world/2`, texel centres at integers, exactly the lattice the island's
  cells are copied onto: the blit computes `world = (i+0.5)·m00 + m01·(j+0.5) + t` and then
  `floor(world)/2` (`0x141d1913d`…`0x141d1917d`, `SAR EAX,0x1` at `0x141d1917d`); with the 2 WS cell
  of a shipped island (`m00 = 2`) that is `i+0.5` — cell for cell;
- ours: `worldXZ / footprint.zw * (384,384)` = `world/2` = the same texel coordinate, and
  `int2()` truncation picks the containing cell, which is correct *for a `Load`*.

So there is no 0.5-texel error to fix and no resampling to add: the missing operation is the bilinear
filter the sampler already has (`WaterPass.cs:551` binds `s1` as `MinMagMipLinear` + `Clamp`, which is
exactly `cLinearClampSampler`). The fix is `SampleLevel` + the correct origin + the engine's
out-of-layer value.

### 2.3 The change

Replace `Water.hlsl:330-352` with:

```hlsl
// functions_water.fxh:45-52: cWaterInfoMap sampled with cLinearClampSampler (LINEAR/CLAMP,
// constants.fxh:353) through SAMPLETEXTURE2D_LOD = SampleLevel (defines.fxh:150). cWaterInfoCoord is
// the world->uv scale (1/session world size in the game: capture 1/2048, 1/2368 = 1/cTerrainSize.zw);
// here the map is the island's layer, so the same scale is 1/(footprint.zw - footprint.xy).
float4 WaterInfo(float2 worldXZ)
{
	if (waterEdge.w < 0.5f)
	{
		return float4(0.0f, 0.0f, 0.0f, 0.0f);
	}
	float2 size = max(waterFootprint.zw - waterFootprint.xy, 1e-3f);
	uint infoWidth, infoHeight;
	waterInfoTex.GetDimensions(infoWidth, infoHeight);
	float2 uv = (worldXZ - waterFootprint.xy) / size;
	float4 island = waterInfoTex.SampleLevel(waterClamp, uv, 0);   // linear + clamp, :51

	// Outside the island's layer the engine still has a cell: the session grid is pre-filled with
	// 0x0000ffff = (r,g,b,a) = (1,1,0,0) (0x141d18d70 fill at 0x141d18dd4; assign 0x141d7e7b0 at
	// 0x141d18e2e) and an island overwrites only the cells its layer mask marks (0x141dd9610, called
	// at 0x141d19126). The mask is not read yet, so this is the engine's background value.
	// Viewer rule: the ramp is one texel wide, because in the session grid the fill cell next to the
	// island's border cell is one texel away and the same bilinear filter blends them.
	float2 texel = uv * float2(infoWidth, infoHeight) - 0.5f;
	float2 edge = saturate(min(texel + 1.0f, float2(infoWidth, infoHeight) - texel));
	float inside = saturate(min(edge.x, edge.y));
	return lerp(float4(1.0f, 1.0f, 0.0f, 0.0f), island, inside);
}
```

and `Water.hlsl:354-362` with the same sampling and the flow map's own fill:

```hlsl
// functions_water.fxh:56-63 GetWaterFlow, same sampler and coordinate as GetWaterInfos.
float4 FlowData(float2 worldXZ)
{
	if (waterEdge.w < 0.5f)
	{
		return float4(0.0f, 0.0f, 0.0f, 0.0f);
	}
	float2 size = max(waterFootprint.zw - waterFootprint.xy, 1.0f);
	float2 uv = (worldXZ - waterFootprint.xy) / size;
	float4 island = waterFlowTex.SampleLevel(waterClamp, uv, 0);
	uint flowWidth, flowHeight;
	waterFlowTex.GetDimensions(flowWidth, flowHeight);
	float2 texel = uv * float2(flowWidth, flowHeight) - 0.5f;
	float2 edge = saturate(min(texel + 1.0f, float2(flowWidth, flowHeight) - texel));
	float inside = saturate(min(edge.x, edge.y));
	// Session fill 0x00ff7f7f = (rg,b,a) = (127,127,255,0)/255 (0x141d18d70 at 0x141d18ed3): flow
	// direction 0 (encoded *0.5+0.5), distance from the coast 1, unused 0.
	return lerp(float4(127.0f / 255.0f, 127.0f / 255.0f, 1.0f, 0.0f), island, inside);
}
```

No C# change is needed for either: `waterFootprint` already carries `(minX, minZ, maxX, maxZ)` and the
pass uploads it (`WaterPass.cs:181-184`, `:327-330`); the sampler at `s1` is already linear+clamp
(`WaterPass.cs:551`); the textures are `R8G8B8A8_UNorm` (`Dx12Viewer.Water.cs:479-485`), which filters
linearly.

**Also fix the claim in the log**, because it asserts a fact about the engine that is false:
`WaterSettings.cs:96` prints *"outside the WaterInfos footprint … there is no cWaterInfoMap cell, so …
deep end of the r channel (1) with 0 for the coastal terms"*. The engine has no such case; the correct
statement is "the session grid is pre-filled with (1,1,0,0) (`0x141d18d70`) and islands only write
masked cells (`0x141dd9610`)", and the coastal terms outside the island are `g = 1`, `b = 0`, `a = 0`.

## 3. What the grid actually is (so nobody "fixes" the resolution)

| fact | evidence |
|---|---|
| the island's `WaterInfos` is 384×384 cells over a 768 WS island = **2 WS/cell** | `docs/anno1800/water/data/water-islands-1800.csv` (`colony01_c_01`, `infosSize 384x384`), island grid 384 nodes × `UnitScale` 2 (`TerrainMesh.cs:200-207,249`) |
| the engine's session grid is **also 2 WS/cell** | dims = terrain/2 (`0x141d18dab-0x141d18dbf`) and `cWaterInfoCoord` = 1/session world size (capture 9/9) |
| an island's cells land **1:1** on that lattice, world-aligned | blit: `world = (i+0.5)·m00 + m01·(j+0.5) + t`, `cell = floor(world)/2` (`0x141d1913d-0x141d1917d`) |
| cells the island does **not** claim keep the fill | per-cell gate `CALL 0x141dd9610` / `TEST AL,AL` / `JZ` before the store (`0x141d19126-0x141d1912d`); the predicate is a 1-bit-per-cell mask on the layer object (`+0x2a0` width, `+0x2a4` height, `+0x2a8` row stride in dwords, `+0x2b0` bits; `BT EAX,ECX; SETC AL` at `0x141dd9690/0x141dd9693`, and `MOV AL,0x1` when either dimension is 0 at `0x141dd969a`) |
| the grid is created and filled when session water is created, before islands composite | fill/resize `0x141d18d70` called from `0x141dbe800` (itself called from the render-interface create handlers at `0x141c63848`, `0x141c63e76`); per-island composite `0x141d19000` called from `0x141dbe330` (`0x141dbe4dc`) and `0x141c65aad` |

Consequence for the port: the correct per-cell rule is not a rectangle test at all — it is
"island data where the layer mask says so, `(1,1,0,0)` everywhere else". Our footprint branch is a
stand-in for the mask; §6.2 is how to retire it.

## 4. The coast terms the engine computes from the grid, and the deep-ocean fallback

### 4.1 The four channels and every live consumer

Sample: `functions_water.fxh:51`; channel names: `functions_water.fxh:47-50`. `r` after the two vertex
adjustments is `waterDepth` in the pixel shader (`water_ocean.fx:240`).

| channel | name | live consumers |
|---|---|---|
| `r` | "Depth / wave-height (small/large wave-set choice)" | 5-tap average `water_ocean.fx:96-105`; visibility damp `:113`; underwater-height correction `:122-125`; FFT displacement blend `functions_water.fxh:79`, `:97`; normal scale `water_ocean.fx:269`; view/light depth ranges `:454-455`; `viewDepth`/`lightDepth`/`refractionLerpFac` `:501-504,521`; foam crest mix `water_physical_waves.fx:158-162`; transparency ramp `:680`; depth debug view `:794-802` |
| `g` | "Coast waves" | `water_physical_waves.fx:229` `coastDist = saturate(waterInfos.g * flowData.b)`, then the three travelling bands `:244-246` added to the simulated wave height `:253`; also the debug view `water_ocean.fx:783`. **The surface shader's own copy of this block, `water_ocean.fx:711-747`, is inside `/* … */` — dead code.** So `g` reaches the surface only through the surf step's wave height and foam, never directly |
| `b` | "Beach vs cliffs on coast" | `water_ocean.fx:157` `shallowFac = lerp(1, saturate(0.25 + (PosWS.y − terrainHeight)·0.5), b)` damps the FFT displacement on beaches; `water_physical_waves.fx:70` `coastHeightFac = pow(1 − saturate(−terrainHeight/2), 6) · b` slows the wave sim on wide beaches; `:182` wave-coast impact foam `· (1 − b)`; `:192` contact foam `· (1 − b)`; `water_ocean.fx:606` foam drift `· (2 + b)`; `:680` transparency ramp `· (1 − b)·20`; `water_effects.fx:210,613` spray/foam emitter gates |
| `a` | "Static foam" | `water_ocean.fx:586` `isThereFoam = waterInfos.a` (the gate for the whole foam block `:603`); `:654` painted-foam mix `· a·a`, `· a·2.5`; foam gate in `water_effects.fx:210` |

### 4.2 The background cell, exactly

`0x141d18d70` (`MOV dword [RBP+0x30],0xffff` at `0x141d18dd4`, then `CALL 0x141d7e7b0` at
`0x141d18e2e`, which is `std::vector<uint32>::assign(n, value)` — it fills with `*param_3`, body at
`0x141d7e7b0`). Little-endian `0x0000ffff` = bytes `FF FF 00 00` = **`(r,g,b,a) = (1, 1, 0, 0)`**:
deep enough for the large-wave set, coast-wave weight 1, no beach, no painted foam — the open sea.

Flow map, same function: `MOV dword [RBP+0x30],0xff7f7f` at `0x141d18ed3`, `CALL 0x141d7e7b0` at
`0x141d18f29` = bytes `7F 7F FF 00` = **`(127/255, 127/255, 1, 0)`**: flow direction 0
(`rg·2−1`), coast distance 1 ("far from coast"), unused 0.

Two independent methods agree on the meaning: the instruction bytes, and the channel semantics of
`functions_water.fxh:58-60` (`FlowDir X`, `FlowDir Z`, `Distance from the coast`, `Unused`) with
`water_physical_waves.fx:174`'s own comment `1 = deep sea, 0 = coastal area` for `flowData.b`. The
*ordering* (fill first, islands composite over it) is inferred from the blit's bound check — a store
needs `uVar3 < width`, and a 0-sized grid rejects every store (`0x141d19000` decompiled guard
`if ((uVar3 < *(uint *)(param_1 + 8)) && …`) — plus the create-path call site `0x141dbe800`.

### 4.3 The foam line at the shore

Two independent sources, both already textually present in the shipped files:

1. **Painted/static foam** from `a` — gated at `water_ocean.fx:586`, mixed at `:654`:
   `paintedFoam = |lerp(fine.b, lerp(fine.g, fine.r, animNoise), a·a) · a · 2.5 · animNoise2|²` over
   `cWaterFoamMap` at `PosWS2.xz · 0.18` (fine) and `· 0.7` (coarse) `:596,617-618`, lit by
   `GetWaterFakeLightingColor(shadowFinal, nightFactor)` `:621`, composited at `:648,658`.
2. **Contact foam from the depth buffer** — no map needed, so it exists wherever terrain meets water,
   inside *or* outside any island grid: `water_physical_waves.fx:170-196`
   `delta = |sceneDepthVS − waterDepthVS|`; `delta < 1` adds wave-coast impact foam
   `borderPS · |foamCrestsFFT|^1.5 · (1 − b)` (`:182`); `delta < 0.25` adds the slim contact strip
   `borderPS · (1 − b) · (0.33 + flowData.b·0.67) · 0.5 · (0.25 − delta)` (`:192`). Both go into
   `wave.w`/`wave.z`, which the surface reads as `physicalFoam`/`waveFoam`
   (`water_ocean.fx:322-323`) and turns into `foam1`/`foam2` bands at `:633,:636`.

### 4.4 The colour ramp at the shore

The shallow look is **not** a second surface colour; `cWaterColorShallow` is only the absorption
exponent (`water_ocean.fx:444,517`). The surface is the deep colour, and the shore is a *transparency*
ramp into the refracted scene:

```hlsl
float3 waterColor = baseWaterColorDeep * (0.5 + nightFactor*0.5) * (0.55 + shadowFinal*0.45);  // :449
… waterColor.g *= 1.25 - 0.25*roughness;                                                       // :450
float viewDepthRange  = cWaterViewDepth  * (1.0 - 0.85*waterInfos.r);                          // :454
float lightDepthRange = cWaterLightDepth * (1.0 - 0.55*waterInfos.r);                          // :455
float viewDepth  = saturate((sceneDepthWS - waterDepthWS) / viewDepthRange);                   // :501
float lightDepth = saturate((refractionHeight / cLgtDirection.y) / lightDepthRange);           // :502
float3 absorption = pow(1 - lightDepth, max(0.01, 2 - baseWaterColorShallow*2) * baseAbsorption); // :517
waterColor.rgb = lerp(refractionColor.rgb, waterColor.rgb, |viewDepth|^0.2);                   // :504,521
float transparency = saturate((PosWS.y - scenePositionWS.y)
	* (2 + min(30, r*r*20 + (1 - b)*20)));                                                     // :680
waterColor.rgb = lerp(colorBuffer.rgb, waterColor.rgb, transparency);                          // :689
```

So the shore ramp is driven by the *bed* distance (`sceneDepthWS − waterDepthWS`) and by `r`/`b` only
through the two range factors and the 2…32 multiplier — which is exactly why a stepped `r`/`b` shows up
as a stepped colour edge, and why bilinear sampling of the grid removes it.

## 5. The deep ocean

| what | shipped value | evidence |
|---|---|---|
| grid background | `(r,g,b,a) = (1,1,0,0)` — deep, coast-wave weight 1, cliff, no foam | `0x141d18dd4`, §4.2 |
| flow background | `(0.498, 0.498, 1, 0)` — no current, far from coast | `0x141d18ed3` |
| wave set | `r = 1` selects the large set: `wavesSmall·(1 − depth·0.7) + wavesLarge·depth` → all large, and past `PATCH_BLEND_END` 320 WS the three-octave perlin field | `functions_water.fxh:79,97`; `water_ocean.fx:135-151,251,268` |
| colour | shipped `<Water><WaterColorDeep>` × night × shadow, `.g` roughness term | `water_ocean.fx:443,449-450`; the viewer already reads it (`WaterSettings.cs`, `WaterPlane.Color`) |
| reflection / specular | sky-scattering reflection (no planar map on the ocean path when unbound) + the two sun lobes `pow 350` / `pow 4000` | `water_ocean.fx:366,427-429,528,668-673` |
| scattering | `ApplyScattering` after the blend | `water_ocean.fx:702` |

Ours already walks this path in the open sea: `openOcean ⇒ viewDepth = lightDepth = 1 ⇒ absorption 0 ⇒
colour = deep`, transparency 1 (`Water.hlsl:402,503-507,662`), deep colour from the document
(`Water.hlsl:535`), specular `:646-655`, scatter `:665-681`. **What it must stop doing is forcing the
grid value it made up.** It should return the engine's own background `(1,1,0,0)` — which is not a
substitution, it is the shipped dword — and let the existing deep-colour/reflection/specular path run
unchanged.

## 6. Order of work, verification, and what is still unknown

### 6.1 Order

1. §2.3 shader change (three lines + two constants). It removes the rectangles and the
   zeroed-`g` open sea without touching anything else.
2. Re-label the `water.opensea` log claim (`WaterSettings.cs:96`) to the engine's actual rule.
3. Read the island's **layer mask** and replace the footprint ramp with it. This is what makes the
   water *inside* the island rectangle correct, and it is the only way to stop standing in for the
   session grid.
4. Port `b`'s displacement damping (`water_ocean.fx:157`, which needs `SampleTerrainHeightMap` at the
   displaced position, `:154`) and the surf step's contact foam (`water_physical_waves.fx:182,192`) —
   that pair is the actual "shore treatment" the frame is missing, and neither needs the grid.

### 6.2 Verification (not run in this session — no build, no frame)

- **Data, one command, no ambiguity:** dump `colony01_c_01`'s `rd3d.data` and compare the payload's
  zero cells against the layer mask bits. If every mask-rejected cell is `00 00 00 00` and every
  mask-kept cell is not, the §2.1-3 hypothesis is confirmed and step 3 above is mandatory.
- **Frame:** one screenshot of `colony01_c_01` at the same camera as the 300 m shot, before and after.
  Acceptance: no straight cell edges in `r` (check with the depth debug of `water_ocean.fx:794-802`
  replicated, or a temporary `1 − r` output), and the footprint boundary becomes a 2 m ramp, not a line.
- **Gates:** the all-island render smoke (`AGENTS.md`, "Test the whole population") must show the new
  `water.opensea` wording on every island and no new omission code
  (`python -I tools/omission_baseline.py compare …`).

### 6.3 UNKNOWN / not established

- **The rd3d attribute that carries the layer mask.** The rule is proven in the exe (`0x141dd9610`), the
  attribute name is not found. Search the shipped `rd3d.data` for a sibling of `WaterInfos` whose
  payload length is `width·height/8` bytes (the bit grid) — `0x141dd9610` divides by 8 and indexes
  32-bit words, `+0x2a8` dwords per row group. Nothing in `docs/` names it yet.
- **Whether the predicate is exactly "layer validity".** The bit test and the "return 1 when either
  dimension is 0" fallback are proven; the label comes from the object's assert string
  `SessionWater m_pWaterInfoTex` (`0x1451f6610`, referenced at `0x141d19463`) and
  `MissingWaterInfolayer` (`0x1452bbbd8`, referenced at `0x14fcf3093`), which are consistent with it
  but are *lead strings, not behaviour*.
- **`m00` of the blit affine.** The 2 WS cell follows from the shipped grid (384 cells / 768 WS) and
  the `SAR 1` on a world coordinate; the runtime affine value was not read.
- **No frame was rendered in this session**, so "the rectangles are gone" is a prediction from the
  sampled lines, not a measurement.

## 7. Evidence ledger

Shipped shaders (`reference/shaders/1800/data/shaders/`):

| claim | file:line |
|---|---|
| `cWaterInfoMap` sampled linear+clamp at `positionWS.xz * cWaterInfoCoord` | `include/functions_water.fxh:45-52` (sample `:51`) |
| channel meanings (depth / coast waves / beach vs cliffs / static foam) | `include/functions_water.fxh:47-50` |
| `cWaterFlowMap` same sampler, same coordinate | `include/functions_water.fxh:56-63` (sample `:62`) |
| `SAMPLETEXTURE2D_LOD` = `SampleLevel`; `TEXELFETCH2D` = `Load`, "without any filtering" | `include/defines.fxh:150,160` |
| `cLinearClampSampler` = LINEAR / CLAMP | `include/constants.fxh:353` |
| `cWaterInfoCoord` is a `float2` in `cbWater` | `include/constants_water.fxh:16-24` |
| 5-tap depth average, `avgDist = 25`, `*0.2` | `fx/water_ocean.fx:96-105` |
| `b` → `shallowFac` (displacement damping) | `fx/water_ocean.fx:154-160` |
| FFT displacement blend on the depth channel | `include/functions_water.fxh:73-82` |
| normal scale by `r` | `fx/water_ocean.fx:269` |
| open-sea roughness gated by `flowData.b²` | `fx/water_ocean.fx:279` |
| deep/shallow/absorption base, deep colour | `fx/water_ocean.fx:443-450` |
| depth ranges from `r` | `fx/water_ocean.fx:454-455` |
| viewDepth / lightDepth / absorption / refraction lerp | `fx/water_ocean.fx:501-521` |
| reflection mix + sun lobes | `fx/water_ocean.fx:528,668-673` |
| foam: gate `a`, map at 0.18/0.7, lighting, painted foam | `fx/water_ocean.fx:586-661` (`:586,596,606,617-621,654`) |
| transparency ramp (`r`, `b`) and colour lerp | `fx/water_ocean.fx:680-689` |
| dead coast/beach-wave block in the surface shader | `fx/water_ocean.fx:711-747` (`/*` at 711, `*/` at 747) |
| `g` → `coastDist`, three bands, added to the simulated height | `fx/water_physical_waves.fx:229,244-248,253` |
| `g·b` → `beachDist` | `fx/water_physical_waves.fx:232` |
| `b` → sim damping; `(1 − b)` → impact + contact foam | `fx/water_physical_waves.fx:70,182,192` |
| contact foam from the depth buffer (`delta < 1`, `delta < 0.25`) | `fx/water_physical_waves.fx:168-196` |
| `r` → crest-foam weight | `fx/water_physical_waves.fx:158-162` |
| ocean patch cascade (unbounded sea) | `fx/water_ocean.fx:83-86,129-151` |

Executable `Anno1800.exe` (`ghproj_anim`, image base `0x140000000`):

| claim | address |
|---|---|
| session water grid dims = terrain/2 | `0x141d18d70`, `MOV EAX,[RDX+8]` / `CDQ` / `SUB` / `SAR EAX,0x1` at `0x141d18dab-0x141d18db1` (height same at `0x141d18dbe-0x141d18dc1`) |
| water-info fill dword `0x0000ffff` = (1,1,0,0) | `MOV dword [RBP+0x30],0xffff` at `0x141d18dd4`; fill call `CALL 0x141d7e7b0` at `0x141d18e2e` |
| flow fill dword `0x00ff7f7f` = (127,127,255,0) | `MOV dword [RBP+0x30],0xff7f7f` at `0x141d18ed3`; call at `0x141d18f29` |
| the fill is `vector::assign(n, value)` | `0x141d7e7b0` (`*puVar6 = *param_3` over `param_2` elements) |
| texture `R8G8B8A8` (format id 6), single mip, uploaded from the CPU grid | `0x141d193b0`, `MOV dword [RSP+0x58],0x6` at `0x141d19444`, `MemcpyBytes` at `0x141d1956d` |
| texture name `SessionWater m_pWaterInfoTex` | string `0x1451f6610`, referenced at `0x141d19463` |
| island grid → session cell, cell-centre +0.5, `floor(world)/2` | `0x141d19000`, `CVTTSS2SI` at `0x141d19171`, `SAR EAX,0x1` at `0x141d1917d` |
| per-cell mask gate before the store | `CALL 0x141dd9610` / `TEST AL,AL` / `JZ 0x141d191b1` at `0x141d19126-0x141d1912d` |
| the mask predicate: dims `+0x2a0`/`+0x2a4`, stride `+0x2a8`, bits `+0x2b0`, `/8`, `BT`/`SETC`, "1 when a dim is 0" | `0x141dd9610` (`0x141dd9610-0x141dd969c`) |
| grid created/filled from the render-interface create path | `0x141dbe800` → `0x141d18d70` (`0x141dbe9db`); callers of `0x141dbe800`: `0x141c63848`, `0x141c63e76` |
| per-island composite | `0x141dbe330` → `0x141d19000` (`0x141dbe4dc`); also `0x141c65aad` |

Viewer (`src/IslandEditor.Viewer/`):

| claim | file:line |
|---|---|
| point fetch + rectangle branch + `(1,0,0,0)` | `Shaders/Water.hlsl:330-352` (`Load` at `:351`, branch `:338-348`) |
| flow map clamp-sampled with no background | `Shaders/Water.hlsl:354-362` |
| footprint is `(0, 0, GridWorldX, GridWorldZ)` | `Passes/WaterPass.cs:181-184` |
| footprint uploaded in `waterFootprint` | `Passes/WaterPass.cs:327-330` |
| `s1` = linear + clamp static sampler | `Passes/WaterPass.cs:551` |
| info texture is `R8G8B8A8_UNorm` | `Rendering/Dx12Viewer.Water.cs:483-485` |
| the false log claim to correct | `Environment/WaterSettings.cs:96` |
| our 5-tap average (matches `water_ocean.fx:96-105`) | `Shaders/Water.hlsl:410-419` |
