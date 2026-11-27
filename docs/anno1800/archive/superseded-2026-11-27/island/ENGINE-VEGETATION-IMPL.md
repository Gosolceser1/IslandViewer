# ENGINE-VEGETATION-IMPL — implementing the two prop omissions

Game: 1800        Topic: island
Status: current
Last verified: 2026-11-13 (mtime)
Supersedes: -        Superseded by: -

Scope: the two `RenderOmission` lines the viewer printed before the culls were written —

```
vegetation fade: PropFadeDistanceMultiplier / ObjectViewDistance fade (docs/anno1800/engine/ENGINE-VEGETATION.md) is not applied; all instances draw
prop shading: .prp normal maps, glow, the Plant foliage mask (COLOR0) and terrain integration are not applied (docs/anno1800/engine/ENGINE-PROP-SHADING.md)
```

> **Status.** The first line is now **implemented and removed**: `Dx12Viewer.DrawProps` applies
> `ObjectViewDistance` (with the type-dependent `PropFadeDistanceMultiplier` / `240` scale) and
> `MinimumObjectSizeInPixels`; see `docs/anno1800/engine/ENGINE-GRAPHICS-SETTINGS.md` §5. The second line is still
> printed. What is **not** yet done from the fade family is the per-instance alpha ramp at
> `renderer.c` 270413–270422 (`alpha = clamp((R² − d²) / (0.3·R²), 0, 1)`), which needs a per-instance
> alpha the prop constant block does not carry — the cull drops instances instead of fading them.

This file does **not** restate `docs/anno1800/engine/ENGINE-VEGETATION.md` or `docs/anno1800/engine/ENGINE-PROP-SHADING.md`; it adds the
shipped code, the constant provenance and the pass structure needed to actually write the code. Where
those two documents already prove something, the row points at them.

Everything below is read from **the engine's own shipped HLSL** (`data/shaders/fx/*.fx`,
`data/shaders/include/*.fxh`, 89 + 67 files — the only two directories in the archive containing shader
source, `docs/anno1800/engine/ENGINE-PROP-SHADING.md` §1) or from `Anno1800.exe` via Ghidra project **`ghproj_cfg`**.
Each claim carries `file:line` or `address + the decompiled line`. Anything not found is listed as
UNKNOWN with the scan that was run.

---

## 0. HEADLINE — the packed-normal divisor is **255** (long-standing UNKNOWN, closed)

`src\IslandEditor.Viewer\Assets\RdmMesh.cs:324-355` prints

> *"no address and no shipped prop vertex shader was found, so the divisor 255 is UNKNOWN"*
> (`RdmMesh.cs:355`)

That statement is now **false on both counts**, and the divisor is **255**. Four independent facts:

**(1) The shipped prop vertex shader contains no divisor at all — it is a pure un-bias.**

```hlsl
prop_plant.fx:420:	float3 normalOS	   = input.NormalOS.xyz    * 2.0 - 1.0;
prop_plant.fx:418:	float3 tangentOS   = input.TangentOS.xyz   * 2.0 - 1.0;
prop_plant.fx:419:	float3 bitangentOS = input.BitangentOS.xyz * 2.0 - 1.0;
```

The other five families call the same expression through a helper:

```hlsl
include/functions.fxh:138:	void UnBias(inout float   x)		{ x = x * 2 - 1; }
include/functions.fxh:140:	void UnBias(inout float3 x)		{ x = x * 2 - 1; }
include/functions.fxh:141:	void UnBias(inout float4 x)		{ x = x * 2 - 1; }
```

called at `prop_simple_pbr.fx:104,108,111` (`UnpackPropVertexInput`), `prop_terrain.fx:274,277,280`
(`UnpackVertexInput`), `prop_decal.fx:171,174,177`, `prop_impostor.fx:235,239,242`.

**(2) The shader input is declared as a normalised float, so the division happens in the input
assembler.**

```hlsl
prop_plant.fx:344:	struct VSInputPlant
prop_plant.fx:346:		float3 PositionOS	: SV_Position;
prop_plant.fx:347:		float4 NormalOS		: NORMAL(0);
prop_plant.fx:348:		float4 TangentOS	: TANGENT(0);
prop_plant.fx:349:		float4 BitangentOS	: BINORMAL(0);
```

`float4 NormalOS : NORMAL(0)` cannot be fed from an integer vertex format — a `_UINT`/`_SINT` vertex
buffer bound to a `float` element is an invalid PSO. So the element must be `_UNORM` or `_SNORM`, and
only those two do the divide for you.

**(3) The engine's input-layout builder takes the format from one 19-entry DXGI table, and the only
8-bit-per-channel entry in it is `R8G8B8A8_UNORM`.**

`CEffectFilePass12::BuildInputLayout` @ **`0x141d4d050`**:

```c
// decompiled FUN_141d4d050
uStack_60 = *(undefined8 *)(&UNK_1451fd4a0 + (longlong)(int)puVar8[-2] * 8);   // semantic name
uStack_54 = *(undefined4 *)(&UNK_1451f4f30 + (longlong)(int)puVar8[-1] * 4);   // DXGI_FORMAT
uStack_50 = puVar8[4];                                                          // InputSlot
uStack_4c = puVar8[1];                                                          // AlignedByteOffset
```

`hex 0x1451f4f30` (20 dwords, dumped in `ghproj_cfg`):

```
1451f4f30  29 00 00 00 10 00 00 00 06 00 00 00 02 00 00 00  )...............
1451f4f40  22 00 00 00 0a 00 00 00 1c 00 00 00 26 00 00 00  "...........&...
1451f4f50  0e 00 00 00 24 00 00 00 0c 00 00 00 2b 00 00 00  ....$.......+...
1451f4f60  12 00 00 00 08 00 00 00 04 00 00 00 2a 00 00 00  ............*...
1451f4f70  11 00 00 00 07 00 00 00 03 00 00 00 00 00 00 00  ................
dwords: [41, 16, 6, 2, 34, 10, 28, 38, 14, 36, 12, 43, 18, 8, 4, 42, 17, 7, 3, 0]
```

| index | value | `DXGI_FORMAT` | | index | value | `DXGI_FORMAT` |
|---:|---:|---|---|---:|---:|---|
| 0 | 41 | `R32_FLOAT` | | 10 | 12 | `R16G16B16A16_UINT` |
| 1 | 16 | `R32G32_FLOAT` | | 11 | 43 | `R32_SINT` |
| 2 | 6 | `R32G32B32_FLOAT` | | 12 | 18 | `R32G32_SINT` |
| 3 | 2 | `R32G32B32A32_FLOAT` | | 13 | 8 | `R32G32B32_SINT` |
| 4 | 34 | `R16G16_FLOAT` | | 14 | 4 | `R32G32B32A32_SINT` |
| 5 | 10 | `R16G16B16A16_FLOAT` | | 15 | 42 | `R32_UINT` |
| **6** | **28** | **`R8G8B8A8_UNORM`** | | 16 | 17 | `R32G32_UINT` |
| 7 | 38 | `R16G16_SINT` | | 17 | 7 | `R32G32B32_UINT` |
| 8 | 14 | `R16G16B16A16_SINT` | | 18 | 3 | `R32G32B32A32_UINT` |
| 9 | 36 | `R16G16_UINT` | | 19 | 0 | terminator |

Index 6 is the **only** 8-bit-per-channel entry. There is no `R8G8B8A8_SNORM` (31),
`R8G8B8A8_UINT` (30) or `R8G8B8A8_SINT` (32) anywhere in the table, so a 4-byte `N4b` element can
only be bound as `R8G8B8A8_UNORM`.

**(4) D3D `_UNORM` 8-bit conversion is `c / 255`.** Composing (1) with that rule:

```
normalOS.x = 2 · (byte / 255) − 1  =  2·byte/255 − 1
```

which is **exactly** what `RdmMesh.ReadNormal` already computes
(`RdmMesh.cs:357`, `float x = data[at] * (2f / 255f) - 1f;`).

Two corroborating details:

* `UnSwizzle` is **commented out** at every call site (`prop_simple_pbr.fx:105,109,112`,
  `prop_terrain.fx:275,278,281`, `prop_decal.fx:172,175,178`, `prop_impostor.fx:236,240,243`), so
  there is no channel reorder — `x,y,z` are the stored bytes 0,1,2 and byte 3 is padding.
* The `.prp` `<VertexFormat>` string (`P4h_N4b_G4b_B4b_T2h`) is **authoring metadata only**: an
  ASCII scan of every initialised block of `Anno1800.exe` for `"P4h_N4b"` returns **0 hits**, so the
  exe never parses it. The real layout is the `.rdm` descriptor list plus the effect's vertex
  declaration. Do not build a parser around that string.

**Action:** delete the `PackedNormalReported` `RenderOmission` and its `UNKNOWN` note in
`RdmMesh.cs:324-355`; replace the justification with the four lines above. The decode itself does
not change.

---

# PART A — vegetation / object fade

## A.1 The shipped shader that implements the fade

Exactly one function does it. `include/functions.fxh:630-640`:

```hlsl
functions.fxh:630: /// Clips pixels with a dithering pattern, based on an specific alpha value.
functions.fxh:631: /** The dither mask can optionally be inverted (e.g. for blending two LOD meshes). */
functions.fxh:632: void DitheredClip(float2 screenPos, float alpha, bool invert)
functions.fxh:633: {
functions.fxh:634: 	float2x2 m = { screenPos.x, 0.9, screenPos.y, 0.4 };
functions.fxh:635: 	float	 v = frac(determinant(m));
functions.fxh:636:
functions.fxh:637: 	v = (invert) ? (alpha - v) : (v - alpha);
functions.fxh:638:
functions.fxh:639: 	clip(v);
functions.fxh:640: }
```

`float2x2 m = {a,b,c,d}` fills row-major (`m[0]=(a,b)`, `m[1]=(c,d)`), so
`determinant(m) = 0.4·x − 0.9·y` and therefore *(expansion derived from HLSL row-major
initialisation — not a separate engine fact)*:

```
v = frac(0.4 · screenX − 0.9 · screenY)                     // a fixed per-pixel threshold in [0,1)
invert = true   (cPropFadeType > 0):  clip(alpha − v)   ->  coverage = alpha
invert = false  (cPropFadeType == 0): clip(v − alpha)   ->  coverage = 1 − alpha
```

`SV_Position.xy` in a pixel shader is the pixel centre, so the threshold pattern repeats every
**2.5 px in x** and **1.111 px in y**. It is a fixed pattern, not a per-frame random one.

There is no second fade path. `prop_culler.fx` (the GPU instance culler) contains no `fade` and no
`alpha` at all — its only distance term is the shadow-cascade `SplitDistance`
(`prop_culler.fx:157,167,174,178-179,255-256`). Culling and fading are separate.

## A.2 Where the multiplier lives — **not in any shader**

`PropFadeDistanceMultiplier` and `ObjectViewDistance` reach **no** constant block. Absence scan over
all **156** shipped shader files (89 `.fx` + 67 `.fxh`, case-sensitive `\bterm\b`):

| term | hits | files |
|---|---:|---:|
| `PropFadeDistanceMultiplier` | **0** | 0 |
| `ObjectViewDistance` | **0** | 0 |
| `ViewDistance` | **0** | 0 |

The multiplier is read **once, on the CPU**, in the per-frame instance pass `0x141da6d90`:

```c
// decompiled FUN_141da6d90  (==== renderer.c 270369-270452 per docs/anno1800/engine/ENGINE-VEGETATION.md §3.2)
// --- once per pass, before the instance loop ---
OV2   = *(float *)(_DAT_1462bc5e8 + 0x9c);        // ObjectViewDistance²
m     = *(float *)(_DAT_1462bc5e8 + 0xbc);        // PropFadeDistanceMultiplier
cell  = (float)FUN_141eba140();                   // cluster cell size, 32.0 fallback
R2    = cell * cell;
if (OV2 / m <= cell * cell) { R2 = OV2 / m; }     // R² = min(cell², OV²/m)

// --- per instance ---
dx = inst->[0x44] - cam->[0x14];
dy = inst->[0x40] - cam->[0x10];
dz = inst->[0x48] - cam->[0x18];
d2 = dx*dx + dy*dy + dz*dz;
if (d2 < R2) {                                    // only inside R² (no else branch)
    denom = R2 * 0.7f - R2;                       // = −0.3·R²   (0.7 @ 0x14550d794)
    a     = (d2 - R2) / denom;                    // = (R²−d²)/(0.3·R²)
    a     = (a < 0.0f) ? 0.0f : a;
    a     = (a > 1.0f) ? 1.0f : a;
    *(float *)((longlong)inst + 0x74) = a;        // per-instance alpha
    ...
}
```

So the alpha the shader sees is a **precomputed per-instance float**; the shader's only job is to
dither it.

**Is the quality block's `ObjectViewDistance` the same value?** Yes — `CEngineSettings+0x98` is the
field `<ObjectViewDistance>` writes (`renderer.c:65362`, `docs/anno1800/engine/ENGINE-VEGETATION.md` §3.1) and
`+0x9c` is its square, which is the one `0x141da6d90` divides. Two caveats that change the number:

* **The stale-square quirk** (`docs/anno1800/engine/ENGINE-VEGETATION.md` §3.1): the squaring runs only on the
  binary-deserialise path, so with `enginesettings/default.xml` `+0x9c` may still hold the compiled
  default `800² = 640000`. §3.4 of that doc gives both variants; use the squared XML value and print
  the alternative as a `RenderOmission` note, since which path is live is still UNKNOWN there.
* `+0xbc` is **not** squared anywhere — `OV² / multiplier` is a squared distance divided by a plain
  scalar, so the linear radius is `OV / √multiplier`.

## A.3 The constant block

```hlsl
include/constants_prop.fxh:17: // All shared shader constants used by the prop shaders
include/constants_prop.fxh:18: shared root_descriptor12 cbuffer cbProp
include/constants_prop.fxh:19: {
include/constants_prop.fxh:20: 	// cPropInstanceData[] holds all the per-instance data for a batch
include/constants_prop.fxh:21: 	float4 cPropInstanceData[MAX_NUM_PROP_CONSTANTS];
include/constants_prop.fxh:22:
include/constants_prop.fxh:23: 	float  cPropFadeType;	// 1 = fade in, 0 = fade out
include/constants_prop.fxh:24: }
include/constants_prop.fxh:11: #define MAX_NUM_PROP_CONSTANTS	   2048
```

Four `float4` per instance, `instanceID * 4 + 0..3`:

```hlsl
include/functions_prop.fxh:  data0 = cPropInstanceData[instanceID * 4 + 0];
include/functions_prop.fxh:  data1 = cPropInstanceData[instanceID * 4 + 1];
include/functions_prop.fxh:  data2 = cPropInstanceData[instanceID * 4 + 2];
include/functions_prop.fxh:  data3 = cPropInstanceData[instanceID * 4 + 3];
```

**`data0.w` is the fade alpha, in every prop family:**

| family | reads `data0.w` | declares the interpolant | saturates it into the PS input |
|---|---|---|---|
| Plant | `prop_plant.fx:405` | `prop_plant.fx:375` | `prop_plant.fx:527` |
| Plant (shadow VS) | `prop_plant.fx:740` | `prop_plant.fx:701` | `prop_plant.fx:806` |
| Plant (normals/depth VS) | `prop_plant.fx:913` | `prop_plant.fx:881` | `prop_plant.fx:968` |
| SimplePBR | `prop_simple_pbr.fx:140` | `prop_simple_pbr.fx:91` | `prop_simple_pbr.fx:171` |
| Terrain | `prop_terrain.fx:347` | `prop_terrain.fx:261` | `prop_terrain.fx:376` |
| Grass / Pebble | `prop_terrain_object.fxh:294,540,706` | `:264,513,678` | `:383,611,775` |
| Decal Detail | `prop_decal_detail.fx:212,381,512` | `:188,356,484` | `:270,430,560` |
| Impostor | `prop_impostor.fx:271,402` | `:222,374` | `:296,427` |

The interpolant is always `[nointerpolation]` — **per instance, not per vertex**.

## A.4 `cPropFadeType` — the producer, proven

`cPropFadeType` is the **pass index of a two-pass LOD cross-fade**. Three addresses:

**(a) The write.** `MOVSS dword ptr [R15 + 0x8020],XMM0` @ **`0x141f20845`**, inside
`FUN_141f200c0` (= the body reached from the Props draw `0x141f07a90` → `FUN_141f08440` →
`FUN_141f200c0`). The decompiled line is

```c
*(float *)(param_1 + 0x8020) = (float)iVar9;
```

where `iVar9 = iStack_64` is the loop counter of `do { … } while (iStack_64 < 2);`.

**(b) The offset is the `cPropFadeType` slot.** The cbuffer mirror starts at `param_1 + 0x20`
(`FUN_141f095e0`: `FUN_1443d82b0(param_1 + 0x20, …, 0x8004)` and
`(**(code **)(*plVar1 + 0x48))(plVar1, param_1 + 0x20, 0x8004)`). Therefore

```
0x8020 − 0x20 = 0x8000 = 32768 = 2048 × 16 = sizeof(cPropInstanceData)
0x8000 + 4    = 32772 = 0x8004 = the upload size  = sizeof(cbProp)
```

i.e. `param_1 + 0x8020` is the single float that follows the 2048-float4 instance array — exactly
`cPropFadeType` in `constants_prop.fxh:21-23`. The two independent numbers agree.

**(c) What the two passes are.** `FUN_141f08450` fills the two LOD indices:

```c
// decompiled FUN_141f08450
*param_2 = *(byte *)(param_4 + 0x80) & 7;                 // pass 0  ("previous")
*param_3 = (byte)(*(uint *)(param_4 + 0x80) >> 3) & 7;    // pass 1  ("current")
```

and `0x141da6d90` is the writer of bits 3..5 (`inst->[0x10] = (inst->[0x10] & ~0x38) | (lod & 7) << 3;`,
`renderer.c:270450-270452`). In `FUN_141f200c0`:

```c
uStack_50 = (uint)bVar15;
if (abStack_68[0] == bVar15) { uStack_50 = 5; }   // LOD 5 == cull: pass 0 suppressed when equal
...
do { … if (*puVar11 < 5) { lVar12 = *puVar11 * 0x58; … } iStack_64++; puVar11++; } while (iStack_64 < 2);
```

So:

| pass `k` | `cPropFadeType` | LOD index | `DitheredClip` invert | coverage |
|---:|---:|---|---|---|
| 0 | **0** | `record+0x80 & 7` (previous) | `false` | `1 − alpha` |
| 1 | **1** | `(record+0x80 >> 3) & 7` (current) | `true` | `alpha` |

In steady state the two LOD indices are equal, pass 0 is suppressed (`uStack_50 = 5`), and **the
single drawn mesh is pass 1 with coverage `alpha`**. The two passes exist so that a LOD switch
cross-fades instead of popping: the outgoing LOD gets the complementary dither mask, so the pair
covers every pixel exactly once.

## A.5 Fade shape — the four answers

| question | answer | proof |
|---|---|---|
| linear, smoothstep or dithered? | **dithered** — a fixed 2-D threshold pattern in screen space, no interpolation curve at all | `functions.fxh:634-639` |
| does it fade alpha or scale the instance? | **neither**: it *discards* pixels. Nothing is blended and no vertex moves | `clip(v)` is the only effect; the VS writes `output.FadeState` and never reads it back into `positionWS` (`prop_plant.fx:427` vs `:527`, `prop_simple_pbr.fx:145` vs `:171`) |
| per instance or per vertex? | **per instance alpha, per pixel threshold** | `[nointerpolation] float FadeState` (A.3 table) + `input.Position.xy` in the PS |
| at what distance? | `alpha = clamp((R²−d²)/(0.3·R²), 0, 1)`, `R² = min(cell², OV²/m)`; cull when `D² > OV²` | `0x141da6d90`, `0x141e50380` (`docs/anno1800/engine/ENGINE-VEGETATION.md` §3.2-3.3) |

Numeric consequences at the shipped `enginesettings/default.xml` tiers (`OV/√m`):

| tier | `OV` | `m` | `R = OV/√m` | alpha = 1 up to `0.837·R` | alpha = 0 at |
|---|---:|---:|---:|---:|---:|
| 0 | 300 | 120 | 27.4 | 22.9 | 27.4 |
| 1 | 325 | 50 | 46.0 | 38.5 | 46.0 |
| 2 | 350 | 30 | 63.9 | 53.5 | 63.9 |
| 3 | 400 | 20 | 89.4 | 74.9 | 89.4 |
| 4 | 500 | 20 | 111.8 | 93.6 | 111.8 |

**But `R` is clamped by the cluster cell size, and that clamp is the term that usually wins.**
`FUN_141eba140` @ `0x141eba140` is fully decoded now:

```c
float FUN_141eba140(void)
{
  if (no session / no cluster list) return 32.0;
  fVar3 = (float)FUN_144b9b450(*(float *)(_DAT_1462bc808 + 0x13c) * 0.5);  // tan(½·fov-ish)
  iVar1 = *(int *)(lVar2 + 0x100);
  fVar4 = (float)FUN_141de3b60();
  return (float)(uint)(iVar1 << 5) / (fVar4 * (fVar3 + fVar3));            // 32·iVar1 / (2·fVar4·tan)
}
```

with `FUN_141de3b60` @ `0x141de3b60` = `pow2(settings+0x16c) · (512 / height)`, `height` clamped to
`≤ 1200`. So the cell size is a **screen-space-to-world** quantity (view height, FOV and two engine
settings), not the `32.0` fallback — the fallback is only the no-session branch. Its numeric value is
a runtime quantity: **UNKNOWN** (see A.9). The practical reading:

```
R = min( cellSize(viewHeight, fov, settings+0xb0, settings+0x16c, cluster level),  OV/√m )
```

The multiplier is therefore the *binding* term only while `OV/√m < cellSize`. A viewer that drops
the cell clamp and uses `R = OV/√m` will fade **later** than the game; it must say so.

LOD/cull distance uses the multiplier only for two of the nine `Prop/Type` values
(`docs/anno1800/engine/ENGINE-VEGETATION.md` §3.2 already proves the table; repeated here only because it is the one
place a reader gets it wrong):

| `Prop/Type` | index | `D²` fed to `FUN_141e50380` |
|---|---:|---|
| `Decal Detail` | 7 | `d² · 240` |
| everything else (`Plant`, `SimplePBR`, `Arctic`, `Decal`, `Terrain`, `Impostor`, **and `Grass`/`Pebble`**) | 2,3 and 0,1,4,5,6,8 | `d² · PropFadeDistanceMultiplier` for 0,1,4,5,6,8; **`d²` unchanged for 2,3** |

**Corrected 2026-11-13** from the instructions: `0x141da6fff LEA EAX,[RCX-2]`, `0x141da7002 CMP EAX,1`,
`0x141da7005 JBE 0x141da7020` — types 2 (`Grass`) and 3 (`Pebble`) jump **past** the
`0x141da700e MULSS XMM2,[RAX+0xbc]`, so their factor is 1.0, not the multiplier.
Evidence: `docs/audit/ENGINE-PERFORMANCE-2026-11-13.md` §4.4(b).

Note `0x141da6d90` calls `FUN_141e50380(fVar18, flag, fVar19, 0x7f7fffff, 0)` — the 5th argument
(`alphaOut`) is **0**, so the far-fade band inside `FUN_141e50380` never runs on this path; the only
alpha is the `inst+0x74` one. (`renderer.c:270434`.)

## A.6 Which pixel shader actually dithers — the per-family matrix

This is the part that is easy to get wrong, because **`psPlant` does not dither**.

| family | colour pass dithers? | where | note |
|---|---|---|---|
| SimplePBR | **yes** | `prop_simple_pbr.fx:183` | first statement of `psProp` |
| Terrain | **yes** | `prop_terrain.fx:572` (also `:639`, `:744`) | |
| Grass / Pebble | **yes** | `prop_terrain_object.fxh:657` (also `:805`) | |
| Decal Detail | **yes** | `prop_decal_detail.fx:465` (also `:579`) | |
| Impostor | **yes** | `prop_impostor.fx:308` (also `:461`, `:490`) | |
| **Plant** | **NO** | — | `psPlant` (`prop_plant.fx:547-648`) never mentions `FadeState` |
| Plant, depth/normals pre-pass | yes | `prop_plant.fx:1003` | `psPlantNormalsDepth` |
| Plant, shadow pass | yes | `prop_plant.fx:847`, `:857` | `psPlantShadow` |

Plant gets its fade from the **Z pre-pass**, and the colour pass inherits it through the depth test:

```hlsl
prop_plant.fx:1027: renderstateblock sbPlant
prop_plant.fx:1029: 	// Test depth for "Equal" (standard is "Less"), because the depth buffer is already filled (Z pre-pass)…
prop_plant.fx:1034: 	ZFunc		 = EQUAL;
prop_plant.fx:1035: 	ZWriteEnable = FALSE;
```

**Viewer consequence:** a single-pass viewer that writes depth with `LESS_EQUAL` must apply
`DitheredClip` in the **colour** pass for Plant as well — otherwise trees pop at the fade radius.
That is a deviation from the engine's pass split and must be reported as one (it is visually
equivalent only when the depth write and the colour write happen in the same pass).

Second trap — `ApplyAlphaDithering`, `include/functions_prop.fxh:213-217`:

```hlsl
include/functions_prop.fxh:213: void ApplyAlphaDithering(inout float alpha, inout float fadeState)
include/functions_prop.fxh:214: {
include/functions_prop.fxh:215: 	fadeState *= alpha;
include/functions_prop.fxh:216: 	alpha	   = 1.0;
include/functions_prop.fxh:217: }
```

Used at `prop_plant.fx:751` and `prop_terrain_object.fxh:561,727`, gated on
`UnpackUseAlphaDithering` = `packed & 0x20` (`include/functions_prop.fxh:95-96`). When that per-prop
bit is set, the **texture alpha is folded into the dither threshold** and the geometric alpha is
forced to 1 — the silhouette is then shaped by the dither, not by the alpha test. The VS also
pre-sets `plantColor.a = 1.0` in that case (`prop_plant.fx:413-416`). Implement this as:

```hlsl
if (useAlphaDithering) { fadeAlpha *= texel.a; texel.a = 1.0; }
```

before the cutout, otherwise grass/leaf cutouts will be too hard when fading.

## A.7 Constants and their sources

| constant | value / role | source |
|---|---|---|
| `0.9`, `0.4` | dither matrix entries | `include/functions.fxh:634` (literals) |
| `cPropFadeType` | `1` = fade in (`invert`), `0` = fade out | `include/constants_prop.fxh:23`; producer `0x141f20845` |
| `data0.w` / `inst+0x74` | per-instance alpha in `[0,1]` | `prop_plant.fx:405`; `0x141da6d90` |
| `0.7` | start of the fade band (`0.3·R²` ramp width) | `0x14550d794` = `0x3f333333` |
| `240` | `Decal Detail` LOD distance scale | `0x14550de54` = `0x43700000` |
| `PropFadeDistanceMultiplier` | 120 / 50 / 30 / 20 / 20 per tier | `data/config/engine/enginesettings/default.xml` `QualityLevel0..4`; compiled default `0.01` at `0x141c720f0` |
| `ObjectViewDistance` | 300 / 325 / 350 / 400 / 500 | same file; `CEngineSettings+0x98`, square `+0x9c` |
| `LOD0..LOD4` | per tier | same file; `CEngineSettings+0xc0..+0xd0`, squares `+0xd4..+0xe4` |
| `32.0` | `FUN_141eba140` no-session fallback cell size | `0x141eba140` |
| `2048`, `0x8004` | `cPropInstanceData` float4 count / `cbProp` byte size | `constants_prop.fxh:11`; `FUN_141f095e0` |

Everything in that table is a shipped file field or an exe literal. Nothing else may be invented.

## A.8 DX12 checklist — fade

The current path (`src\IslandEditor.Viewer\Rendering\Dx12Viewer.cs`): one 56-dword root-constant block at
`b0`, `WriteMatrix(constants, 16, world)` per draw, `diffuseColor`/`alphaRef` at dwords 32-35,
one diffuse descriptor table at `t1`, `DrawIndexedInstanced(IndexCount, 1, 0, 0, 0)` per instance,
and a per-instance bounding-sphere frustum cull. To apply the fade:

1. **Compute the alpha CPU-side, per instance, per frame.** There is no shader-side multiplier — a
   shader cannot do this. Add to the instance loop, next to the existing frustum test:

   ```
   m      = quality.PropFadeDistanceMultiplier(tier)        // enginesettings/default.xml
   ov     = quality.ObjectViewDistance(tier)
   R      = ov / sqrt(m)                                    // or min(cellSize, …) — see A.9
   d2     = |instance.Position − cameraPosition|²
   alpha  = clamp((R*R − d2) / (0.3f * R*R), 0, 1)
   ```

   `R` depends on the prop type only through the *cull* rule, **not** through the fade radius: the
   radius uses `m` for every family (A.2). The `d²·m` / `d²·240` split belongs to the LOD/cull
   selection, which the viewer does not do yet.

2. **Skip the draw when `alpha <= 0`.** That is the `D² > OV² → LOD 5` cull, made exact.

3. **Add two scalars to the root constant block**: `fadeAlpha` and `fadeInvert` (or a single
   `uint fadePass`). The block is 56 dwords today; D3D12 allows 64 dwords of root 32-bit constants,
   so there is room without restructuring. The failure-marker draw shares the block — keep its
   values at the "no fade" default (`1.0`, `1`).

4. **Pixel shader, before the cutout** (so the dither and the alpha test compose the same way the
   engine does):

   ```hlsl
   float2 m2 = float2x2(px.x, 0.9, px.y, 0.4);   // functions.fxh:634
   float  v  = frac(determinant(m2));            // frac(0.4x − 0.9y)
   clip(fadeInvert > 0.5 ? (fadeAlpha - v) : (v - fadeAlpha));
   ```

   `px = input.position.xy` (`SV_Position`). **Use `fadeInvert = 1`** for the single-mesh viewer:
   that gives coverage `= alpha`, which is what the engine's steady-state pass 1 does. `0` is the
   complementary mask and is only correct as the outgoing half of a two-LOD cross-fade.

5. **Do not** scale the instance, blend, or lerp toward a colour — `clip` only (A.5).

6. **Report** (each once per run, per `AGENTS.md`):
   * the dropped cluster-cell clamp on `R` (A.9) — `RenderOmission`;
   * the dropped LOD cross-fade partner pass — `RenderOmission`;
   * that Plant is dithered in the colour pass instead of the Z pre-pass — a stated deviation;
   * `useAlphaDithering` (`PRPF 0x20`) is not derivable from the shipped island document — if it is
     not supplied, say so.

7. **Verification** (`docs/anno1800/audit/ALL-ISLAND-TESTS.md`): the all-island reader audit, `--dump-props`
   over the full island list, one headless frame per island and one render per world size. A targeted
   check: stand at tier 0 (`m = 120`,
   `R = 27.4`) and confirm ground cover disappears between 22.9 m and 27.4 m with a stipple, not a
   hard edge, and that **trees do not disappear there** (`Plant` is not scaled by the multiplier —
   `docs/anno1800/engine/ENGINE-VEGETATION.md` §3.2). A second check at tier 4: `R = 111.8` if the cell clamp is
   dropped.

## A.9 UNKNOWN — fade

| # | question | what was tried |
|---|---|---|
| A-1 | The numeric value of `FUN_141eba140()` (the cluster cell size that clamps `R`) | fully decompiled (`0x141eba140`): `32·iVar1 / (2·FUN_141de3b60()·tan(½·x))`, `FUN_141de3b60` = `pow2(settings+0x16c)·512/height`. The inputs are runtime (`viewHeight ≤ 1200`, `settings+0xb0`, `settings+0x16c`, cluster level count) and were not captured. `FUN_144b9b450` and `FUN_1443fe4c0` were **not** identified with certainty (tan-like and pow2-like respectively — inferred). **No debugger attached, per `AGENTS.md`.** |
| A-2 | The exact instruction that copies `inst+0x74` into the flat per-instance constant array `*(DAT_1462bc688 + 0x90)` | proven up to the copy: `FUN_141f08520` fills the cbuffer mirror by copying `param_4` float4s per instance from `*(DAT_1462bc688+0x90) + idx*0x10`, where `idx = 4 × visible-list position` set by `FUN_141da0e70` (`iVar3 = (end−begin)/0x18 * 4`), and `FUN_141da0910` resizes that vector to `4 × entryCount`. The **writer of the vector's contents** was not located. Scans run: `MOVSS …[reg+0x74]` over `0x141d80000–0x141db0000` (3 hits, all inside `0x141da6d90`) and over `0x141e00000–0x141e80000` (3 hits, two `RSP` frames and `0x141e3c0e5` `MOVSS XMM2,[RDI+0x74]`, which stores into four 0x40-byte blocks at `[R14+RCX*8+0x28/0x68/0xa8/0xe8]` — not shown to be the prop path), and over `0x141e80000–0x141f10000` (16 hits, all `RSP`/`RBP` frames); plus corpus grep for `float *)(… + 0x74)` (5 hits, none in the prop draw). Note the viewer does not need this link: it builds its own constant block. |
| A-3 | Whether `alpha` is written for instances outside `R²` | `0x141da6d90` has no `else`; `inst+0x74` keeps its previous value there. `docs/anno1800/engine/ENGINE-VEGETATION.md` §6 already lists this. The viewer's fresh `clamp(...)` yields 0 outside, which matches the formula and not necessarily the engine's first-frame state. |
| A-4 | Whether the XML path or a binary settings cache is live (decides whether `+0x9c` is `OV²` or `800²`) | unchanged from `docs/anno1800/engine/ENGINE-VEGETATION.md` §6. |
| A-5 | Whether the "previous LOD" bits (`record+0x80 & 7`) are written by the same function as the "current" bits (`>> 3 & 7`) | `0x141da6d90` clears only `0x38` (bits 3-5) and preserves bits 0-2, so something else maintains the previous index; the writer was not located. The steady-state behaviour (pass 0 suppressed when they are equal) is proven and is all the viewer needs. |

---

# PART B — prop shading

## B.1 Which effect draws which prop

Unchanged and proven in `docs/anno1800/engine/ENGINE-PROP-SHADING.md` §2 (`FUN_141f06ef0` @ `0x141f06ef0`,
`renderer.c:503940-503943`, tables `0x1451fd340` and `0x1451f17f0`). Only the new detail: the same
call site also reads the per-type instance-constant count from a **third** table,

```c
// decompiled FUN_141f200c0
uVar1 = *(uint *)(&UNK_1451fd388 + (longlong)*(int *)(lVar14 + 0x18) * 4);   // float4s per instance
FUN_141f08520(param_1, param_2, uVar10 & 0xffffffff, uVar1);
```

so `param_4` in `FUN_141f08520` (the number of `float4`s copied per instance) is **per `Prop/Type`**,
not always 4. The shaders hardcode `instanceID * 4`, so the four families that ship a shader all use
4; the table matters only for types whose shader is not in this set.

## B.2 The vertex contract and the decode

| family | VS input struct | fields |
|---|---|---|
| Plant | `VSInputPlant` — `prop_plant.fx:344-353` | Position, Normal, Tangent, Bitangent, TexCoord, **Attributes:COLOR(0)**, **LightProbe:COLOR(1)** |
| SimplePBR | `VSInputProp` — `prop_simple_pbr.fx:67-74` | Position, Normal, Tangent, Bitangent, TexCoord — **no COLOR** |
| Terrain | `VSInputProp` — `prop_terrain.fx:241-248` | same as SimplePBR |
| Grass/Pebble | `VSInputGrass` — `include/prop_terrain_object.fxh:238-245` | same as SimplePBR |

Decode (`§0`): `N4b`/`G4b`/`B4b` → `2·byte/255 − 1`, byte 3 padding, no swizzle. `C4b` → `byte/255`,
**no** un-bias (only N/T/B are un-biased: `prop_plant.fx:418-420`). UVs and positions are `f16`/`f32`
per the `.rdm` descriptor (`docs/anno1800/island/PROP-MODELS.md` §4.4).

Two per-family sign conventions that must not be unified — the tangent handedness is **opposite**:

```hlsl
prop_plant.fx:453:	output.TangentWS   = normalize(RotateWithQuaternion(tangentOS   / plantScale, plantRotation));
prop_plant.fx:454:	output.BitangentWS = normalize(RotateWithQuaternion(bitangentOS / plantScale, plantRotation));
prop_simple_pbr.fx:165:	output.TangentWS    = normalize(RotateWithQuaternion(-input.Tangent.xyz	  / propScale, propRotation));
prop_simple_pbr.fx:166:	output.BitangentWS  = normalize(RotateWithQuaternion(-input.Bitangent.xyz / propScale, propRotation));
prop_terrain.fx:372:	output.TangentWS    = normalize(RotateWithQuaternion(-input.Tangent.xyz	  / propScale, propRotation));
prop_terrain.fx:373:	output.BitangentWS  = normalize(RotateWithQuaternion(-input.Bitangent.xyz / propScale, propRotation));
```

Also note the divide by `propScale` on the normal (`prop_simple_pbr.fx:154`,
`prop_plant.fx:435`) — a non-uniform instance scale shears the normal, and the engine does **not**
re-normalise by the inverse-transpose, it divides component-wise.

## B.3 `SimplePBR` — the normal / glow / gloss path

Effect-wide defines: `prop_simple_pbr.fx:1-30` (`ENABLE_SHADER_AA`, `USE_ALPHA_REF` unless
`FORCE_ALPHA_BLEND`, `BRDF_AO`, `BRDF_SHADOW`, `ENABLE_MODEL_WIND_RIPPLES`,
`DISABLE_TERRAIN_ADAPTION`, `DISABLE_SSAO_SAMPLING`, `DISABLE_SEPARATE_AO_TEXTURE`,
`DISABLE_GLOSS_FACTOR`, `DISABLE_MODEL_OPACITY`, `DISABLE_TEXTURE_SCROLL_SPEED`,
`DISABLE_DYE_MASK`, `DISABLE_LOCAL_ENVIRONMENT_BBOX`, `DISABLE_NIGHT_GLOW`). Its own `material`
block declares exactly one key (`prop_simple_pbr.fx:53-62`, `FORCE_ALPHA_BLEND`); everything else
comes from `include/model_materials.fxh` `mModelCommon`.

`psProp` is a re-pack + one call:

```hlsl
prop_simple_pbr.fx:213:	VSOutModel modelInput;
prop_simple_pbr.fx:216:	modelInput.TexCoord		= float3(input.TexCoord.xy, 1);
prop_simple_pbr.fx:217:	modelInput.Color		= input.ObjectColor;
prop_simple_pbr.fx:236:	psPbrDefault(modelInput, pbrInterface, output, simpleShader);
prop_simple_pbr.fx:238:	output.Color0 = CompressLDR(output.Color0);
```

`prop_simple_pbr.fx:216` is worth flagging: `VSOutModel.TexCoord` is
`float3 … ///< xy = Texture coordinates; z = Any sequence currently running?`
(`include/model_common.fxh`, `VSOutModel`) and `psBaseDiffuse` reads it as
`float effectsEnabled = input.TexCoord.z;` (`include/model_common.fxh:469`). Because the prop VS
writes a **literal 1**, `effectsEnabled == 1` for every SimplePBR prop. That closes
`docs/anno1800/engine/ENGINE-PROP-SHADING.md` UNKNOWN #5 for props: the glow mask is *not* attenuated.

**Normal + glow + gloss** (`include/model_common.fxh:392-463`, `465-528`, `530-544`):

```hlsl
model_common.fxh:392: #ifdef NORMAL_ENABLED
model_common.fxh:394: 	float3x3 mtxTangent = MatrixFromRowVectors(input.Tangent, input.BiTangent, input.Normal);
model_common.fxh:424: 		float4 normalSample = SAMPLETEXTURE2D_UPSCALED(cModelNormalTex, cAnisoWrapSampler, input.TexCoord.xy + texelOffset);
model_common.fxh:428: 		float glowSample = FixBC7GlowArtifacts(normalSample.b);
model_common.fxh:430: 		glowFactor += glowSample;
model_common.fxh:433: 		// (the normal map's blue component specifies the glow factor, so we have to calculate normal.z from xy)
model_common.fxh:435: 		normalTS.xy = 2.0 * normalSample.xy - 1.0;
model_common.fxh:436: 		normalTS.z  = sqrt(1.0 - saturate(dot(normalTS.xy, normalTS.xy)));
model_common.fxh:438: 		psBase.Gloss += normalSample.a;
model_common.fxh:460: 	psBase.NormalWS = normalize(MUL(normalTS, mtxTangent));
model_common.fxh:466: 	psBase.Glow.rgb = psBase.Diffuse.rgb;
model_common.fxh:472: 	glowFactor *= effectsEnabled;                 // == 1 for props (prop_simple_pbr.fx:216)
model_common.fxh:516: 	psBase.Glow.a = glowFactor;
model_common.fxh:520: 	psBase.Glow.rgb *= cEmissiveColor.rgb;
model_common.fxh:526: #ifndef GLOW_ENABLED
model_common.fxh:527: 	psBase.Glow = float4(0, 0, 0, 0);
model_common.fxh:532: 	psBase.Gloss = saturate(psBase.Gloss * cGlossinessFactor);
model_common.fxh:536: 	float maxGloss = GetMaxGeometryGloss(input.Normal);
model_common.fxh:538: 	psBase.Gloss = min(psBase.Gloss, maxGloss);
```

`DISABLE_GLOSS_FACTOR` is defined for props (`prop_simple_pbr.fx:23`), so line 532 is compiled out and
`cGlossinessFactor` is dead for SimplePBR props — gloss is `normalTex.a` alone. The curvature clamp
(536-538) survives.

Glow is consumed inside `PbrLighting` (`include/functions_lighting_base.fxh`):

```hlsl
functions_lighting_base.fxh:178: 	baseColor *= 1.0 - saturate(baseInput.Glow.a);
functions_lighting_base.fxh:283: 	litResult += baseInput.Glow.rgb * baseInput.Glow.a * cGlowBrightness;
```

and the BC7 softening is `include/functions.fxh:613-626` (`threshold = 0.35;
glow = pow(glow/threshold, 2) * threshold`).

`GLOW_ENABLED` / `cEmissiveColor` defaults: `include/model_materials.fxh:269-285`
(`default = true`, emissive `default = color(2.0)`, range `0..4`).

## B.4 The Plant foliage mask — which channel, and what it selects

**Channel: `COLOR0.x` (red) only. `.y`, `.z`, `.w` are never read.**

Exhaustive scan of all 156 shader files for `Attributes.<channel>`:

```
prop_plant.fx:327: float foliageMask = attributes.x;
prop_plant.fx:422: float foliageMask = input.Attributes.x;
prop_plant.fx:526: output.Attributes	   = input.Attributes.x;
prop_plant.fx:567: float foliageMask = input.Attributes.x;
prop_plant.fx:780: float foliageMask = input.Attributes.x;
prop_plant.fx:952: float foliageMask = input.Attributes.x;
prop_plant.fx:967: output.Attributes = input.Attributes.x;
```

Seven sites, all `.x`. No `.y`/`.z`/`.w` anywhere. The channel is declared
`float4 Attributes : COLOR(0);` (`prop_plant.fx:351`) and carried as a single scalar
(`prop_plant.fx:370`, `:526`).

`COLOR1` (`LightProbe`, `prop_plant.fx:352`) is declared and **never read** — its only other mention
is the commented line `prop_plant.fx:471`, and the helper that would consume it,
`ComputeAmbientOcclusion` (`prop_plant.fx:262-321`), has no call site. Dead data.

**What the mask selects — four things, and *not* the cutout directly:**

1. **Grazing-angle thinning (the main one).** `prop_plant.fx:325-339`:

   ```hlsl
   prop_plant.fx:325: float ComputeCameraAngleDependentAlpha(float3 positionWS, float attributes)
   prop_plant.fx:327: 	float foliageMask = attributes.x;
   prop_plant.fx:330: 	float3 camToVertex	= normalize(cCamPosition.xyz - positionWS);
   prop_plant.fx:331: 	float3 faceNormal	= normalize(cross(ddx(positionWS), ddy(positionWS)));
   prop_plant.fx:332: 	float  fadeOutAlpha = abs(dot(faceNormal, camToVertex));
   prop_plant.fx:334: 	const float edgeAlphaIntensity = 1.0;
   prop_plant.fx:336: 	fadeOutAlpha = pow(fadeOutAlpha, edgeAlphaIntensity * foliageMask);
   prop_plant.fx:338: 	return fadeOutAlpha;
   ```

   With `mask = 1` (leaf) the exponent is 1, so a leaf card seen edge-on goes to 0 and vanishes;
   with `mask = 0` (trunk) the exponent is 0 and `pow(x,0) = 1`, so the trunk is never thinned. That
   is the whole point of the mask. Applied at `prop_plant.fx:569` and used in the early-out
   `AlphaTest(diffuseSample.a * cameraAlpha, alphaRef * 0.25)` (`:573`).

2. **The albedo tint gate.** `prop_plant.fx:578`:
   `albedo *= foliageMask > 0.0 ? input.ObjectColor.rgb * cDiffuseColor : ToFloat3(1.0);`
   — leaves are tinted by the instance colour, the trunk is not.

3. **The three air-quality modifiers** (`isTree && foliageMask > LEAF_THRESHOLD`):
   `AirQualityAlphaRefModify` (`prop_plant.fx:570`), `AirQualityAlbedoModify` (`:606`),
   `AirQualityAlphaModify` (`:629`) — `include/functions_environment.fxh:100-111` shows the shape:
   `lerp(1.1, alphaRef, smoothstep(0.1, 0.15, |cAirQuality|))`, i.e. an identity at high air quality.

4. **Leaf wind deflection.** `prop_plant.fx:464`:
   `float leafDeflection = LEAF_WIND_DEFLECTION * plantScale.y * foliageMask;`
   with `LEAF_WIND_DEFLECTION 0.06` (`prop_plant.fx:38`). Leaves sway, the trunk does not.

**It is not an alpha cutout by itself.** The cutout is `cAlphaRef` against the *diffuse texture*
alpha (`prop_plant.fx:639`); the mask only shapes the grazing-angle term that multiplies into it.

**`SimplePBR` has no foliage mask at all** — `VSInputProp` (`prop_simple_pbr.fx:67-74`) declares no
`COLOR` semantic, so even the 5 local `SimplePBR` `.prp` files that carry the 32-byte
`…_C4b_C4b` vertex format have those two channels unbound. Do not wire `COLOR0` into the SimplePBR
path.

## B.5 Terrain integration

Two different mechanisms, per family — do not merge them.

**`Terrain` props** (`prop_terrain.fx`): the terrain material *replaces* the prop's albedo and
normal, then the prop's own diffuse is re-injected as an 8×-contrast high-pass.

```hlsl
prop_terrain.fx:405:	normalSample.xy = normalSample.xy * 2.0 - 1.0;
prop_terrain.fx:406:	normalSample.z  = sqrt(1.0 - saturate(dot(normalSample.xy, normalSample.xy)));
prop_terrain.fx:409:	float3x3 tangentMtx = MatrixFromRowVectors(input.TangentWS, input.NormalWS, input.BitangentWS);
prop_terrain.fx:411:	float3 normalSampleTS = normalSample.rbg;	// Note the swizzling
prop_terrain.fx:412:	float3 normalSampleWS = normalize(MUL(normalSampleTS, tangentMtx));
prop_terrain.fx:416: #ifdef ENABLE_TERRAIN_MATERIAL
prop_terrain.fx:419:		float3 texCoord = input.PositionWS / cTerrainTexRepetition;
prop_terrain.fx:422:		texCoord.y = -texCoord.y;
prop_terrain.fx:426:		SampleTerrainTextures(samples, texCoord, normalWS, input.NormalWS);
prop_terrain.fx:428:		albedo   = samples.DiffuseSample.rgb;
prop_terrain.fx:429:		normalWS = samples.NormalSample.rgb;
prop_terrain.fx:438: #ifdef cUseTerrainGrit
prop_terrain.fx:444:		float2 gritCoverage = BlendTerrainGrit(albedo.rgb, gloss, input.PositionWS, normalWS, float2(0, 0), input.NormalWS, skirtHeight, false, false, false);
prop_terrain.fx:457: #ifdef cAdaptToTerrainNormal
prop_terrain.fx:462:		float d = LinearStep(terrainHeight + cNormalSkirtHeight, terrainHeight, input.PositionWS.y);
prop_terrain.fx:464:		terrainBlendFactor = pow(d, 4);
prop_terrain.fx:475:		float diffuseSampleLOD = GammaToLinear(SAMPLETEXTURE2D_LOD(cPropDiffuseTex, cAnisoWrapSampler, input.TexCoord, 7).g);
prop_terrain.fx:477:		float diffuseHighPass = (diffuseSample.g - diffuseSampleLOD) * 0.5 + 0.5;
prop_terrain.fx:480:		const float contrast = 8.0;
prop_terrain.fx:482:		diffuseHighPass = lerp(0.5, diffuseHighPass, contrast);
prop_terrain.fx:486:		diffuseHighPass = lerp(diffuseHighPass, 0.5, terrainBlendFactor);
prop_terrain.fx:489:		albedo = saturate(albedo * diffuseHighPass * 2);
prop_terrain.fx:564: #ifdef USE_TERRAIN_TINT
prop_terrain.fx:566:	albedo.rgb *= SampleTintMap(input.PositionWS);
```

Three traps, all already listed in `docs/anno1800/engine/ENGINE-PROP-SHADING.md` §7/§10 and repeated here only as
checklist items: the tint switch is `USE_TERRAIN_TINT` (not `cUseTerrainTinting`), the high-pass
contrast is a hardcoded `8.0` (not `cDiffuseTerrainMixContrast`), and the tangent matrix is
`(T, N, B)` with a `.rbg` swizzle — *not* the Plant `(T, B, N)` form.

**`Plant` props** — the only family that samples the tint map in the **vertex** shader:

```hlsl
prop_plant.fx:473: #ifdef cUseTerrainTinting
prop_plant.fx:476: 		float3 tintSample = SampleTintMap(rigidPositionWS);
prop_plant.fx:478: 		#ifdef cBoostTerrainTinting
prop_plant.fx:480: 			tintSample = lerp(ToFloat3(0.5), tintSample, 4) * 0.7;
prop_plant.fx:481: 			tintSample = max(tintSample, ToFloat3(0.0));
prop_plant.fx:482: 			tintSample = min(tintSample, ToFloat3(2.0));
prop_plant.fx:486: 		tintSample = lerp(ToFloat3(1.0), tintSample, cTerrainTintIntensity);
prop_plant.fx:488: 		plantColor.rgb *= tintSample.rgb;
prop_plant.fx:492: #ifdef PROP_TINT_ENABLED
prop_plant.fx:496: 	float2 propTintTexCoord = (rigidPositionWS.xz / propTintTexSize) * cPropTintTiling;
prop_plant.fx:498: 	propTintTexCoord.y = 1.0 - propTintTexCoord.y;
prop_plant.fx:500: 	float3 propTintSample = SAMPLETEXTURE2D_LOD(cPropTintTex, cLinearWrapSampler, propTintTexCoord, 0).rgb;
prop_plant.fx:502: 	propTintSample = lerp(ToFloat3(1.0), propTintSample, cPropTintIntensity);
prop_plant.fx:504: 	plantColor.rgb *= propTintSample;
```

`rigidPositionWS` (`prop_plant.fx:450`) is the position **before** wind displacement — the tint must
not swim with the leaves. `SampleTintMap` is the same helper the terrain surface uses
(`docs/anno1800/island/TINT-COMPOSITION.md`), so share it.

**`SimplePBR` props have no terrain integration.** `prop_simple_pbr.fx:16` defines
`DISABLE_TERRAIN_ADAPTION`, and neither `TERRAIN_TINTING_ENABLED` nor `TERRAIN_GRIT_ENABLED` is
defined, so `functions_pbr.fxh:162-172` (`BlendTerrainGrit`, `SampleTintMap`) compiles out entirely.
Do not tint SimplePBR props — that would add shading the game does not have.

Per-instance height adaption is separate and applies to all families:

```hlsl
include/functions_terrain.fxh:295: float AdjustToTerrainHeight(float3 vertexPosWS, float objectPosY)
include/functions_terrain.fxh:297: 	float h = SampleTerrainHeightMap(vertexPosWS);
include/functions_terrain.fxh:300: 	float dy = h - objectPosY;
include/functions_terrain.fxh:302: 	return vertexPosWS.y + dy;
```

called from `prop_simple_pbr.fx:151`, `prop_plant.fx:447`, `prop_terrain.fx:366` under
`UnpackAdaptTerrainHeight` (`packed & 0x01`). The viewer already reports this as an omission
(`PropModels.cs:222`) — that is correct until it has a sampleable height field.

## B.6 DX12 checklist — shading

Current state (`src\IslandEditor.Viewer\`): `RdmVertex` = `(Position, Normal, Uv)`
(`RdmMesh.cs:55`); `UploadRdmMesh` writes 32 B/vertex (`Dx12Viewer.cs:1158-1174`); the prop input
layout is `POSITION R32G32B32`, `NORMAL R32G32B32`, `TEXCOORD R32G32` (`Dx12Viewer.cs:926-931`);
`PropScene.Load` resolves only the diffuse (`PropModels.cs:116-129`); the shader is
`PropShaderSource` (`Dx12Viewer.cs:267-369`) with one diffuse texture and `ambient + N·L`.

1. **Vertex layout — 64 B, and use the engine's formats for the packed three.**

   ```
   POSITION  R32G32B32_FLOAT      off  0
   NORMAL    R8G8B8A8_UNORM       off 12    <- the divisor-255 element (§0)
   TANGENT   R8G8B8A8_UNORM       off 16
   BINORMAL  R8G8B8A8_UNORM       off 20
   TEXCOORD  R32G32_FLOAT         off 24
   COLOR0    R8G8B8A8_UNORM       off 32    <- foliage mask, byte/255, NOT un-biased
   COLOR1    R8G8B8A8_UNORM       off 36    <- declared for explicitness; never read
   ```

   Using `R8G8B8A8_UNORM` (rather than widening to `R32G32B32_FLOAT`) is the point: it makes the IA
   do the `c/255` for you, so the HLSL is a verbatim `input.Normal * 2 - 1` and the engine's decode
   is reproduced by construction. `RdmMesh.ReadNormal` must stop pre-unpacking to `Vector3` and hand
   the four raw bytes through, otherwise the un-bias would be applied twice.

2. **Textures.** Diffuse → `t0`, normal → `t1` (two descriptor ranges, or one range of two entries
   with an index). Resolve the normal by the same `<stem>_0.dds` rule the diffuse already uses
   (`PropModels.cs:302-313`) from `PropMaterial.NormalPath`, and the metallic map from
   `MetallicPath` only if `METALLIC_TEX_ENABLED` — `SimplePBR` is the only family that reads it.

3. **Three pixel-shader entry points**, selected by `PropModel.Type` (the effect table in
   `docs/anno1800/engine/ENGINE-PROP-SHADING.md` §2). Do not try to write one uber-shader: the three tangent
   conventions (`(T,B,N)` plant, `(T,B,N)` negated simplepbr, `(T,N,B)`+`.rbg` terrain) are not
   reconcilable at runtime without branching on a compile-time define, which is exactly what the
   engine does not do.

4. **Pipeline states.** `mesh.DoubleSided` already selects between two PSOs
   (`Dx12Viewer.cs:1858`), but both are built from the same `RasterizerDescription.CullNone`
   (`Dx12Viewer.cs:937-949` — line 948 re-assigns `CullNone` to the copy), so the switch is a no-op
   today. Per `docs/anno1800/engine/ENGINE-PROP-SHADING.md` §13.3: `Back` (front = CW) for opaque, `None` when
   `DOUBLE_SIDED`, `LessEqual` + depth write, no blend. The engine tests `EQUAL` because it runs a
   Z pre-pass — using `LessEqual` is a viewer deviation and must be reported.

5. **Order of operations inside the pixel shader** (Plant, the strictest family):

   ```
   1. diffuse = GammaToLinear(tex)                        prop_plant.fx:563
   2. mask    = color0.x                                   :567
   3. cameraAlpha = pow(|dot(faceN, camToV)|, 1.0*mask)    :569, 325-339
   4. alphaRef    = cAlphaRef                              :570 (AirQuality is identity at high quality)
   5. clip(diffuse.a * cameraAlpha - alphaRef*0.25)        :573  early out
   6. albedo = diffuse.rgb
      albedo *= mask > 0 ? instanceColor.rgb * cDiffuseColor : 1   :578
   7. [dither]  <- the fade, see A.8                       (viewer deviation: engine does it in the Z pre-pass)
   8. normal  = tangent-space decode (§B.3/B.5 per family)
   9. clip(diffuse.a - alphaRef)                           :639
   10. lit = PbrLighting(...)                              :626
   11. out.a = instanceColor.a ; out.rgb = lit * out.a     :627, 645
   ```

   Step 7 must come **after** the tint and **before** the final cutout so the fade and the cutout
   compose the same way the engine's Z-pre-pass + colour-pass pair does.

6. **Keep printing** the `docs/anno1800/engine/ENGINE-PROP-SHADING.md` §13.4 omission list. Remove only the two
   lines this work retires, and split them: `.prp normal maps`, `glow`, `foliage mask` and
   `terrain integration` become four separate, per-family omissions until each is actually
   implemented — a single blanket line hides which one is still missing.

7. **Verification.** The whole-population gates (`docs/anno1800/audit/ALL-ISLAND-TESTS.md`), then a screenshot
   diff. Two
   targets that exercise every rule at once (both from `docs/anno1800/engine/ENGINE-PROP-SHADING.md` §13.5):
   `bush_jungle_02_medium.prp` (`Plant`, `NORMAL_MAP_ENABLED 1`, `DOUBLE_SIDED 1`, `cAlphaRef 0.588`,
   `cUseTerrainTinting 1`, 32-byte mesh) and `chain_fence_02.prp` (`SimplePBR`, `GLOW_ENABLED 1`,
   `cAlphaRef 0.5` — the cutout must be the hardcoded `0.3`).

## B.7 UNKNOWN — shading

| # | question | what was tried |
|---|---|---|
| B-1 | Whether the effect loader receives the whole `.prp` key/value map (a dead key becomes a harmless unused `#define`) or filters it against the `material` block first | unchanged from `docs/anno1800/engine/ENGINE-PROP-SHADING.md` UNKNOWN #2; `FUN_141e9b9b0(path, &defines, …)` at `renderer.c:503940` was not traced. Matters for the three `rock_ice_17/19/20` props that author `USE_TERRAIN_TINT 0` |
| B-2 | The exact numeric `cGlowBrightness` | `include/constants.fxh:127` declares it; the per-frame upload writer was not traced. The viewer must pick a value and label it a viewer constant |
| B-3 | Whether `P4h_N4b_G4b_B4b_T2h` (the `.prp` `<VertexFormat>`) is ever consulted by the exe | ASCII scan for `"P4h_N4b"` over every initialised block of `Anno1800.exe`: **0 hits**. `"C4u_C4c_C4c"` (the terrain format) *is* present at `0x1451e37d0`, so the scan is sound — the prop format string simply is not in the binary. Treated as authoring metadata; the real layout comes from the `.rdm` descriptor list plus the effect's vertex declaration |
| B-4 | Whether `METALLIC_TEX_ENABLED` is ever set on a shipped prop | `InitPbr` (`functions_pbr.fxh:186`) reads `cModelMetallicTex.r/.a`; the `.prp` tallies in `docs/anno1800/island/PROP-MODELS.md` §3.2 list `cModelNormalTex` but no metallic count. Not enumerated here |
| B-5 | The `interpretation` code's exact role (2 = colour, 6 = packed normal) | both are 4×8 `_UNORM` in the shader (only N/T/B are un-biased, `prop_plant.fx:418-420`), and the format table has no `_SNORM`/`_UINT` 8-bit entry (§0), so the code cannot change the decode. Why the exporter writes 2 vs 6 is an exporter hint and is not established |

---

## Evidence index

| claim | evidence |
|---|---|
| packed normal divisor = 255 | `prop_plant.fx:418-420`; `functions.fxh:138-141` + `prop_simple_pbr.fx:104,108,111`; `prop_plant.fx:344-353` (float4 input); `0x141d4d050` decompile (`(&UNK_1451f4f30)[…]` → `Format`); `hex 0x1451f4f30` = `[41,16,6,2,34,10,28,38,14,36,12,43,18,8,4,42,17,7,3,0]` (only 8-bit entry: `[6]=28=R8G8B8A8_UNORM`); `UnSwizzle` commented out at every site |
| `.prp` `<VertexFormat>` is not parsed by the exe | ASCII scan of every initialised block for `"P4h_N4b"` → 0 hits; `"C4u_C4c_C4c"` → `0x1451e37d0` (control) |
| the fade shader | `include/functions.fxh:630-640` (`DitheredClip`) |
| the multiplier never reaches a shader | 0 hits for `PropFadeDistanceMultiplier` / `ObjectViewDistance` / `ViewDistance` over 89 `.fx` + 67 `.fxh` |
| the multiplier's only reader | `0x141da6d90` decompile (`*(float *)(DAT_1462bc5e8 + 0x9c) / *(float *)(… + 0xbc)`) |
| the fade alpha is `data0.w` | `constants_prop.fxh:18-24`; `functions_prop.fxh:11-19` (`GetPropInstanceData`); every prop VS/PS pair in the A.3 table |
| `cPropFadeType` = the 0/1 pass index | `MOVSS [R15+0x8020],XMM0` @ `0x141f20845` with `*(float *)(param_1+0x8020) = (float)iVar9`; `0x8020−0x20 = 0x8000 = 2048×16`; upload size `0x8004` in `FUN_141f095e0` |
| the two passes' LOD indices | `FUN_141f08450` decompile (`& 7` and `>> 3 & 7`); `0x141da6d90` writes bits 3-5 |
| Plant's colour pass does not dither | `prop_plant.fx:547-648` contains no `FadeState`; the dither is at `:1003` (normals/depth) and `:847,857` (shadow); `sbPlant` is `ZFunc = EQUAL` (`:1034-1035`) |
| `ApplyAlphaDithering` folds texture alpha into the dither | `functions_prop.fxh:213-217`; `prop_plant.fx:751`; `prop_terrain_object.fxh:561,727` |
| the cell-size clamp on `R` | `0x141eba140` and `0x141de3b60` decompiled; `32.0` fallback branch |
| `effectsEnabled == 1` for props | `prop_simple_pbr.fx:216` `float3(input.TexCoord.xy, 1)` + `model_common.fxh:469` |
| SimplePBR has no COLOR input | `prop_simple_pbr.fx:67-74` |
| foliage mask = `COLOR0.x` only | 7 `Attributes.x` sites, 0 `.y/.z/.w` sites over 156 files |
| `COLOR1` is dead | `prop_plant.fx:352`; only other mention is the comment at `:471`; `ComputeAmbientOcclusion` (`:262`) has no call site |
| SimplePBR has no terrain integration | `prop_simple_pbr.fx:16` (`DISABLE_TERRAIN_ADAPTION`); `TERRAIN_TINTING_ENABLED` / `TERRAIN_GRIT_ENABLED` not defined by it; `functions_pbr.fxh:162-172` |
| per-type instance-constant count | `FUN_141f200c0` decompile (`&UNK_1451fd388 + type*4`) |

## Reproduce

```powershell
$game = "C:\Program Files (x86)\Steam\steamapps\common\Anno 1800"
$out  = "$env:TEMP\opencode\propre-src"
.\tools\RdaConsole\bin\x64\Release\net10.0\RdaConsole.exe extract $game "data/shaders/fx"      $out
.\tools\RdaConsole\bin\x64\Release\net10.0\RdaConsole.exe extract $game "data/shaders/include" $out

$env:ANNO_LOCK_WAIT = "180"
# the format table (§0) — 20 dwords, index 6 = 28 = R8G8B8A8_UNORM
.\tools\annore\ghidra.ps1 --project ghproj_cfg hex    1451f4f30 80
# the input-layout builder that indexes it
.\tools\annore\ghidra.ps1 --project ghproj_cfg decomp 141d4d050
# the fade: multiplier -> per-instance alpha
.\tools\annore\ghidra.ps1 --project ghproj_cfg decomp 141da6d90 141e50380 141eba140 141de3b60
# the fade: alpha -> cbProp + cPropFadeType
.\tools\annore\ghidra.ps1 --project ghproj_cfg decomp 141f200c0 141f08450 141f08520 141f095e0
.\tools\annore\ghidra.ps1 --project ghproj_cfg disasm 141f200c0 141f20900   # 0x141f20845

# the absence scans
$s = Get-ChildItem "$out\data\shaders\fx\*.fx","$out\data\shaders\include\*.fxh"      # 156 files
$s | Select-String -Pattern "\bPropFadeDistanceMultiplier\b|\bObjectViewDistance\b"   # 0 hits
$s | Select-String -Pattern "Attributes\.[xyzw]"                                     # only .x
```

`ghproj_cfg` is a disposable copy. The authoritative `ghproj` was not opened for writing.
No debugger was attached to the game.
