# Water caustics port (Anno 1800 -> `WaterCaustics.hlsl`)

Game: 1800        Topic: water
Status: current
Last verified: 2026-11-12 (doc)
Supersedes: -        Superseded by: -

Date: 2026-11-12. Module: `src/IslandEditor.Viewer/Shaders/WaterCaustics.hlsl` (12,720 bytes, 0
non-ASCII bytes, LF only). Nothing else in the tree was changed by this port: `Water.hlsl`,
`WaterPass.cs`, `Dx12Viewer*.cs`, `PhysicalWavesPass.cs`, `RiverMesh.cs` and `RiverFlowMap.cs` are
owned by the coordinator and other agents.

Status: **the term is ported and compiles; it is not yet called.** `Water.hlsl` still does not
invoke it (its own comment at `:588` says "Caustics (:513) are omitted"), and the module is not
wired into any pass. Wiring is the coordinator's step; the integration contract is section 5.

## 1. What the module contains

| shipped | module | notes |
|---|---|---|
| `functions_water.fxh:104-167` `CalculateWaterCausticIntensity` | `float CausticIntensity(float3 waterPosWS, float3 terrainPosWS, float lerpy, float2 texCoord, float3 physicalNormals, float scale)` (line 123) | argument list and order unchanged |
| `water_ocean.fx:509` fifth argument | `float3 CausticPhysicalNormals(float3 physicalNormalWS, float physWaveHeight)` (line 179) | the shipped pre-composition of `physicalNormals`; optional helper |
| `water_ocean.fx:513` | `float3 ApplyCaustics(float3 refractionColor, float causticIntensity, float3 sunColor, float shadowFinal, float causticsIntensity)` (line 188) | the composition of the caustics vector only; the absorption `:517` and the lerp to the water colour `:521` stay in the host |
| - | `#ifdef CAUSTICS_SELFTEST` block (lines 89-119, 198-218) | module-owned bindings and a trivial `CausticSelfTestPS` entry point so the file compiles alone |

## 2. What is exact, line by line

Every arithmetic line of the shipped function is reproduced with the same operands and the same
order. `:NNN` is `reference/shaders/1800/data/shaders/include/functions_water.fxh`, the module line is
on the right.

| `:NNN` | shipped expression | module |
|---|---|---|
| :106 | `distanceToCam = length(cCamPosition.xyz - terrainPosWS)` | 125 |
| :110-112 | `m = 0.3`, `cc = 0`, `k = 0.25` | 127-131 |
| :113 | `water_depth = (0.5 - terrainPosWS.y) * 0.5` | 132 |
| :127 | `pixelToLight = normalize(float3(1, 0.07, 0))` | 136 |
| :129 | `terrainPosWS.xz -= terrainPosWS.y * pixelToLight.xz` | 138 |
| :131 | `pixelToWaterSurface = pixelToLight * water_depth` | 140 |
| :135-141 | `STATIC_LOOP_HINT` + `for (i = -1..1) for (j = -1..1)` | 143-148 (`[unroll]`, `float` counters) |
| :143 | `samplePos = terrainPosWS.xz * scale * cDisplacementScale * 6.0 + float2(i,j) * k * m` | 150 |
| :145 | `SAMPLETEXTURE2D_LOD(cSmallWaveGradientMap, cLinearWrapSampler, samplePos, 1).xy` | 152 (`SampleLevel(..., 1)`) |
| :149 | `grad = gradientSmall` (large-wave term commented out in the shipped file) | 156 |
| :152 | `n = normalize(float3(grad.x, cTexelLengthX2, grad.y) + physicalNormals * 64.0)` | 159 |
| :154 | `pixelToLightRefracted = m * (pixelToWaterSurface + float3(i*k, 0, j*k)) - 0.25 * float3(n.x, 0, n.z)` | 161 |
| :156 | `cc += 0.12 * max(0, pow(max(0, dot(normalize(refracted), normalize(pixelToLight))), 600.0))` | 163 |
| :161 | `cc *= (50.0 / (50.0 + min(4950, distanceToCam)))` | 168 |
| :164 | `cc *= saturate(-terrainPosWS.y)` | 171 |
| :166 | `return cc` | 173 |
| :509 | `physicalNormalWS * saturate(AbsPow(physWaveHeight, 4.0) * 64.0)`, `scale = 1.0` | 179-182 |
| :513 | `dot(refractionColor.rgb, ToFloat3(1.0)) * cScatteringSunColor * causticIntensity * (0.3 + 0.7 * shadowFinal) * cCausticsIntensity` | 190 |

Macros resolved the way `defines.fxh` resolves them, not reinterpreted: `SAMPLETEXTURE2D_LOD` is
`Texture.SampleLevel(Sampler, uv, mip)` (`defines.fxh:150`), `STATIC_LOOP_HINT` is `[unroll]`
(`defines.fxh:97`), `ToFloat3(1.0)` is `float3(1,1,1)` (`functions.fxh:8`), and `AbsPow(x, e)` is
`pow(abs(x), e)` (`functions.fxh:27-30`, written out at module line 181 so the module needs no host
helper).

**Three shipped parameters are dead.** Inside `:104-167` `waterPosWS` appears only in the parameter
list, `texCoord` only in the parameter list, and `lerpy` only in the parameter list and in one
commented-out line (`:149`). `refraction_disturbance` (`:108`) is never read. All of them are kept so
the signature stays the shipped one, and the module's header records that they are not read. The
single active gradient read is one `SampleLevel`, executed 9 times by the 3x3 loop.

## 3. What is approximated, and why

The module itself invents nothing: it is the shipped function with the shipped call site. The
approximations are all in **what the host must supply**, because the viewer lacks the engine's
per-frame inputs.

### 3.1 `cColorBufferCopy` does not exist yet

`water_ocean.fx:488-489` reads the opaque scene colour at the refracted screen coordinate:

```
float4 refractionColor = DecompressLDR(SAMPLETEXTURE2D_LOD(cColorBufferCopy, cLinearClampSampler, refractionCoord, 0));
       refractionColor = max(0, refractionColor);
```

`ApplyCaustics` therefore takes `refractionColor` as its first argument and the module declares no
texture for it. **The host must supply exactly this:**

| property | value the module expects | source |
|---|---|---|
| content | the opaque scene colour of the frame, i.e. the render target the terrain/props/sky wrote and the water draw has not yet blended into | `water_ocean.fx:488` (`cColorBufferCopy`) |
| resource | `Texture2D<float4>`, a straight copy of `_sceneColor` (`CopyResource`, no resolve other than the MSAA resolve the frame already does) | `Dx12Viewer.Frame.cs:647` resolves the scene target as `R16G16B16A16_FLOAT`; `WaterPass.cs:438` is the same format for the water target |
| format | `R16G16B16A16_FLOAT`, i.e. HDR. Under `HDR_ENABLED` `DecompressLDR` is the identity (`functions.fxh:85-91`); the 4.0 `MAIN_MRT_COMPRESS_FACTOR` of the LDR path (`functions.fxh:92-101`) must **not** be applied. `Water.hlsl:153` already fixes `LDR_COMPRESS_FACTOR` at 1.0 for the same reason | as cited |
| sampler | linear, clamp addressing (`cLinearClampSampler`); the viewer has no `s1` clamp sampler on the water table beyond `waterClamp = s1` (`Water.hlsl:133`) | `water_ocean.fx:488` |
| UV space | normalised `[0,1]^2` of that target, **pixel centre** coordinates: `positionTS.xy / targetSize`. `RENDERTARGETCOORDS2D` (`defines.fxh:193`) only multiplies by `cViewportCropFactor`, which is 1 when the target is the full viewport (the viewer's case) | `water_ocean.fx:477`, `defines.fxh:193` |
| value range | `max(0, sample)` before the call (:489). No sRGB decode and no gamma: the target is linear, and the shipped `DecompressLDR` is a scale only | `:489`, `functions.fxh:85-101` |

Two further shipped steps around that sample are **not** in the module and are the host's call:

- `:477` offsets the sample by `normal.xz * reflectionOffsetFactor * 0.4 * saturate(PosWS.y -
  scenePositionWS.y)` (refraction, faded to zero at the shore) and `:480-486` falls back to
  `sceneCoords` when the refracted sample lands in front of the water. Sampling at the un-offset
  coordinate is a documented approximation (no refraction displacement); it changes which seabed
  pixel the caustics are modulated by, not the caustics formula.
- `:499-502` `refractionHeight`, `viewDepth`, `lightDepth` and `:517` absorption stay in the host;
  `Water.hlsl:474-477` already computes `lightDepth`/`absorption` the same way.

### 3.2 `physicalNormals` with no surf maps bound

`:509` passes the surf normal `physicalNormalWS`. `Water.hlsl` builds it inside the
`waterPhysFlags.x > 0.5` block (`:441`), so the coordinator has to hoist it, and when the surf maps
are unbound there is no normal. The engine always has `cPhysicalWavesNormalMap` bound, so passing
`float3(0,0,0)` (which makes `CausticPhysicalNormals` return 0 and leaves only the W axis of `n`)
is a **viewer substitution** and must be printed as `RenderOmission` on the CPU side, like the other
surf omissions in `Dx12Viewer.Water.cs:274-314`.

### 3.3 `water_depth = (0.5 - terrainPosWS.y) * 0.5` (:113)

Kept verbatim. It is the shipped shader's own literal, so it is not a viewer constant - but note the
implication it carries: the formula treats the water plane as `y = 0` with a `0.5` bias, and it uses
the **seabed** Y, not the water surface Y. If the viewer's sea level (`waterParams.y`, from the
island's data) is not the engine's `0`, this term shifts with it exactly as the shipped shader would.
Changing it would be inventing a constant; it stays.

### 3.4 Mip level 1 exists only if the shipped mip generator resolved

`:145` samples at explicit LOD 1, not auto-mip like `:248-249`. The viewer's
`cSmallWaveGradientMap` is a 10-level chain (`ShippedOceanFftChain.cs:60`, `generate_mips.fx`
`GenerateMipsTex2D`) precisely so that level 1 can be read. When that bytecode does not resolve,
`ShippedOceanFftChain.cs:511/525/609/615` already prints a Warning and the map stays single-level -
in that case the caustics read level 0, which is a blurrier, not wrong, pattern. No new code handles
this; the existing warning covers it.

### 3.5 Not ported (out of scope, listed so it is not mistaken for done)

- The dead map-based caustics of `functions_water.fxh:171-195` (`cWaterCausticsMap`,
  `cWaterCausticsOffset`): commented out in the shipped file; the engine computes the term
  analytically. `cWaterCausticsOffset` = (0.6837616, 0.0, 0.1837616, 0.4) on the capture is the
  phase of that dead path and nothing in this module reads it.
- `cUnderwaterHeightMap` (`water_ocean.fx:117-125`) is a vertex-stage input of the shipped ocean
  shader, not part of `CalculateWaterCausticIntensity`.
- The absorption and the `lerp` to the water colour (`:517-521`), already in `Water.hlsl`.

## 4. Measured constants (never literals in the module)

| constant | value | source | where it enters the module |
|---|---|---|---|
| `cCausticsIntensity` | **0.5** on capture frame 100367 (New World, river/colony region) | `docs/audit/CAPTURE-CROSSREF-1800.md` section 2 (`cbPerFrame`) | `ApplyCaustics(..., causticsIntensity)` argument |
| `<Water><CausticsIntensity>` | the shipped field behind it (`constants.fxh:171`; exe name string `0x1451e8ca8`) | `docs/anno1800/engine/WATER-CROSS-REFERENCE.md` G2 | as above - read from the ambient document, not from the capture |
| `cDisplacementScale` | 0.0039062 | `CAPTURE-CROSSREF-1800.md` section 1 (`cbOceanFFT`) | `CAUSTIC_DISPLACEMENT_SCALE`, default `waterWave.w` (`WaterPass.cs:334`) |
| `cTexelLengthX2` | 16 | same | `CAUSTIC_TEXEL_LENGTH_X2`, default `waterWave2.x` (`WaterPass.cs:335`) |
| `cCamPosition` | (1920.9884, 42.602, 2076.7231) on that frame - a per-frame value, not a constant | same | `CAUSTIC_CAMERA_POSITION`, default `cameraPosition` (`b0`) |
| `cScatteringSunColor` | `cbScattering +0x30` | `constants_scattering.fxh:26` | `ApplyCaustics(..., sunColor, ...)` argument (`waterSun.rgb`) |
| `cAbsorption` 4.0, `cWaterViewDepth` 27.9, `cWaterLightDepth` 13.7 | measured on that frame | same section 2 | already in `Water.hlsl:471-477`; not part of this module |

The module's only literals are the shipped ones in section 2 plus, in the `CAUSTICS_SELFTEST` block
only, the two measured `cbOceanFFT` values (0.0039062, 16) and the capture's 0.5, each with a comment
naming the capture. Nothing in the selftest block is reachable from a pass.

The coordinator's pass already uploads the data value: `WaterPass.cs:377` writes
`_causticsIntensity` to `target[126]`, which is `waterPhysFlags.z` of the `b1` `WaterFrame` block
(`Water.hlsl:76`). `WaterSettings.cs:78` prints `water.caustics` as an omission when the ambient
document has no `<CausticsIntensity>`. The module does not care which lane it is: it takes the value
as an argument, so no binding decision is duplicated here.

## 5. Integration contract

The shipped call site is one statement. In the viewer, with `Water.hlsl`'s own identifiers:

```hlsl
float3 refraction = max(0.0f, sceneCopy.SampleLevel(waterClamp, refractionCoord, 0).rgb);   // :488-489
float3 surfNormal = waterPhysFlags.x > 0.5f ? physicalNormalWS : float3(0.0f, 0.0f, 0.0f);  // :509

float causticIntensity = CausticIntensity(surfaceWS, bed.xyz, waterDepthAvg, uv,
                                         CausticPhysicalNormals(surfNormal, physWaveHeight), 1.0f);
float3 caustics = ApplyCaustics(refraction, causticIntensity, waterSun.rgb, shadowFinal, waterPhysFlags.z);

refraction = (refraction + caustics) * absorption;                        // :519
composed = lerp(refraction, colour, refractionLerp);                      // :521
```

The module's five file-scope inputs are `#define`s that default to `Water.hlsl`'s identifiers
(`smallWaveGradient` t50, `waterWrap` s0, `cameraPosition`, `waterWave.w`, `waterWave2.x`), so the
include works with no other edit. A host that names them differently `#define`s the macros first.
The 3x3 loop means the term is a **pixel-shader-only** call: it reads the gradient map nine times.

**`#include` does not resolve through the viewer's embedded-shader loader today.** Evidence
(section 6, probe 4/5): `Dx12Viewer.CompileShader` passes the *source string* with a null include
handler and `name` as the bare file name (`Dx12Viewer.Pipelines.cs:515`), so
`#include "WaterCaustics.hlsl"` fails with `fatal error: 'WaterCaustics.hlsl' file not found`, while
the same source compiles when `name` is the shader's **absolute path** (the module sits next to
`Water.hlsl`). Two working options, both in the coordinator's files:

1. concatenate the module text into the water source before `CompileShader` (no loader change), or
2. pass the real path as `CompileShader`'s `name` argument (one line in `Dx12Viewer.Pipelines.cs`).

The file is already picked up as an embedded resource by `Shaders\*.hlsl`
(`IslandEditor.Viewer.csproj:54`), which is what `ShaderSources.Load("WaterCaustics.hlsl")` reads,
and `ShaderSourcesTests`' ASCII/LF checks apply to it: 0 bytes >= 0x80, 0 CR bytes.

## 6. Compile proof

Two independent compilers, both PASS. No temp hook is left in the repo.

**(a) `dxc.exe` from the Windows SDK, standalone** (the `#ifdef` entry point):

```
"C:\Program Files (x86)\Windows Kits\10\bin\10.0.26100.0\x64\dxc.exe" -T ps_6_0 ^
  -E CausticSelfTestPS -D CAUSTICS_SELFTEST -Fo %TEMP%\opencode\caust-selftest.dxil ^
  src\IslandEditor.Viewer\Shaders\WaterCaustics.hlsl
  -> exit 0
```

**(b) The viewer's own DXC call**, `Vortice.Dxc 3.8.3`, same `DxcCompiler.Compile(stage, source,
entry, options, name, null, null, [])` and `ShaderModel.Model6_0` that
`Dx12Viewer.Pipelines.cs:512-521` uses, run from a throwaway console project in `%TEMP%` (no repo
build, so the running 301-island gate was not disturbed):

| probe | source | entry | result |
|---|---|---|---|
| 1 | module with `#define CAUSTICS_SELFTEST` | `ps_6_0 / CausticSelfTestPS` | PASS, 4,148 bytes |
| 2 | `Water.hlsl` + module text + the single call above | `ps_6_0 / CausticHostPS` | PASS, 5,144 bytes |
| 3 | `Water.hlsl` + module text | `WaterPS` / `WaterVS` / `RiverPS` / `RiverVS` | PASS (14,216 / 2,320 / 4,780 / 2,584 bytes) |
| 4 | `Water.hlsl` + `#include "WaterCaustics.hlsl"`, bare source name | `ps_6_0 / WaterPS` | **FAIL**: `Water.hlsl:700:10: fatal error: 'WaterCaustics.hlsl' file not found` |
| 5 | same source, `name` = absolute path of `Water.hlsl` | `ps_6_0 / WaterPS` | PASS, 14,216 bytes |

Probe 3 is the important one: the module compiles against `Water.hlsl`'s **real** declarations and
its presence changes none of the host's four entry points. Probe 4 is the include-handler finding of
section 5.

A `dxc.exe` harness against copies of both files in `%TEMP%\opencode\caust-harness` gave the same
result for `CausticHostPS`/`WaterPS`/`WaterVS`/`RiverPS` (all exit 0), so the two compilers agree.

**(c) Equivalence proof against the shipped function itself.** The port is not only textually
line-for-line (`section 2`), it compiles to the same code. Two temp shaders in
`%TEMP%\opencode\caust-equiv`, each with a `ps_6_0` entry point that makes exactly the same call:

- `shipped.hlsl`: `functions_water.fxh:104-167` copied **verbatim** (lines extracted from the file by
  script, not retyped), with a shim supplying `cSmallWaveGradientMap`(t0), `cLinearWrapSampler`(s0),
  `cCamPosition`, `cDisplacementScale` 0.0039062, `cTexelLengthX2` 16, and `STATIC_LOOP_HINT`/
  `SAMPLETEXTURE2D_LOD` as `defines.fxh` defines them;
- `port.hlsl`: `#define CAUSTICS_SELFTEST` + `#include "WaterCaustics.hlsl"` + the same entry point
  written against `CausticIntensity`/`CausticPhysicalNormals`/`ApplyCaustics`.

```
dxc -T ps_6_0 -E Entry -Fc shipped.asm.txt shipped.hlsl   -> exit 0
dxc -T ps_6_0 -E Entry -Fc port.asm.txt    port.hlsl      -> exit 0
Compare-Object (hash/comment/blank lines excluded)        -> 0 differences, 358 asm lines each
```

Recompiled with the module's symbols renamed to the shipped ones
(`#define CausticIntensity CalculateWaterCausticIntensity`) the assembly is still identical, so the
only thing separating the two is the function's name. The `.dxil` containers differ (8 bytes), which
is the embedded source name, not an instruction.

Nothing else was built: an earlier attempt with `dotnet test -p:BaseIntermediateOutputPath=%TEMP%\...`
failed because several projects share that one intermediate folder (`NETSDK1005`) before it compiled
anything; it left `tests\IslandEditor.Tests\artifacts\caust-tests\`, now deleted, and the temporary
test file was removed. The gate-running `artifacts\wtest-*` folders were not touched.

## 7. Not verified here (remaining UNKNOWNs)

1. **No frame diff.** The term has never been rendered: it is not called yet, so there is no evidence
   that the pattern looks like the game's. Per `AGENTS.md` this is "delivered to the pass", not
   "delivered to the frame".
2. **The capture's constant block is not the island's data.** `cCausticsIntensity` 0.5 comes from a
   New World colony region on frame 100367; `WaterSettings.cs:82` notes "Moderate 1.0 per
   REGION-WATER.md". Which island/region a viewer run gets depends on its ambient document, and the
   two disagree - the port takes whatever the document says, so this is a data question, not a port
   question.
3. **`cSmallWaveGradientMap`'s shipped format is not re-established here.** The viewer binds
   `R16G16B16A16_FLOAT`, x/y read as the gradient (existing `Water.hlsl:112` usage). The capture shows
   the SRV but this port did not re-read its `DXGI_FORMAT`; the caustics only consume `.xy` and
   `.x`/`.y` are already used by the shipped normal path with the same interpretation.
4. **`reflectionOffsetFactor` (:477)** was not looked up; the refraction-offset approximation of
   section 3.1 says "offset omitted", so its value is not needed until that is implemented.
5. **Whether the 0.5 bias in `:113` is a sea-level offset or a tuning constant** is not established
   from the exe. It is used as shipped; the question only matters if a future change wants to make it
   island-relative.
