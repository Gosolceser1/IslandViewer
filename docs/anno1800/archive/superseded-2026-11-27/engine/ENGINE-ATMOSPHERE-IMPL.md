# Engine atmosphere — implementation contract (scattering, graphs, clear colour, pass order)

Game: 1800        Topic: engine
Status: current
Last verified: 2026-11-07 (mtime)
Supersedes: -        Superseded by: -

Companion to `docs/anno1800/engine/ENGINE-ATMOSPHERE.md`. That document proves *what* the atmosphere is and
*where the numbers come from*; this one is the **implementation contract**: the code to port
verbatim, the exact graph inputs, the pass order, and the answer on the clear colour.

Read `ENGINE-ATMOSPHERE.md` §0–§3 first. Nothing below repeats it except where a line number or an
address in it was wrong and is corrected here (marked **CORRECTION**).

Conventions: PROVEN = a file:line or an address plus the instruction/decompiled line that proves it.
INFERRED = derived, not observed. NOT FOUND = searched and absent, with the search stated.

Ghidra project used: `ghproj_targets` (disposable copy). Nothing was written to `ghproj`.

---

## 0. The two omissions this document closes

| omission | verdict |
|---|---|
| `atmosphere: the shipped scattering (functions_scattering.fxh) is not applied; the engine blends the horizon/zenith graphs after the surface pass` | **implemented** — §1 (code), §2 (inputs), §4 (where it runs), §5 (binding). The "after the surface pass" part of the old wording is wrong: the scattering is applied **per vertex of the surface**, and the *sky* is a separate full-screen pass after opaque. |
| `clear colour: the engine clears to the sky/atmosphere; the viewer uses a constant placeholder (140,173,209)` | **the premise is wrong.** The engine does not clear to a sky colour: no shipped constant clear colour was found (§3.1), and the colour clear is provably invisible in the final frame because the sky pass paints every pixel (§3.2). §3. |

---

## 1. The scattering code, as shipped

### 1.1 The two functions to port, verbatim

PROVEN — `data/shaders/include/functions_scattering.fxh`. Extract:
`%TEMP%\opencode\shaders-src\data\shaders\include\functions_scattering.fxh`.

`ComputeSkyColorHelper` — `:9-45` (this is the horizon/zenith graph *evaluated in the shader*):

```hlsl
 9: float3 ComputeSkyColorHelper(in float3 normViewDirection, float3 scatteringDepth, out float viewDotLight, in float3 scatteringZenithColor, in float3 scatteringHorizonColor, float fallOffFac)
10: {
11: 	normViewDirection = normalize(normViewDirection + SKY_SCATTERING_OPTIMIZATION_FACTOR);
12:
13: 	// How much should horizon color be considered?
14: 	// ... Naive approach: just take normViewDirection.y .
15: 	// ... Better: Relative Camera height should influence horizon amount
16: 	float horizonColorAmount = 1.0 - saturate((normViewDirection.y + cScatteringRelativeCameraHeight) * cScatteringCameraHeightFactor); // cos angle to the zenith
17:
18: 	// How much should sky be illuminated here?
19: 	viewDotLight = dot(normViewDirection, -cLgtDirectionUncapped);
20:
21: 	float viewDotLightSat = saturate(viewDotLight);
22:
23: 	// Calculate illumination factor depending on angle to sun						  |<-daylight illumination->| |<-increased illumination during night->|
24: 	float illumination = 0.5 + viewDotLightSat * viewDotLightSat * viewDotLightSat * (cDayNight.z				 + cDayNight.w * 1.2);
25:
26: 	// Blend zenith and horizon (ratio horizon-zenith color)
27: 	float3 horizonLerpFactors  = AbsPow(ToFloat3(horizonColorAmount), cScatteringHorizonFalloff);
28: 		   horizonLerpFactors *= scatteringDepth;
29:
30: 	// near: more zenith-color
31: 	float3 outColor  = lerp(scatteringZenithColor, scatteringHorizonColor, horizonLerpFactors);
32: 		   outColor *= illumination;
33:
34: 	// How much should the sun be considered?
35: 	// ... Naive approach: just take viewDotLight
36: 	// ... Better: Consider sun parameters																		  |<- render sun only at day & as "moonshine" only when not near horizon ->|
37: 	float sunColorAmount = saturate(viewDotLightSat - cScatteringSunCosOuterAngle) * cScatteringSunFactor * AbsPow(saturate(cTimeOfDay.y + cDayNight.w), 0.2);
38:
39: 	// Add the sun to the sky-color dependent on horizon scattering and distance
40: 	float3 sunAmount = AbsPow(scatteringDepth, 30);
41:
42: 	outColor += cScatteringSunColor * AbsPow(float3(sunColorAmount, sunColorAmount, sunColorAmount), (cScatteringSunFalloff * fallOffFac)) * sunAmount;
43:
44: 	return outColor;
45: }
```

`ComputeScattering` — `:60-83` (aerial perspective, per vertex):

```hlsl
60: void ComputeScattering(in float3 positionWS, out float3 extinction, out float3 inscattering)
61: {
62: 	// Calculate view direction
63: 	float3 viewDirWS = positionWS - cCamPosition.xyz;
64: 	float  viewDist  = length(viewDirWS);
65: 		   viewDirWS = viewDirWS / viewDist; // Normalize
66:
67: 	float3 distanceWS = ToFloat3(viewDist);
68:
69: 	// [0,1] from scatteringStart to far plane, also increase scattering in the front part to allow for better falloffs (camera-angle dependent)
70: 	float3 scatteringDepth = saturate((distanceWS - cScatteringStart) * cScatteringFactor);
71:
72: 	float viewDotLight;
73: 	float3 scatteredColor = ComputeSkyColor(viewDirWS, scatteringDepth, viewDotLight);
74:
75: 	// Now manipulate the scattering depth AFTER the scattering-color was calculated for the whole range (up to far-clip plane).
76: 	// We "pull" the scattering towards the camera, increasing the scattering intensity, while the whole color-range up to the far-clip plane remains for a nice distance look.
77: 	scatteringDepth = saturate(scatteringDepth * cScatteringIntensity);
78:
79: 	float3 scatterAmount = AbsPow(scatteringDepth, cScatteringDistanceFalloff);
80:
81: 	extinction   = 1.0 - scatterAmount;
82: 	inscattering = scatterAmount * scatteredColor;
83: }
```

and the one-liner wrapper used by every surface — `:49-52`:

```hlsl
49: float3 ComputeSkyColor(in float3 normViewDirection, float3 scatteringDepth, out float viewDotLight)
50: {
51: 	return ComputeSkyColorHelper(normViewDirection, scatteringDepth, viewDotLight, cScatteringZenithColor, cScatteringHorizonColor, 1.0);
52: }
```

Extinction-only overload for additive geometry — `:88-93`:

```hlsl
92: 	extinction = ToFloat3(1.0 - AbsPow(saturate(length(positionWS - cCamPosition.xyz) / cProjDesc.y), distanceFalloff));
```

### 1.2 The apply step and the "after the surface pass" correction

PROVEN — `:99-128`, and the non-volumetric path is `sample = 0.5` at `:124`, so

```
:127  color = color * extinction + inscattering * (sample + 0.5);   ==  color * E + I
```

Call sites (all **in the surface shader**, not in a post pass):

| site | line | what |
|---|---|---|
| terrain VS | `include/terrain.fxh:610` `ComputeScattering(positionWS, output.Extinction.xyz, output.Inscattering);` | per-vertex, before interpolation |
| terrain VS | `include/terrain.fxh:500-501` | the two interpolators (`Extinction` TEXCOORD(8), `Inscattering` TEXCOORD(9)) |
| terrain PS | `include/terrain.fxh:1712` `ApplyScattering(output.Color.rgb, input.Extinction.xyz, input.Inscattering, input.PositionWS);` | last colour op before output |
| terrain PS | `include/terrain.fxh:1717-1718` `output.Color.a *= saturate(input.Extinction.x);` | alpha is faded by extinction (transparent blend) |
| ocean VS | `fx/water_ocean.fx:212` | same call, `[centroid]` interpolators at `:69-70` |
| ocean PS | `fx/water_ocean.fx:702` | same apply |
| sky PS | `fx/sky.fx:48-55` `ComputeSkyColor(normalize(normViewDirection), float3(1,1,1), viewDotLight)` | **`scatteringDepth = 1`**: the sky runs the gradient at full strength |

So: **scattering belongs in the surface shaders** (per vertex, `extinction`/`inscattering` as
interpolators, applied last in the pixel shader). Only the *sky* is a full-screen pass. That is the
"after the surface pass" the old omission text was groping at.

### 1.3 Every constant, and where it comes from

`cbScattering` — PROVEN `include/constants_scattering.fxh:18-33`, `register(b2)`, 7 registers
(`0x70` bytes). Offsets are the D3D12 packing of the declaration (each `float3`+`float` shares a
16-byte register); the block is bound **by name** `"cbScattering"` at `0x141da35c0` (sky renderer,
`renderer.c` 268174).

| member | offset | source | status |
|---|---|---:|---|
| `cScatteringZenithColor` | `+0x00` | `ZenithColorGraph(t)` premult rgb × `ZenithColorVariance` | graph PROVEN (`0x141c6f9d0`, `0x141fc95f0`); the variance multiply is in the fill (NOT FOUND) |
| `cScatteringRelativeCameraHeight` | `+0x0c` | per-frame camera height vs. sea level | **NOT FOUND** |
| `cScatteringHorizonColor` | `+0x10` | `HorizonColorGraph(t)` premult rgb × `HorizonColorVariance` | same |
| `cScatteringCameraHeightFactor` | `+0x1c` | — | **NOT FOUND** |
| `cScatteringHorizonFalloff` | `+0x20` | `HorizonFallOffGraph(t).a` × `HorizonFallOffVariance` | graph PROVEN; assignment INFERRED |
| `cScatteringIntensity` | `+0x2c` | `ScatteringIntensityGraph(t).a` × `ScatteringIntensityVariance` | graph PROVEN; assignment INFERRED |
| `cScatteringSunColor` | `+0x30` | `SunColorGraph(t)` premult rgb | INFERRED (the graph is not consumed by `0x141c6e610`) |
| `cScatteringSunCosOuterAngle` | `+0x3c` | sun disc outer cosine | **NOT FOUND** |
| `cScatteringSunFalloff` | `+0x40` | sun disc exponent (float3) | **NOT FOUND** |
| `cScatteringSunFactor` | `+0x4c` | sun disc gain | **NOT FOUND** |
| `cScatteringDistanceFalloff` | `+0x50` | `ScatteringFallOffGraph(t).a` × `ScatteringFallOffVariance` | graph PROVEN; assignment INFERRED |
| `cScatteringStart` | `+0x5c` | `ScatteringStartGraph(t).a` × `ScatteringStartVariance` | graph PROVEN; assignment INFERRED |
| `cScatteringFactor` | `+0x60` | `1 / projection far plane` (`cProjDesc.y`) | **UNKNOWN** in the binary: `<SlopeScatteringFactor>` is read into `CAmbientSettings+0x750` (input read PROVEN — `0x141c70b20` calls `0x141c6e030` with `this+0x748`; `0x141c6e055 LEA R8,[RCX+0x8]`, `0x141c6e059 LEA RDX,[0x1451e8490]`, `0x141c6e063 CALL 0x140090960`) but uploading that shipped 1.0 saturates the haze inside one world unit (see ENGINE-ATMOSPHERE.md §3.4); the viewer uses the far-plane scale of `functions_scattering.fxh:91-92` per frame |

The `SKY_SCATTERING_OPTIMIZATION_FACTOR` — PROVEN `:12-13`, and it is **not** a constant:
`cCamPosition.y * 0.0008`. It is added to the *view direction* (`:11`), i.e. it shifts the whole
gradient down as the camera rises, so the horizon of the sky sphere lines up with the horizon of the
(water-limited) view distance.

### 1.4 The inputs the shader reads that are **not** in `cbScattering`

These are why the scattering cannot be ported from `functions_scattering.fxh` alone. All are
`cbPerFrame` (`register(b0)`, PROVEN `include/constants.fxh:78`) or `cbCamera` (`register(b1)`,
PROVEN `:212`):

| symbol | declaration | offset | note |
|---|---|---:|---|
| `cTimer` | `constants.fxh:81` | `b0+0x00` | `x` renderTime, `y` deltaTime, `z` renderTime |
| `cTimeOfDay` | `constants.fxh:83` | `b0+0x20` | `x` = time of day (0 night, 0.5 day, 1 night), `y` = IsDay, `z` = DayProgress, `w` = NightProgress. Only `.y` is used by the scattering (`:37`) |
| `cDayNight` | `constants.fxh:84` | `b0+0x30` | `z` = day value, `w` = night value. Used at `:24` and `:37` |
| `cLgtDirection` | `constants.fxh:128` | `b0+0x130` | (anchor: `ENGINE-LIGHTING.md:211`) |
| `cLgtDirectionUncapped` | `constants.fxh:134` | `b0+0x160` | the direction the light travels; `:19` uses `-cLgtDirectionUncapped`, i.e. toward the sun |
| `cLgtAmbient` / `cLgtDiffuse` | `constants.fxh:136,138` | `b0+0x170`, `b0+0x180` | anchor for the whole `cbPerFrame` layout: `ENGINE-LIGHTING.md:27,357` |
| `cExposure` | `constants.fxh:139` | `b0+0x18c` | post only |
| `cCamPosition` | `constants.fxh:215` | `b1+0x00` | `.y` also feeds the optimization factor (`constants_scattering.fxh:12`) |
| `cProjDesc` | `constants.fxh:218` | `b1+0x30` | `x` near, **`y` far**, `z` FOV, `w` aspect. `.y` = far plane is the extinction denominator (`functions_scattering.fxh:92`) |

The offsets `b0+0x130 / +0x170 / +0x180` are proven against the binary by
`docs/anno1800/engine/ENGINE-LIGHTING.md:27` (`0x141e678a0` writes `cbPerFrame+0x170`/`+0x180`); the rest of the
column is the HLSL packing rule applied to the declaration order in `constants.fxh:79-180`
(INFERRED, consistent with all three anchors).

Helper definitions used by the code above (PROVEN, `include/functions.fxh`):
`ToFloat3(f)` `:8`; `AbsPow` = `pow(abs(x), e)` `:27-30`; `LinearStep` `:78`;
`GammaToLinear(x) = AbsPow(x, 2.2)` `:107-109`; `LinearToGamma(x) = AbsPow(x, 1/2.2)` `:115-117`.

**CORRECTION** to `ENGINE-ATMOSPHERE.md` §2.4: the water call sites are `water_ocean.fx:212` (VS) and
`:702` (PS), not `:8` / `:69-70` (those two lines are the interpolator *declarations*).

---

## 2. The horizon/zenith graphs: the document, the fields, the evaluator

### 2.1 Which shipped document holds them

The graphs are **not** in the local ambient file. `Moderate_01.xml:2` names
`<GlobalName>Moderate_Global_03</>`, and that document is

```
data/config/engine/ambientsettings/global/moderate_global_03.xml
```

(archive path lower-case; `<GlobalName>` is mixed case — the viewer already handles that,
`AmbientSettings.cs:120-127`.)

Element order, and therefore how each section is bounded (PROVEN, read from the shipped file):

```
line   1  <GlobalAmbientInfo><Name>Moderate_Global_03</>
line   2  <AmbientGraph>            size 11
line  71  <DiffuseGraph>            size 13
line 152  <Atmosphere>
line 152    <ScatteringStartGraph>     size 5
line 185    <ScatteringIntensityGraph> size 9
line 242    <ScatteringFallOffGraph>   size 5
line 275    <HorizonColorGraph>        size 14
line 362    <ZenithColorGraph>         size 13
line 443    <HorizonFallOffGraph>      size 6
line 482    <SunColorGraph>            size 13   (last element in the file)
```

Each key is `<i><t>…</><c.r>…</><c.g>…</><c.b>…</><c.a>…</>`. The four "scalar" graphs
(`ScatteringStart`, `ScatteringIntensity`, `ScatteringFallOff`, `HorizonFallOff`) carry a constant
grey rgb `0.627451` in every key and put the value in `c.a` — e.g. `:153-157`:

```
<i><t>0.000000</><c.r>0.627451</><c.g>0.627451</><c.b>0.627451</><c.a>0.053955</>
```

### 2.2 Per-frame evaluation (binary)

PROVEN — `0x141c6e610`, called from `0x141c719f0` (`renderer.c` 65269); the six graphs that matter
here are evaluated and multiplied, and `0x141fc95f0`/`0x141fc97e0` do the interpolation with the
alpha **pre-multiplied** into the rgb (`EvalFloat4`) or read as the value (`EvalScalar`). Full
detail incl. the 1/12 s smoothing and the graph↔variance pairing discrepancy:
`docs/anno1800/engine/ENGINE-ATMOSPHERE.md` §3.2-§3.3. `HorizonFallOffGraph` and `SunColorGraph` are **not**
evaluated there.

### 2.3 Does the viewer's existing graph evaluator apply? — **yes, exactly, as-is**

`src/IslandEditor.Viewer/Environment/AmbientSettings.cs`:

* `LightingKey(Time, Colour, Scale)` with `Scaled => Colour * Scale` (`:286-289`) and
  `LightingGraph.Evaluate(t)` (`:294-319`) doing `b.Scaled*f + a.Scaled*(1-f)` with clamping at both
  ends — **identical** to the engine's `EvalFloat4` (alpha pre-multiplied, linear in `t`, clamped).
  Reuse it unchanged.
* `Graph(text, element, next)` (`:196-214`) bounds a section by the **next top-level element**, which
  is exactly right for the flat FileDB dialect, and the six scattering graphs are each uniquely
  named, so the bound is simply the next graph name:

  ```csharp
  Graph(globalText, "ScatteringStartGraph",     "ScatteringIntensityGraph");
  Graph(globalText, "ScatteringIntensityGraph", "ScatteringFallOffGraph");
  Graph(globalText, "ScatteringFallOffGraph",   "HorizonColorGraph");
  Graph(globalText, "HorizonColorGraph",        "ZenithColorGraph");
  Graph(globalText, "ZenithColorGraph",         "HorizonFallOffGraph");
  Graph(globalText, "HorizonFallOffGraph",      "SunColorGraph");
  Graph(globalText, "SunColorGraph",            null);   // last: section runs to EOF
  ```

  (`SkyAtmosphere.Graph` takes `string? next`; `null` means the section runs to EOF —
  `SkyAtmosphere.cs:185`.)
* The **scalar** graphs need the alpha, not the rgb. `LightingGraph.Evaluate` returns `Colour*Scale`,
  so `.X` of the result is `0.627451 * a`, not `a`. `SkyAtmosphere.Scalar` (`:319-333`) divides the
  pre-multiplied red back out by that grey and reports a key whose rgb is not the format grey. The
  grey `0.627451` is a shipped constant of the *format*, not of the atmosphere.
* `AmbientSettings.Shade` (`:76-90`) applies `pow(x, 2.2)` for the ambient/diffuse **light**
  colours. The scattering colours are uploaded **linear** (graph × variance) and gamma-encoded by the
  post tail, not by `Shade` (`SkyAtmosphere.cs:290`).
* The variances are plain `<r><g><b>` blocks read by `Rgb(text, element)` (`:161-178`) — no change
  needed; `HorizonColorVariance`/`ZenithColorVariance` are grey `float4` with `a = 1` in every
  shipped file (`ENGINE-ATMOSPHERE.md` §3.1).

### 2.4 Worked numbers (checked against the shipped files, not copied)

`Moderate_01` + `Moderate_Global_03`, `t = 0.447917`, by-name pairing (§3.3 of the companion doc):

| quantity | graph value | × variance | `cbScattering` |
|---|---|---|---|
| `ScatteringStartGraph.a` | 0.301066 (keys `:159`…`:163` `0.216095/0.227033`, `:165`…`:169` `0.500000/0.317693`) | 0.23 | `+0x5c` 0.0692 |
| `ScatteringIntensityGraph.a` | 2.0231 (keys `:204`…`:208`, `:210`…`:214`) | 0.60 | `+0x2c` 1.2139 |
| `ScatteringFallOffGraph.a` | 1.5408 (keys `:249`…`:253`, `:255`…`:259`) | 2.20 | `+0x50` 3.3897 |
| `HorizonColorGraph` premult | (1.1242, 1.2028, 1.2175) (keys `:306`…`:310` `0.272727`, `:312`…`:316` `0.501490`) | (1.32,1.32,1.32) | `+0x10` (1.484, 1.588, 1.608) |
| `ZenithColorGraph` premult | (0.1998, 0.6885, 0.9868) (keys `:387`…`:391`, `:393`…`:397`) | (0.584,0.584,0.584) | `+0x00` (0.1167, 0.4022, 0.5766) |
| `HorizonFallOffGraph.a` | 9.2913 (keys `:456`…`:460` `0.497019/9.296696`, `:462`…`:466` `0.779433/9.593416`) | 1.40 | `+0x20` 13.008 |
| `SunColorGraph` premult | (2.1647, 2.0612, 1.6000) (keys `:519`…`:523`, `:525`…`:529`) | — | `+0x30` (INFERRED) |

(each `:a`…`:b` span is `<i><t>…` through `<c.a>…` in `moderate_global_03.xml`)

`tools\annore\atmosphere_eval.py` reproduces this table from the two XML files.

Note the horizon colour is **(1.48, 1.59, 1.61) in linear light — above 1.0**. That matters in §3.

---

## 3. The clear colour

### 3.1 What the engine clears, and what it does not

1. **Depth**: PROVEN. `0x141d60be0` — `rd3d::CFrameBuffer12::Create` (its own log literal
   `"rd3d::CFrameBuffer12::Create"` / `FrameBuffer12.cpp` line `0x6c` at decompiled lines 144-148).
   The depth resource is created with `D3D12_CLEAR_VALUE{ Format, Depth = 1.0f, Stencil = 0 }`:

   ```
   0x141d60fd7  MOV dword ptr [RBP-0x50],EAX              ; CLEAR_VALUE.Format = (&DAT_1451f5920)[depthFmt]
   0x141d60fda  MOVSS XMM0,dword ptr [0x14550d868]        ; 1.0f  (verified: bytes 00 00 80 3f)
   0x141d60fe2  MOVSS dword ptr [RBP-0x4c],XMM0           ; CLEAR_VALUE.DepthStencil.Depth = 1.0
   0x141d60fe7  MOV byte ptr [RBP-0x48],0x0               ; CLEAR_VALUE.DepthStencil.Stencil = 0
   0x141d6101a  MOV dword ptr [RSP+0x20],0x10             ; InitialState = 0x10 (DEPTH_WRITE)
   0x141d6102d  CALL qword ptr [RAX+0xd8]                 ; ID3D12Device::CreateCommittedResource
   ```

   and `0x141d60f5b CMP dword ptr [RBX+0x14],R13D` / `0x141d60f5f JZ 0x141d6166d` returns early when no
   depth format is configured. The **colour** target has no `D3D12_CLEAR_VALUE` at all: it is not
   created here — it is the swapchain buffer, `swapchain->GetBuffer(i, IID_ID3D12Resource, …)` plus a
   render-target view (`docs\anno1800\reference\testings\RD3D-DEVICE12.md` §2.13). So the engine's only
   *declared* clear value in the frame buffer is the depth one.
2. **Colour**: the engine's clear colour is a **runtime variable, not a constant**. PROVEN that the
   variable exists: the engine command name table at `0x1451f0d10` holds the string
   `RENDERENGINE_SET_CLEARCOLOR` at `0x1451e59b0` (entry 17 of the array; verified by walking the
   pointer array from `0x1451f0d10`, whose first entry is `MESSAGE_QUEUE_EXECUTE`). A command that
   *sets* the clear colour means there is no single shipped constant.
3. **NOT FOUND — the clear call itself.** Search performed, stated per `AGENTS.md`:
   * whole-image byte scan of `Anno1800.exe` (430,808,600 bytes, image base `0x140000000`) for
     `CALL qword ptr [r64+disp32]` (`FF /2`, mod=10) with `disp = 0x178` (`ClearDepthStencilView`)
     and `disp = 0x180` (`ClearRenderTargetView`, per the D3D12 SDK vtable order): **233** and
     **114** hits respectively; restricted to the renderer range `0x141c00000..0x142000000`:
     **30** and **57**.
   * the sites decompiled (`0x141de7b60`, `0x141d61fe0`) are calls on the engine's **own**
     command-context vtable (object = `*(*(TLS+0x1560)+0x28)`), where `0x178`/`0x180` mean "transition
     this texture to state N":
     `0x141de7b60` — `0x141de7d48 CALL qword ptr [RAX+0x180]` with `R8D=0xc` (state), `R9D` (subresource)
     and `0x141de7d6d CALL qword ptr [RAX+0x178]` with `R8D=0xd`, `R9D=0xffffffff`;
     `0x141d61fe0` — same pair inside a mip-chain render;
     `0x141dc28d0`, `0x141db83c0` — not decompiled.
   * SIB-addressed forms (`modrm = 0x94`) were not enumerated, so this is "not found in the code
     paths examined", not "does not exist".
   * independently: `docs\anno1800\reference\testings\RD3D-TARGETS.md` §10 records the same negative from the
     target-manager side ("no clear-value constant, colour, or `ClearRenderTargetView`/
     `ClearDepthStencilView` call is reachable from the target manager, the RTT table, or the
     IORecord builder").
   * the pass that draws the sky contains no clear: PROVEN, `0x141dc2670` (the `"Sky (after opaque)"`
     callback registered at `0x141c39680`) only binds renderers (`vtable+0x50`), opens an IO set
     (`0x141cdd150`), draws (`vtable+0xa8` for the sky box, `+0x98` for the moon) and unbinds.

### 3.2 Why the clear colour cannot be observed — the sky covers the screen

This is the part that decides the viewer question, and it is PROVEN from the shader:

* `fx/sky.fx:198-212` `vsSkyBox` projects a **direction**, not a position:
  `output.PositionPS = MUL(float4(positionWS, 0.0), cMtxViewProj);` — `w = 0`, i.e. a sky sphere at
  infinity, which covers the whole frustum by construction — and then
  `:208 output.PositionPS.z = output.PositionPS.w - 0.0001;` puts it at NDC depth ≈ 1 − ε.
* `fx/sky.fx:247-254` `renderstateblock sbSky`: `ZEnable = TRUE; ZFunc = LESS; ZWriteEnable = FALSE;
  AlphaBlendEnable = FALSE;`. Against a depth buffer cleared to **1.0**, `1 − ε < 1` passes `LESS`
  for every pixel that geometry did not already cover, and the shader writes an opaque colour
  (`psSkyBox`, `:231 output.Color.a = 1.0`).
* `fx/sky.fx:312-325` `technique SkyBoxAtmosphere { RenderTarget = RTT_DEFAULT; … }` — the sky goes
  straight into the same colour target the scene was drawn into.

Therefore: **whatever the engine clears the colour target to, no pixel of it survives the frame.**
Any value is observationally equivalent — which is consistent with the clear call not being findable
by value, and is why it must not be copied into the viewer as if it were an art value.

### 3.3 The viewer's clear

* `src\IslandEditor.Viewer\Rendering\Dx12Viewer.cs:1640`
  `private static readonly Color4 ClearColor = new(0f, 0f, 0f, 1f);`
  used at `:6716` `_commandList.ClearRenderTargetView(rtv, ClearColor)`.
* The sky pass covers every pixel (`fx/sky.fx:198-234`), so the clear never reaches the screen. It is
  the neutral `(0,0,0,1)`, not a shipped art value: there is no shipped clear constant (§3.1), and the
  only shipped numbers that describe that region of the frame are the atmosphere graphs, which are
  per-pixel and >1.0 in linear light (§2.4).

---

## 4. Pass order: where the sky runs

PROVEN — `0x141c389b0` (`CRenderEngine::RegisterPasses`, 70 `FUN_141c3d9f0` calls,
`renderer.c` 37049-37127). Each call is `RegisterPass(passId, subId, callback, name)`
(`docs\anno1800\reference\testings\RD3D-PASSBIND.md` §1). Reproduced in registration order, grouped by pass id:

| passId | name | subId | callback |
|---:|---|---:|---|
| `0xe` | Dynamic vegetation generation | 2 | `_guard_check_icall` |
| `0xb` | Terrain / Streets / Decals / CutOut / Model / Props (Z Pre-Pass) | 1,3,4,0,0,2 | `LAB_141c39320` … |
| `0xd` | SDSM Screen-Space Analysis | 0x18 | `LAB_141c39380` |
| `0x9` | Wave Particles | 0x10 | `LAB_141c39390` |
| `0xa` | Model SSR (Z Pre-Pass) / Model SSR / Inland Water SSR | 0,0,9 | `LAB_141c393a0` … |
| `0x12` | Water FFT simulation / Physical waves simulation / SSAO | 8,8,7 | `LAB_141c393d0` … |
| `4..7` | Terrain/CutOut/Cloth/Physics/Ghost/Model/Props **Shadow** (×4 cascades) | 1,0,5,0x12,0x10,0,2 | `FUN_141c39400` … |
| `8` | Model/Prop/Terrain/Cloth/Particle **Reflection** | 0,2,1,5,10 | `LAB_141c394e0` … |
| **`2`** | `"Terrain"` `0x141c39550`, Decals before Streets, Streets, Decals after Streets, `"Debug"` `0x141c395c0`, Models, Props, Cloth, Distance Cluster, `"Underwater"` `0x1451e3ff8`, Physics, Opaque Ghost Effects, **Sky (after opaque)** `0x141dc2670`, Transparent Models before Water, Early Particles, Opaque Arrows, Copy Default | 1,4,3,4,0xf,0,2,5,0x19,0x16,0x12,0x10,**0xb**,0,10,0x14,0xc | — |
| `0x10` | Ocean water rendering | 8 | `LAB_141c396f0` |
| `3` | Render Inland Waters, Transparent Models/Props/Cloth/Physics, Transparent Light Volumes, Bind ReadOnly Depth, Render Water Effects, Transparent Environment, Particles After Transparent, Unbind ReadOnly Depth, Ghost Transparent, Misc (Arrows), Transparent Debug, BorderLine, Undiscovered, Light Lens-Flares, CloudLayer/Rain/Snow | 9,0,2,5,0x12,0xe,0xc,8,0x15,10,0xc,0x10,0x14,0xf,0x13,0x17,0xe,0x15 | — |
| `1` | Post Effects, Phoenix, `"GUI"` `0x14507b7ac`, ImGui, Post-GUI Post Effects, Copy Depth After Transparent, Copy SSR Source Targets | 0xc,0x11,0xd,0xd,0xc,0x18,0xe | `LAB_141c39880` … |

What this settles:

* **Sky is inside the opaque pass (`passId 2`), sub-pass 13 of 17**, after Models/Props/Cloth/Distance
  Cluster/Opaque Ghosts and immediately before `"Transparent Models before Water"` — the name itself
  is the proof that the sky is drawn before the water pass.
* **Water comes after the sky**: `passId 0x10` `"Ocean water rendering"` and `passId 3`
  `"Render Inland Waters"` / `"Render Water Effects"`. So the water's refraction source
  (`cReflectionColorMap`/`RTT_DEFAULT_DEPTH_COPY`, `"Copy Default"` sub-pass 0xc inside pass 2)
  already contains sky colour. The viewer must draw sky **before** water for the same reason.
* **Post runs last**: `passId 1` (`"Post Effects"`, `default.pfx` — chain in
  `ENGINE-ATMOSPHERE.md` §4.1). The atmosphere is therefore fully baked into the HDR colour buffer
  *before* exposure/tone map/LUT.
* Execution order is the pass array at `CRenderEngine+0x348`, iterated by `ExecutePassList`
  `0x141c42170` (frame order: `docs/anno1800/engine/ENGINE-RENDERER.md` §"Frame order"); the table above is the
  inventory + within-pass order, which is what the sky/water/terrain relationship needs.

---

## 5. DX12 binding, as implemented

Nothing here may be typed in as a plausible number; every value is either shipped (XML) or a
`RenderOmission`.

### 5.1 Constant buffers

* `cbScattering` — root CBV, **register b2**, the shipped block is exactly 0x70 bytes / 28 dwords,
  layout as §1.3 (`Dx12Viewer.cs:101-117`). The declaration order is the shipped one: `float3`+`float`
  share a 16-byte register. The viewer's slot also carries the shadow block at dwords 28..47
  (`Dx12Viewer.cs:2933-2948`).
* The per-frame block exposes `cTimeOfDay` (`+0x20`), `cDayNight` (`+0x30`), `cLgtDirection`
  (`+0x130`) and `cLgtDirectionUncapped` (`+0x160`); the scattering reads `.z`/`.w` of `cDayNight`,
  `.y` of `cTimeOfDay`, and `-cLgtDirectionUncapped`. `cCamPosition` (`b1+0x00`) and `cProjDesc.y`
  (far plane, `b1+0x30`) come from the camera.
* `cLgtDirectionUncapped` is the **unclamped** light direction (the shipped `<LightDirection>` is the
  direction the light travels, `AmbientSettings.cs:80-87`), not the clamped `cLgtDirection`.

### 5.2 CPU side

* `SkyAtmosphere.Load` parses `local/<area>.xml` for `<GlobalName>`, `<Time>`,
  `<Atmosphere><SlopeScatteringFactor>` and the scattering variances, and `global/<GlobalName>.xml`
  (§2.1) for the six graphs; `LightingGraph.Evaluate` evaluates them at `<Time>` (§2.3), taking `.a`
  for the scalar graphs.
* The six graph values are multiplied by their same-named variances and uploaded.
  `SlopeScatteringFactor` is read by the engine parser into `CAmbientSettings+0x750`, but it is
  **not** `cbScattering+0x60`: its 1.0 saturates `saturate((dist − start) * factor)` inside one world
  unit, which fogs the whole terrain to `cScatteringHorizonColor` (§1.3, ENGINE-ATMOSPHERE.md §3.4).
  `cbScattering+0x60` is written per frame as `1 / projection far plane`, the distance scale the
  shipped extinction-only overload uses (`functions_scattering.fxh:91-92`), and the missing producer
  is reported as a `RenderOmission`. The camera-height fields and the three sun-disc members remain
  NOT FOUND and use neutral values.

### 5.3 Vertex shader

* `ComputeScattering` (`functions_scattering.fxh:60-83`) is ported verbatim into the terrain and water
  vertex shaders, writing `extinction`/`inscattering` to two interpolators
  (`terrain.fxh:500-501` is the reference layout; `Dx12Viewer.cs:236-249`).
* `SKY_SCATTERING_OPTIMIZATION_FACTOR = float3(0, cCamPosition.y * 0.0008, 0)` is added to the
  normalised view direction inside `ComputeSkyColorHelper` (`:11`) — it is part of the gradient, not
  a debug tweak.

### 5.4 Pixel shader

* Applied **last**, after all lighting and before the alpha/far-clip handling:
  `color = color * extinction + inscattering;` (`:127`), then `alpha *= saturate(extinction.x)`
  (`terrain.fxh:1718`; `Dx12Viewer.cs:735-736`).
* Water: the same, at the end of the ocean PS (`water_ocean.fx:702`), using the `[centroid]`
  interpolators (`:69-70`) — centroid matters because the ocean triangles are small at distance and
  non-centroid interpolation twinkles.

### 5.5 The sky pass

* A **unit sphere** with the position treated as a direction:
  `PositionPS = mul(float4(dir, 0.0), viewProj); PositionPS.z = PositionPS.w - 0.0001;`
  (`sky.fx:198-212`), vertex layout = `float3 PositionOS` + one pad float (`sky.fx:22-26`).
* State: depth **test LESS**, depth **write off**, no blend, cull CW (`sky.fx:247-254`).
* Pixel shader: `atmosphereColor = ComputeSkyColor(normalize(viewDir), float3(1,1,1), v)` — i.e.
  `ComputeSkyColorHelper(..., fallOffFac = 1.0)` at full `scatteringDepth` (`sky.fx:48-55`, `:219`).
  The sky pass binds the shipped `cCloudBoxSparse` and `cSkyBoxNight` cubes (`SkyPass.cs:148-150`);
  `cCloudBoxDense` has no shipped texture — `<CloudBoxDensePath>` is empty in all 82 documents — and
  that is reported.
* Draw order: after opaque terrain/props, **before** the water quad (§4).
* Clear: `ClearRenderTargetView` with the neutral `(0,0,0,1)` (§3.3). Depth clear stays `1.0`
  (matches `CFrameBuffer12::Create`'s `D3D12_CLEAR_VALUE`).

### 5.6 Omission lines

The viewer prints them from `SkyAtmosphere.ReportOmissions` (`SkyAtmosphere.cs:294-301`) and
`Dx12Viewer`: `cScatteringFactor` / `cbScattering+0x60`, the missing or unused
`<SlopeScatteringFactor>`, the uncapped sun direction, and the missing prop aerial perspective.

---

## 6. UNKNOWN / NOT FOUND (do not invent)

1. **The `cbScattering` fill function.** No code writing those seven registers was found
   (`ENGINE-ATMOSPHERE.md` §6.1); the graph↔variance pairing therefore stays as the binary does it
   with the by-name reading recommended, and both tables are in the companion doc.
2. **The engine's clear colour value, and the `ClearRenderTargetView` call.** §3.1 item 3: the search
   is stated there (byte patterns, counts, the call sites decompiled, the SIB limitation). What *is*
   proven is that the value exists as a runtime variable (`RENDERENGINE_SET_CLEARCOLOR`) and that it
   cannot reach the screen (§3.2).
3. `cScatteringRelativeCameraHeight`, `cScatteringCameraHeightFactor`, `cScatteringSunCosOuterAngle`,
   `cScatteringSunFalloff`, `cScatteringSunFactor`, `cScatteringSunColor` (INFERRED =
   `SunColorGraph`) remain unresolved. `SlopeScatteringFactor` input parsing is proven, but nothing
   consumes `CAmbientSettings+0x750` and uploading it to `cbScattering+0x60` fogs the whole terrain
   (§1.3); the register there is the viewer's `1 / farPlane` reconstruction.
4. The **handler** of `RENDERENGINE_SET_CLEARCOLOR`: the name table `0x1451f0d10` has exactly two
   xrefs, both inside `0x141eb6970` — a debug overlay that lists the command names and their
   last-used timestamps (`0x141eb6a94`/`0x141eb6b6b`, `param_2+0x36590` indexed in lockstep with the
   name array). The id → handler mapping is not in the binary image at that table.
5. `cGammaAdjust`'s non-default source (still unknown; §4.2 of the companion doc).
6. `VOLUMETRIC_SCATTERING` (still not found in any shipped variant; the 10-tap march at
   `functions_scattering.fxh:101-125` is dead in every variant inspected).
7. Whether the water pass's `"Copy Default"` (pass 2, subId 0xc) copies colour+depth or depth only —
   relevant if the viewer wants water refraction, not needed for the atmosphere.

---

## 7. Evidence index

Shaders (`data/shaders/**` in `data1.rda`; extracted copy `%TEMP%\opencode\shaders-src`):

| file | lines |
|---|---|
| `include/functions_scattering.fxh` | 9-45, 49-52, 60-83, 88-93, 99-128 |
| `include/constants_scattering.fxh` | 12-13, 18-33, 35 |
| `include/constants.fxh` | 78-84 (b0: cTimer/cTimeOfDay/cDayNight), 126-139 (light block), 212-218 (b1: cCamPosition/cProjDesc) |
| `include/functions.fxh` | 8, 27-30, 78, 107-109, 115-117 |
| `include/functions_sky.fxh` | 5-21, 34-63 |
| `include/terrain.fxh` | 500-501, 610, 708-709, 1712, 1717-1718 |
| `fx/water_ocean.fx` | 69-70, 212, 702 |
| `fx/sky.fx` | 22-26, 48-55, 198-212, 216-234, 247-254, 275-296, 298-310, 312-325 |

Binary (`Anno1800.exe`, image base `0x140000000`, project `ghproj_targets`):

| address | what |
|---|---|
| `0x141c389b0` | `CRenderEngine::RegisterPasses`, 70 `RegisterPass` calls (§4) |
| `0x141c39680` | `"Sky (after opaque)"` registration, callback `0x141dc2670` |
| `0x141dc2670` | sky pass body: bind + draw, **no clear** |
| `0x141c42170` | `ExecutePassList` (pass array at `CRenderEngine+0x348`) |
| `0x141d60be0` | `CFrameBuffer12::Create`, depth `D3D12_CLEAR_VALUE{1.0, 0}` |
| `0x141de7b60` | example: `[RAX+0x180]`/`[RAX+0x178]` = texture-state transition, not a clear |
| `0x141d61fe0` | second example (mip-chain render) |
| `0x1451f0d10` | engine command-name pointer array (`MESSAGE_QUEUE_EXECUTE` …) |
| `0x1451e59b0` | `"RENDERENGINE_SET_CLEARCOLOR"` (entry 17) |
| `0x141eb6970` | the only reader of that array (debug overlay) |
| `0x141c6f9d0` / `0x141fc95f0` / `0x141fc97e0` / `0x141c6e610` | graph read / EvalFloat4 / EvalScalar / per-frame evaluator |
| `0x141da35c0` | sky renderer binding `"cbScattering"` |

Data: `data/config/engine/ambientsettings/global/moderate_global_03.xml:1-559`,
`data/config/engine/ambientsettings/local/Moderate_01.xml:31-95`.

Viewer:
`src/IslandEditor.Viewer/Environment/AmbientSettings.cs:30-45, 76-90, 188-199, 223-240, 368-394`,
`src/IslandEditor.Viewer/Environment/SkyAtmosphere.cs:179-199, 319-333, 294-301`,
`src/IslandEditor.Viewer/Rendering/Dx12Viewer.cs:101-117, 2891-2910, 2924-2952`.

## 7. Ghidra trace of the `cbScattering` fill, 2026-11-07 (project `ghproj_claude`)

Established:

* **`0x141c6e030` is the atmosphere-block serializer**, driven by the `+0x91` read/write flag.
  Keys and their fields: `SlopeScatteringFactor +0x08`, `ScatteringStartVariance +0x10`,
  `ScatteringIntensityVariance +0x18`, `ScatteringFallOffVariance +0x20`,
  `HorizonColorVariance +0x34`, `ZenithColorVariance +0x54`, `HorizonFallOffVariance +0x68`,
  **`SunEnabled +0x6C` (bool)**, `InvertCloudShadows +0x8C`, `CloudShadowParams +0x90`,
  `CloudParams +0xA0`, `SkyCloudDensity +0x3B0`, `Debris +0x3B4`, `Wetness +0x3B8`, `Rain +0x3BC`,
  `RainGust +0x3C0`, `Snow +0x3C4`, `WeatherFogDensity +0x3C8`, `WeatherFogColor +0x3CC`, plus
  `SkyBoxPath` / `CloudBoxDensePath` / `SkyBoxPathNight` strings. Key strings: `0x1451e8478..0x1451e8c38`.
  No sun-disc angle, falloff or gain key exists, so those three registers are computed in code and
  are not shipped values (INFERRED from the absence of a key).
* **The sky renderer's vtable is at `0x1451fbdd0`.** Slot 13 (`0x1451fbe38`) = `0x141da35c0`, the
  shader-resource binder. It looks up `"cbScattering"` (`0x145200600`) and stores the handle at
  `this+0xA8` with a valid flag at `this+0xA0` (`0x141da3baf`). Slot 12 = `0x141da3540` clears both.
  The vtable entry was found with Ghidra Search Memory, because Ghidra records no reference from it.
* **`0x141da2760` (slot 27) is not the scattering fill.** It renders the six sky-cube faces and
  uploads a 0x40-byte per-face matrix. Its `+0xA0..+0xBC` are matrix floats, not the handle. It does
  show the engine's constant-buffer protocol: `vtbl+0x48(cb, src, size)` sets the data, then
  `vtbl+0x38(cb, size)` maps, the bytes are copied, and `vtbl+0x40` / `vtbl+0x50` close it.

Dead ends (do not repeat):

* `0x141c6e030` and `0x141c6e610` have no code references. Every reference Ghidra lists for them,
  and for `0x141da35c0`, is in the PE exception data (`0x159b2d174`, `0x159b2d180`, `0x159b38c4c`)
  or is chained unwind data (`0x145b036d0` / `0x145b03708`: RVA pairs `0x01c6e610 0x01c6e642`, not
  a vtable).
* All four project copies (`ghproj_claude`, `_mine`, `_quick`, `_anim`) have 213,148 functions. Many
  function bodies are one byte long (instructions never disassembled), so Ghidra records no reference
  from them. A reference count of 0 there is a property of the project, not of the code.

Next step: find the `vtbl+0x48(cb, src, 0x70)` call. The `cbScattering` block is 0x70 bytes, so
its source buffer is the 28-dword fill.

## 8. The cbScattering fill: FUN_141da2ef0 (verified 2026-11-07)

Found by the other agent and re-verified here: decompiled in `ghproj_claude`, disassembled
`0x141da30d0-0x141da3250`, and `const 0x14550da78` = `0x400ccccd` = 2.2f.

* Source state: `[0x1462bc7d0]+0x4d60` (`0x141da30eb`). Destination mirror: `[0x1462bc638]+0xd0`.
  Upload: `FUN_141e0d200(sky+0xc8 "cbScattering", sky+0xc0)`, which calls `vtbl+0x48(src+0x10, 0x64)`
  and then `vtbl+0x38` map and copy. The reflection `ByteWidth` is 0x70 (precompiled `.fxo` RDEF,
  SM5 40-byte variable stride).

| field | formula | instruction |
|---|---|---|
| zenith | `powf(state+0x82c..0x834, 2.2)` | `141da3171-31ab` |
| horizon | `powf(state+0x80c..0x814, 2.2)` | `141da310d-3165` |
| sun colour | `powf(state+0x858..0x860, 2.2)` | `141da31bc-31f0` |
| horizon falloff | `state+0x84c * (1, 0.9, 0.75)` | `+0xf0/+0xf8` stores |
| sun cos outer | `cos(state+0x86c)` | `141da3236 CALL 0x144999cf0` |
| sun factor | `state+0x854 ? 1/(cos(state+0x868) - cos(outer)) : 0`; also 0 when `sky+0x13c & 2` | |
| sun falloff | `state+0x870` broadcast | |
| relative camera height / factor | `camera+0x14 / camera+0x144`, `1/(h+1)` | `+0xdc/+0xec` |
| intensity | `(1 - state+0x7f0 * sky+0x138) * state+0x7fc` | `+0xfc` |
| distance falloff | `max(state+0x804, 0.01) * (1, 0.9, 0.75)` | `+0x120..+0x128` |
| start / factor | `start = int(int((1-clamp)*50)*state+0x7f0) + camera+0x140` (camera+0x144 when render flag bit 10 is off); `factor = start < far-5 ? 1/(far-start-5) : 0` | `+0x12c/+0x130` |

The viewer ports the colour power, both falloff multipliers with the 0.01 floor, relative camera
height and its factor, and the sun disc gated by `<SunEnabled>`. The sun-disc state values
(`+0x868/+0x86c/+0x870`) are in no shipped document. The viewer uses the live registers (cos outer
0.99639, factor 283.624, falloff 13) as MEASURED. Intensity, start and factor keep the graph and
1/far reading: `state+0x7f0`, `sky+0x138` and the bit-10 flag are not traced. One live read gave
factor = 0, i.e. no distance scattering in that frame. That has not been generalised.

`<SunAO>`, `<AOIntensity>` and `<SpecOcclusionIntensity>` are local-ambient keys. Moderate_01.xml has
0.13 / 1 / 0.75, equal to the live cbPerFrame+0xE0 read. The viewer now reads them from the document.
