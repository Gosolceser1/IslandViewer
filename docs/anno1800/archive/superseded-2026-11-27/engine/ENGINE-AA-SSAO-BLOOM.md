# ENGINE-AA-SSAO-BLOOM

Game: 1800        Topic: engine
Status: current
Last verified: 2026-11-09 (mtime)
Supersedes: -        Superseded by: -

The three post/AA pipelines that were never examined: **anti-aliasing**, **SSAO**, **bloom**.
Every claim carries an address + the proving line, or is marked UNKNOWN with the scan that
failed.

Scope: `docs/` only. Nothing under `src/` or `tools/` was modified.

---

## 0. How this was produced

```
project  ghproj_shadowwater   (%TEMP%\opencode\annore\ghproj_shadowwater, disposable)
program  Anno1800.exe         imagebase 0x140000000
         C:\Program Files (x86)\Steam\steamapps\common\Anno 1800\Bin\Win64\Anno1800.exe
corpus   %TEMP%\opencode\annore\corpus\{renderer.c,named.c}
         renderer.c covers 0x141c00000-0x142000000 = 8,225 functions
shaders  %TEMP%\opencode\shaders-src\data\shaders\{fx,include}   (89 .fx + 67 .fxh, from the RDA)
tools    tools\annore\ghidra.ps1 {decomp,disasm,py-query,grep,funcs}
         %TEMP%\opencode\postscan\scanref.py  (RIP-disp32 xref, all 4 byte alignments)
         %TEMP%\opencode\aascan\ptrscan.py    (absolute 8-byte pointer scan — see §6)
```

`renderer.c:NNN` line numbers are line numbers of that corpus file; they are stable for a given
dump and are reproducible with `ghidra.ps1 grep`.

Three engine facts that make the rest readable:

| fact | evidence |
|---|---|
| `DAT_1462bc5e8` = the **`CEngineSettings` singleton** | ctor `0x141c34cd0` ends `DAT_1462bc5e8 = param_1` (`renderer.c:34467`) |
| `DAT_1462bc5e0` = the **render-engine object** (owns the device + the AA-mode table) | ctor `0x141cd0d80` ends `DAT_1462bc5e0 = param_1` (`renderer.c:126508`) |
| the 13 engine-settings slots live at `CEngineSettings+0x4c + i*4` | dumper `0x141cd13c0` (§1.2) |

---

## 1. Anti-Aliasing

### Verdict (one line)

**AA is MSAA only** — a sample count on the main scene colour + stencil buffers, resolved
explicitly in `psBloomCombineAA`. The `SMAA` ini key exists, is validated to 0/1 and stored at
`CEngineSettings+0x64`, and **no code anywhere in the image reads it**. The SMAA pass is shipped but
disabled: `default.pfx` carries the whole block commented out (`//if (cSMAA)`, four
`posteffect_smaa.fx` shades), `posteffect_smaa.fx` itself is not in the archive, and the two area
textures `data/graphics/effects/smaa/areas.dds` / `areas2x.dds` do ship. Worth implementing for the
viewer: **no** (§1.9).

### 1.1 What the shipped shader does — MSAA, and the resolve

`data/shaders/fx/posteffect_aa_bloom.fx:12-22` — the scene colour and stencil inputs are declared
as multisampled resources:

```hlsl
#ifdef MSAA_ENABLED
	shared Texture2DMS<float4> cTexture2;
#else
	shared Texture2D cTexture2;
#endif

#ifdef MSAA_ENABLED
	shared Texture2DMS<uint2> cTexture3;	// Stencil
#else
	shared Texture2D<uint2> cTexture3;		// Stencil
#endif
```

`cTexture2` is the scene colour: `default.pfx:7` binds it (`setTexture(2, g_ColorInput)`), and
`default.pfx:39` binds `cTexture3` (`setTexture(3, g_Stencil)`).

The resolve is technique 5, `psBloomCombineAA`, `posteffect_aa_bloom.fx:334-400`:

```hlsl
	STATIC_LOOP_HINT
	for (uint i = 0; i < AA_SAMPLES; ++i)
	{
		float4 sample = DecompressLDR(TEXELFETCH2DMS(cTexture2, input.Position.xy, i));
		...
		color += sample;
	}

	color /= float(AA_SAMPLES);
```

with the single-sample branch at `:402-405` (`#else //MSAA_ENABLED`,
`color = DecompressLDR(SAMPLETEXTURE2D(cTexture2, ...))`).

Consequences that matter for a reimplementation:

* the resolve is **not** a separate pass — it *is* the bloom-combine pass, and it resolves
  **after** tone-mapping each sample individually (`:349-353` comment: "Must apply bloom/post-blur
  here before doing the tone mapping (we tone-map per sample!)");
* the bright pass already averages the MSAA samples itself (`:157-168`,
  `TEXELFETCH2DMS(cTexture2, pixelCoords, i)` accumulated over `AA_SAMPLES`), so the bloom input
  is a resolved, half-resolution image;
* the stencil is resolved per sample too (`LOADSTENCILMS(cTexture3, input.Position.xy, i)`, `:360`).

`AA_SAMPLES` is a **compile-time** define, not a constant: `defines.fxh:53-56` only defines
`SHADER_AA_SAMPLES` (the unrelated normal-map AA). `AA_SAMPLES` and `MSAA_ENABLED` are injected by
the shader manager — §1.3.

### 1.2 The settings keys — `Anti-Aliasing` and `SMAA` are siblings

The 13 engine-settings names are one null-terminated `char*` array in `.rdata` starting at
**`0x145f046a0`** (entry `i` at `0x145f046a0 + i*8`, terminator at `0x145f04708`):

| i | name | string VA | | i | name | string VA |
|---|---|---|---|---|---|---|
| 0 | `Water` | `0x1450763a8` | | 7 | `Shader` | `0x14515fb3c` |
| 1 | `Lighting` | `0x14515fb68` | | 8 | `PostEffects` | `0x1451e9118` |
| 2 | `Shadow` | `0x14515feec` | | 9 | `VSYNC` | `0x1451e9110` |
| 3 | `Terrain` | `0x145075338` | | 10 | `Object` | `0x1450ea090` |
| 4 | `Texture` | `0x14515fb18` | | 11 | `ViewDistance` | `0x14515fe80` |
| **5** | **`Anti-Aliasing`** | **`0x1451e9100`** | | 12 | `FSRUpscaling` | `0x1451e9138` |
| **6** | **`SMAA`** | **`0x1451e90f8`** | | | | |

(`'SMAA'` and `'Anti-Aliasing'` are 8 bytes apart in the same string pool — the two keys were added
as a pair.)

The index → struct-offset mapping is **proved by the engine's own settings dumper**
`0x141cd13c0` (`renderer.c:126800-126825`):

```c
  FUN_1400537f0(auStack_38,L"\nResolution: %dx%d\n",*(undefined4 *)(DAT_1462bc5e8 + 0x40),
                *(undefined4 *)(DAT_1462bc5e8 + 0x44));
  ...
  FUN_14004e610(param_2,L"\nSettings:",10);
  uVar5 = 0;
  ppuVar4 = &PTR_DAT_145f046a0;
  do {
    ...
    FUN_1400537f0(auStack_38,L" %hs: %d",*ppuVar4,
                  *(undefined4 *)(lVar1 + 0x4c + (longlong)(int)uVar5 * 4));
    ...
    uVar5 = uVar5 + 1;
    ppuVar4 = ppuVar4 + 1;
  } while (uVar5 < 0xd);
```

⇒ `settings[5] = *(int*)(CEngineSettings+0x60)` = **`Anti-Aliasing`**,
`settings[6] = *(int*)(CEngineSettings+0x64)` = **`SMAA`**.

The legal maxima are a 13-int table at **`0x1451e3780`** =
`{2, 3, 4, 2, 2, 3, 1, 2, 1, 1, 4, 4, 5}` — so **Anti-Aliasing ∈ 0..3** and **SMAA ∈ 0..1**.
The validator `0x141c35770` enforces both (`renderer.c:34833-34860`):

```c
      if (lVar9 == 5) {
        iVar7 = (int)((*(longlong *)(lVar1 + 0x48) - *(longlong *)(lVar1 + 0x40)) / 0x30) + -1;
        if (3 < iVar7) {
          iVar7 = 3;
        }
      }
      else {
        iVar7 = (&DAT_1451e3780)[lVar9];
      }
      if (iVar4 <= iVar7) {
        iVar7 = iVar4;
      }
      *(int *)((longlong)param_2 + lVar9 * 4 + 0xc) = iVar7;
```

and then, per setting, the same numbers again as literals (`renderer.c:34877-34890`):

```c
    iVar4 = 3;
    if (*(int *)(param_2 + 4) < 4) {      // param_2+0x20 = slot 5 = Anti-Aliasing
      iVar4 = *(int *)(param_2 + 4);
    }
    *(int *)(param_2 + 4) = iVar4;
    uVar5 = 1;
    if (*(int *)((longlong)param_2 + 0x24) < 2) {   // slot 6 = SMAA
      uVar5 = *(int *)((longlong)param_2 + 0x24);
    }
    *(undefined4 *)((longlong)param_2 + 0x24) = uVar5;
```

`SMAA` is therefore a **boolean**, and the AA mode is an index with 4 legal values.

Two facts about the defaults:

* the `CEngineSettings` constructor `0x141c34cd0` initialises **all 13 slots to `0x7fffffff`**
  ("unset") — `renderer.c:34402-34414`:
  `*(undefined4 *)((longlong)param_1 + 0x4c) = 0x7fffffff;` … `+0x7c` inclusive;
* the validator clamps every incoming value with `min(value, max)` (`renderer.c:34847-34849`), so
  the sentinel `0x7fffffff` means **"the highest legal value"**: `Anti-Aliasing = 3`, `SMAA = 1`.
  Whether the ini loader actually passes the sentinel through for a missing key is UNKNOWN (§1.8);
  what is proved is that the sentinel *decodes* to the maximum, not to 0 or to "off".

The GUI offers five AA entries — `Off / 2x / 4x / 8x / 16x` — in
`data/config/gui/texts_english.xml:35671-35696` (GUID 10217 `Off`, 10218 `2x`, 10219 `4x`,
10220 `8x`, 10423 `16x`). With the 0..3 clamp, **`16x` (index 4) is unreachable**; the four live
modes are Off/2x/4x/8x by GUI order (inferred from that order + the clamp — the index→sample-count
table itself is UNKNOWN, §1.9).

### 1.3 The define path — `AA_SAMPLES` and `MSAA_ENABLED`

The shader-manager define builder is `FUN_141e98260`. Its string pool (`0x14520b878..0x14520b8a0`):

```
0x14520b878  'SHADER_AA_SAMPLES'
0x14520b890  'AA_SAMPLES'
0x14520b8a0  'MSAA_ENABLED'
0x14520b8b0  'DISABLE_EYE_ADAPTATION'
```

The decision, `0x141e989fb`-`0x141e98a92`:

```
141e989ad: LEA RDX,[0x14520b8a0]        ; "MSAA_ENABLED"
141e989b8: CALL 0x14004f950             ; build name
141e989c5: CALL 0x141e99930             ; test/emit define
141e989fb: MOV RAX,[0x1462bc5e8]        ; CEngineSettings
141e98a02: MOV ESI,[RAX + 0x60]         ; ESI = Anti-Aliasing  (slot 5)
141e98a05: MOV RBX,[0x1462bc5e0]        ; render-engine object
141e98a0c: TEST ESI,ESI
141e98a0e: JZ 0x141e98aa8               ; AA == 0  -> fallback
141e98a14: MOV RCX,[RBX + 0x48]
141e98a18: SUB RCX,[RBX + 0x40]         ; end - begin
141e98a1c: MOV RAX,0x2aaaaaaaaaaaaaab
141e98a26: IMUL RCX                     ; / 0x30  (48-byte AA-mode entries)
141e98a37: CMP ESI,EDX                  ; AA < count ?
141e98a39: JNC 0x141e98aa8              ; no -> fallback
141e98a3b: LEA RDX,[0x14520b8a0]        ; "MSAA_ENABLED"
141e98a4c: MOV R8D,0x1
141e98a59: CALL 0x141e997c0             ; emit MSAA_ENABLED = 1
141e98a68: LEA RCX,[RSI + RSI*0x2]
141e98a6c: ADD RCX,RCX                  ; RCX = AA * 6  (qwords)
141e98a6f: MOV RAX,[RBX + 0x40]
141e98a73: MOV EBX,[RAX + RCX*8 + 0x20] ; EBX = entry[AA].+0x20  = sample count
141e98a77: LEA RDX,[0x14520b890]        ; "AA_SAMPLES"
141e98a88: MOV R8D,EBX
141e98a92: CALL 0x141e997c0             ; emit AA_SAMPLES = EBX
141e98aa8: (fallback)  "AA_SAMPLES" = 1, no MSAA_ENABLED
```

So: **the render-engine object keeps a table of 48-byte AA-mode entries
(`+0x40` begin / `+0x48` end), `AA_SAMPLES` is that entry's `+0x20` int, and `MSAA_ENABLED` is
defined iff `0 < AntiAliasing < entryCount`.** `AA == 0` means "no MSAA": `AA_SAMPLES = 1`,
`MSAA_ENABLED` absent, and every `#ifdef MSAA_ENABLED` in every shader falls back to the
single-sample path.

The engine only *validates* the mode through the vtable (`0x141c42600`, `renderer.c:41259`):

```c
  if ((*(byte *)(DAT_1462bc5e8 + 0x1b0) & 0x80) != 0) {
    (**(code **)(*DAT_1462bc5e0 + 0xd8))(DAT_1462bc5e0,*(undefined4 *)(DAT_1462bc5e8 + 0x60));
  }
```

and slot `+0xd8` is `FUN_141cd17b0` (created with `--create`; it is 1 instruction of arithmetic):
`return param_2 < (end - begin) / 0x30` — i.e. **"is this a valid AA mode index"**. The dirty bit
`0x80` is set only when the AA slot changed (`renderer.c:34918`:
`if (*(int *)(lVar3 + 0x60) != iVar4) { *(undefined4 *)(lVar3 + 0x1b0) = 0x80; }`).

### 1.4 SMAA — does not exist in this build

| scan | result |
|---|---|
| `grep -i smaa` over all 89 `.fx` + 67 `.fxh` in `data/shaders` | **0 hits** |
| `grep -i` for `AreaTex|SearchTex|edgesearch|blend_weights` in the same | **0 hits** |
| `strings_matching(['smaa'])` over the image's 67,506 defined strings | **0 hits** |
| raw byte scan of **every** initialised block (`.text` 82 MB, `.xtext` 16 MB, `.rdata` 6.8 MB, `.sdata`, `.text1` 320 MB, `.data`, …) for ASCII `SMAA` and UTF-16LE `S\M\A\A` | 2 hits, both false: `0x1451e90f8` = the **ini key name**, and `0x150cc693d` = `SMAA_` inside random `.text1` code bytes |
| raw byte scan for `AreaTex` / `SearchTex` | only substring hits: `CConstructionAreaTextSource` (`0x14513d020`), `ItemSearchText` (`0x1452e4308`) |
| decompiled-corpus scan for a reader of `CEngineSettings+0x64` (both spellings `+ 0x64)` and `+ 100)`, over all 8,225 `renderer.c` functions + 5,121 `named.c` functions) | **0 readers** |

The `SMAA` value is *stored* (validator `renderer.c:34940`:
`uVar5 = *(undefined4 *)((longlong)param_2 + 0x24); ... *(undefined4 *)(lVar3 + 100) = uVar5;`),
is *serialised* into the settings blob (`0x141c44f20`, `puVar12[10] = uVar29` where
`uVar29 = *(undefined4*)(lVar13 + 100)`), and is never consumed. **`SMAA` is a dead key.**

> Correction to `docs/anno1800/engine/ENGINE-RENDERER.md:270` ("bloom (bright pass + 5 blur/combine passes), SMAA
> (commented in this file)"): `posteffect_aa_bloom.fx` contains no SMAA — not active, not
> commented out. The word does not occur in any shipped shader.

### 1.5 Resources

| resource | format / size | source |
|---|---|---|
| scene colour `cTexture2` (MSAA colour) | `Texture2DMS<float4>`, sample count = `AA_SAMPLES` | `posteffect_aa_bloom.fx:13`, `:162` |
| scene stencil `cTexture3` | `Texture2DMS<uint2>`, same sample count | `posteffect_aa_bloom.fx:19`, `:360` |
| bloom bright/combine targets | see §3.6 | `default.pfx:1-3`, `posteffect_aa_bloom.fx:589` |
| DXGI format of the MSAA colour | **UNKNOWN** — `g_ColorInput` is bound by name only (`default.pfx:7`); the RT definition is runtime | — |

### 1.6 Constants

| constant | value | source |
|---|---|---|
| `AA_SAMPLES` (define) | `entry[AntiAliasing].+0x20`; `1` when `AntiAliasing == 0` | `0x141e98a73`, `0x141e98aa8` |
| `MSAA_ENABLED` (define) | defined iff `0 < AntiAliasing < entryCount` | `0x141e98a39-0x141e98a59` |
| `AntiAliasing` slot | `CEngineSettings+0x60`, legal `0..3` | `0x141cd13c0`, `0x1451e3780[5] = 3` |
| `SMAA` slot | `CEngineSettings+0x64`, legal `0..1`, **unread** | `0x141cd13c0`, `0x1451e3780[6] = 1` |
| unset sentinel | `0x7fffffff` → clamps to the maximum | `renderer.c:34402-34414` + `renderer.c:34847-34849` |

### 1.7 DX12 implementation checklist

1. Decide the sample count **once**, before creating the scene targets. In DX12 the count is
   `DXGI_SAMPLE_DESC{Count = AA_SAMPLES, Quality = 0}` on: the scene colour, the scene depth, and
   the scene stencil. The engine's own table is per-device and not in the image (§1.8); a viewer
   can hardcode `{1, 2, 4, 8}` for AA modes 0..3.
2. Every PSO that renders into those targets needs the same `SampleDesc.Count`; a PSO whose count
   differs fails `CreateGraphicsPipelineState`. That is the engine's `MSAA_ENABLED` define —
   the shaders are compiled per sample count.
3. Resources that must be multisampled: colour, depth, stencil. Everything sampled *after* the
   resolve is single-sampled.
4. The resolve is `ResolveSubresource` **or** the shader's own loop. The engine does the loop
   inside the bloom-combine pixel shader (§1.1), which is why it can tone-map per sample. A
   faithful port therefore needs the resolve folded into the post shader, not a separate pass.
5. Stencil: the combine reads the *per-sample* stencil (`LOADSTENCILMS`). If the viewer does not
   keep a stencil buffer, drop the `CIRCLE_INTERSECTION_AREA_REF` / `OUTLINE_STENCIL_REF` gates
   (they are already inert without build grids, see `docs/anno1800/engine/ENGINE-POST-CONSTANTS.md` §2).
6. Do **not** implement SMAA. Nothing to port.

### 1.8 UNKNOWN

| gap | scans performed |
|---|---|
| sample count per AA mode (1/2/4/8 or other) | `engine+0x40/+0x48` are the begin/end of a runtime container, so the image holds no populated instance; no static array with a sample-count int at `+0x20` and stride `0x30` exists in `.rdata`/`.data`; corpus scan for writers of `engine+0x40`/`+0x48` with `0x30` stride found only the clear (`FUN_141cd1730`) and the clamp (`0x141c35770`) |
| which value a fresh install writes into `engine.ini` | no `engine.ini` on this machine (`%USERPROFILE%\Documents\Anno 1800` absent), none in `data/config`, `logs\*.txt` are 0 bytes; the ini loader was not traced |
| DXGI format of the MSAA colour target | `g_ColorInput` is name-bound only; the RT definition table (`.rdata` name array `0x145f04900`, 26 entries) holds names, not formats |

### 1.9 Verdict for the viewer

**Not worth implementing.** It is the engine's *only* AA, but it costs a full multisampled scene
colour + depth + stencil and forces a PSO permutation per sample count, and its resolve is welded
into the bloom-combine pass. A viewer that renders single-sampled and resolves nothing loses only
geometric edge AA; there is no SMAA to fall back to and nothing else in the pipeline does AA.

---

## 2. SSAO (and the `SCAO` question)

### Verdict (one line)

**A real, small, fully-specified SSAO**: a 6-technique compute chain on a quarter-res 16-slice
de-interleaved depth buffer, 8 directions × 4 steps (6×2 at medium), radius **0.5 world units**,
`NdotV − 0.2` bias, cross-bilateral blur, and the result is **multiplied into the ambient term**
through `CombineOcclusionFactors = lerp(min(a,b), a*b, 0.5)`. `SCAO` does not exist in this
build. Worth implementing: **yes** — highest value of the three.

### 2.1 The pass — `data/shaders/fx/ambient_ssao.fx`

Six compute techniques (`ambient_ssao.fx:408-454`):

```
LinearizeDepth     csLinearizeDepth      depth -> view depth (1/(d*c0+c1))
DeInterleaveDepth  csDeInterleaveDepth   8 gathers -> 8 array slices (+ a 2nd dispatch for slices 8..15)
AO_Compute         csAOCompute           the kernel
AO_ReInterleave    csAOReInterleave      quarter-res slices -> full-res AOZ
AO_BlurX           csAOBlurX             cross-bilateral, horizontal
AO_BlurY           csAOBlurY             cross-bilateral, vertical + pow(saturate(ao), cPowerExponent)
```

Thread group is a define, set by the engine to 16×16 (§2.2):
`[numthreads(SSAO_THREAD_GROUPS_X, SSAO_THREAD_GROUPS_Y, 1)]` (`ambient_ssao.fx:12`).

It samples **depth and normals, no positions**:

```hlsl
// ambient_ssao.fx:105-111
float3 SampleQuarterResPosVS(float2 uv)
{
	float depthVS = SAMPLETEXTURE2DARRAY_LOD(cDeInterleavedDepthTex, cPointClampSampler, uv, cSliceIndex, 0);
	return float3((cUVToView0 * uv + cUVToView1) * depthVS, depthVS);
}
```

```hlsl
// ambient_ssao.fx:146-167
	// Sample normals from global scene normal buffer
#ifdef MSAA_ENABLED
	float3 normalsWS = 0;
	for (uint i = 0; i < AA_SAMPLES; ++i) {
		normalsWS += TEXELFETCH2DMS(cSceneNormalsBuffer, fullResPixelCoords, i).xyz;
	}
	normalsWS /= float(AA_SAMPLES);
#else
	float3 normalsWS = TEXELFETCH2D(cSceneNormalsBuffer, fullResPixelCoords, 0).xyz;
#endif
	// Decode normals
	normalsWS = normalsWS * 2.0 - 1.0;
	float3 normalsVS = normalize(MUL(float4(normalsWS, 0), cMtxView).xyz);
```

The kernel (`ambient_ssao.fx:118-125`, `:184-232`):

```hlsl
float ComputeAO(float3 posVS, float3 normalsVS, float3 sampleVS, AORadiusDesc radiusDesc)
{
	float3 v	 = sampleVS - posVS;
	float  VdotV = dot(v, v);
	float  NdotV = dot(normalsVS, v) * rsqrt(VdotV);
	return saturate(NdotV - cNDotVBias) * saturate(VdotV * radiusDesc.NegInvRadius2 + 1.0);
}
```

```hlsl
		// Divide by NUM_STEPS+1 so that the farthest samples are not fully attenuated
		float stepSizePixels = (radiusDesc.RadiusPixels / 4.0) / (NUM_STEPS + 1);
		float4 rand = cJitter;
		const float alpha = 2.0 * PI / NUM_DIRECTIONS;
		...
		for (float dirIndex = 0; dirIndex < NUM_DIRECTIONS; ++dirIndex) {
			float angle = alpha * dirIndex;
			float2 direction = RotateVec2D(float2(cos(angle), sin(angle)), rand.xy);
			float rayPixels = (rand.z * stepSizePixels + 1.0);
			{   // first step -> smallScaleAO
				float2 snappedUV = round(rayPixels * direction) * cInvQuarterRes + texCoords;
				float3 sampleVS  = SampleQuarterResPosVS(snappedUV);
				rayPixels += stepSizePixels;
				smallScaleAO += ComputeAO(posVS, normalsVS, sampleVS, radiusDesc);
			}
			for (float stepIndex = 1; stepIndex < NUM_STEPS; ++stepIndex) {   // rest -> largeScaleAO
				...
				largeScaleAO += ComputeAO(posVS, normalsVS, sampleVS, radiusDesc);
			}
		}
		ao = (smallScaleAO * cSmallScaleAOFac) + (largeScaleAO * cLargeScaleAOFac);
		ao /= (NUM_DIRECTIONS * NUM_STEPS);
	}
	cOutQuarterSizeAOTex[uint3(dtID.xy, 0)] = saturate(1.0 - ao * 2.0);
```

The depth-dependent radius (`ambient_ssao.fx:88-101`):

```hlsl
AORadiusDesc GetAORadiusDesc(float depthVS)
{
	AORadiusDesc desc;
	desc.RadiusPixels  = cRadiusToScreen / depthVS;
	desc.NegInvRadius2 = cNegInvRadius2;
	// Background depth modification
	ScaleAORadius(desc, max(1.0, cBackgroundRadiusPixels / desc.RadiusPixels));
	// Foreground depth modification
	ScaleAORadius(desc, min(1.0, cForegroundRadiusPixels / desc.RadiusPixels));
	return desc;
}
```

and the early-out (`:174-180`): `if (radiusDesc.RadiusPixels < 1.0 || posVS.z >= cProjDesc.y - 3) ao = 1.0`.

The blur (`:266-276`, `:394-403`) is a 2-tap-slope cross-bilateral with
`blurSigma = (KERNEL_RADIUS + 1) * 0.5`, and the **only** non-linear step is the final
`pow(saturate(ao), cPowerExponent)` in `csAOBlurY`.

### 2.2 The kernel size — 8 × 4 (Ultra) / 6 × 2 (Medium) / off (Low)

`NUM_DIRECTIONS`, `NUM_STEPS`, `KERNEL_RADIUS`, `USE_ADAPTIVE_SAMPLING` and the thread-group size
are **compile-time defines** injected from `CEngineSettings`. The injector is `FUN_141da3ee0`
(`0x141da3ee0`):

```c
  lVar5 = DAT_1462bc5e8;                                  // CEngineSettings
  lStackX_8._0_4_ = 0x10;
  FUN_141e08cc0(&lStack_68,0,"SSAO_THREAD_GROUPS_X",&lStackX_8);      // = 16
  lStackX_8 = CONCAT44(lStackX_8._4_4_,0x10);
  FUN_141e08cc0(&lStack_68,lStack_60,"SSAO_THREAD_GROUPS_Y",&lStackX_8);  // = 16
  FUN_141e09d10(&lStack_68,lStack_60,"NUM_DIRECTIONS",lVar5 + 0x154);
  FUN_141e09d10(&lStack_68,lStack_60,"NUM_STEPS",     lVar5 + 0x158);
  FUN_141e09d10(&lStack_68,lStack_60,"KERNEL_RADIUS", lVar5 + 0x15c);
  if (*(char *)(lVar5 + 0x160) != '\0') {
    lStackX_8 = CONCAT44(lStackX_8._4_4_,1);
    FUN_141e08cc0(&lStack_68,lStack_60,"USE_ADAPTIVE_SAMPLING",&lStackX_8);
  }
  FUN_140051850(auStack_50,L"data/shaders/fx/ambient_ssao.fx");
  FUN_141e9b9b0(DAT_1462bc728,plVar1,auStack_50,&lStack_68,&DAT_14504cb43,0,lVar4,0);
```

The four values are written by the quality-preset function `FUN_14f8db900`, keyed on
`CEngineSettings+0x50` = slot **1 = `Lighting`**:

```
14f8db933: MOV ECX,[RCX + 0x50]          ; Lighting quality level
14f8db954: TEST ECX,ECX
14f8db956: JZ 0x14f8dba1e               ; 0 -> SSAO off
14f8db967: SUB ECX,0x1
14f8db96a: JZ 0x14f8db9d6               ; 1 -> medium branch
14f8db975: MOV dword ptr [RDI + 0x154],0x8    ; NUM_DIRECTIONS = 8
14f8db97f: MOV dword ptr [RDI + 0x158],0x4    ; NUM_STEPS      = 4
14f8db989: MOV dword ptr [RDI + 0x15c],0x4    ; KERNEL_RADIUS  = 4
14f8db993: MOV byte  ptr [RDI + 0x160],0x1    ; USE_ADAPTIVE_SAMPLING = 1
```

Medium branch (`0x14f8db9d6`) — the immediates are XOR-obfuscated against the engine's own code
bytes, which is why they do not look like numbers:

```
14f8db9df: MOV ECX,dword ptr [0x1526a9f2c]   ; = 0x48243489  (bytes 89 34 24 48)
14f8db9e5: XOR ECX,0x4824348f
14f8db9eb: MOV dword ptr [RDI + 0x154],ECX   ; NUM_DIRECTIONS = 6
14f8db9f1: MOV ECX,dword ptr [0x1526a9f30]   ; = 0xffffc1c7
14f8db9f7: XOR ECX,0xffffc1c5
14f8db9fd: MOV dword ptr [RDI + 0x158],ECX   ; NUM_STEPS = 2
14f8dba03: MOV ECX,dword ptr [0x1526a9f34]   ; = 0xc14800ff
14f8dba09: XOR ECX,0xc14800fd
14f8dba0f: MOV dword ptr [RDI + 0x15c],ECX   ; KERNEL_RADIUS = 2
14f8dba15: MOV byte  ptr [RDI + 0x160],0x0   ; adaptive off
```

(The XOR operands were read from the image: `0x1526a9f2c = 89 34 24 48`, `0x1526a9f30 = c7 c1 ff ff`,
`0x1526a9f34 = ff 00 48 c1`. `0x89 34 24` is literally `MOV [RSP],ESI` — the obfuscator keys
literals with its own instruction bytes.)

| Lighting level | NUM_DIRECTIONS | NUM_STEPS | KERNEL_RADIUS | adaptive |
|---|---|---|---|---|
| 0 | SSAO off (`0xe8 = 0`, `0x124 = 0`) | — | — | — |
| 1 | 6 | 2 | 2 | 0 |
| 2, 3 | **8** | **4** | **4** | **1** |

### 2.3 `cbSSAOGlobal` — the layout is proved by the 0x58-byte upload

`constants_ssao.fxh:10-30` declares 18 floats (0x58 bytes). The writer `FUN_141dc4120`
(`0x141dc4120`) fills the CPU mirror at **`this+0xa0`** and uploads exactly 0x58 bytes:

```c
  pfVar1 = (float *)(param_1 + 0xa0);        // renderer.c:290434
  ...
  cVar20 = (**(code **)(*plVar3 + 0x48))(plVar3,pfVar1,0x58);   // renderer.c:290552
```

⇒ field offsets are `0xa0 + (fxh offset)`, and the shader's own packing (`constants_ssao.fxh:12-29`)
gives the names:

| offset | field | value / formula | proving line |
|---|---|---|---|
| `+0x00` | `cInvQuarterRes` | `(4/W, 4/H)` | `renderer.c:290438-290439` |
| `+0x08` | `cInvFullRes` | `(1/W, 1/H)` | `renderer.c:290436-290437` |
| `+0x10` | `cUVToView0` | `(2/abs(m11), -2/abs(m22))` | `renderer.c:290444-290446` |
| `+0x18` | `cUVToView1` | `(-1/abs(m11), 1/abs(m22))` | `renderer.c:290442-290445` |
| `+0x20` | `cLinearizeDepth0` | `1/far − 1/near` | `renderer.c:290400` |
| `+0x24` | `cLinearizeDepth1` | `1/near` | `renderer.c:290399` |
| `+0x28` | `cNegInvRadius2` | **−1/radius² = −4.0** (radius 0.5) | `renderer.c:290456` (`fVar28 = -1.0`) |
| `+0x2c` | `cRadiusToScreen` | `radius · 0.5 · abs(m22) · H` | `renderer.c:290458` |
| `+0x30` | `cNDotVBias` | **0.2** (clamped 0..1) | `renderer.c:290497` |
| `+0x34` | `cPowerExponent` | **2.0** (clamped ≤ 6.0) | `renderer.c:290487` |
| `+0x38` | `cBlurSharpnessFar` | **12.0** (`3.0 · 4.0`) | `renderer.c:290502` |
| `+0x3c` | `cBlurSharpnessNear` | **120.0** (`10.0 · 3.0 · 4.0`) | `renderer.c:290507` |
| `+0x40` | `cBlurSharpnessNearDepth` | `(far−near)·0.05 + near` | `renderer.c:290508` |
| `+0x44` | `cBlurSharpnessFarDepth` | `(far−near)·0.2 + near + 1e-6` | `renderer.c:290511` |
| `+0x48` | `cSmallScaleAOFac` | **2.5** (`1.0 · 1/0.8 · 2`) | `renderer.c:290526` |
| `+0x4c` | `cLargeScaleAOFac` | **1.25** (`1.0 · 1/0.8`) | `renderer.c:290538` |
| `+0x50` | `cForegroundRadiusPixels` | `cRadiusToScreen / max(1e-6, near, 0.05·far·0.2)` | `renderer.c:290467` |
| `+0x54` | `cBackgroundRadiusPixels` | `cRadiusToScreen / max(1e-6, 2·near, 0.35·far·0.4)` | `renderer.c:290477` |

Per-draw block (`constants_ssao.fxh:34-39`): `cJitter` (float4), `cOffset` (float2, `0.5/0.5` then
`0.5/2.5` — `ambient_ssao.fx:52`), `cSliceIndex` (`0` then `8` — `ambient_ssao.fx:59`).

The radius itself (`renderer.c:290448-290455`):

```c
  fVar27 = *(float *)(lVar23 + 0x128) * DAT_14550d614;      // 2.0 * 0.25
  fVar31 = fVar26;                                          // fVar26 = DAT_14550d424 = 1e-06
  if (fVar26 <= fVar27) { fVar31 = fVar27; }
  if (*(char *)(lVar23 + 0x160) == '\0') { fVar31 = fVar31 * fVar30; }   // !adaptive: * 0.5
  *(float *)(param_1 + 200) = fVar28 / (fVar31 * fVar31);   // fVar28 = -1.0
```

`CEngineSettings+0x128 = 0x40000000` (2.0) is a constructor literal (`renderer.c:34435`), and
`0x14550d614 = 0.25` ⇒ **world-space radius = 0.5**; `0x14550d868 = 1.0`, `0x14550e1b0 = −1.0`,
`0x14550dbec = 4.0`, `0x14550d700 = 0.5`, `0x14550dc2c = 6.0`, `0x14550d74c = 0.6`,
`0x14550d530 = 0.05`, `0x14550d604 = 0.2`, `0x14550d694 = 0.4`, `0x14550d424 = 1e-06`.

### 2.4 How it is combined — multiplied into the ambient term

`functions_lighting_base.fxh:705-714`:

```hlsl
float CombineOcclusionFactors(float factor0, float factor1)
{
	// Can combine two AOs in different ways:
	// (1) Multiplication may darken some areas too much
	// (2) The minimum can look flat in some areas
	// So we try to get both formulas' strengths and reduce their weaknesses by merging them.
	float aoFactor = lerp(min(factor0, factor1), factor0 * factor1, 0.5);
	return aoFactor;
}
```

`functions_lighting_base.fxh:811-844`:

```hlsl
float SampleAmbientOcclusion(BRDFBaseInput baseInput, float3 probeCoords, float probeFactor, float inputAO, out float lsao)
{
	lsao = 1.0;
	if (baseInput.Flags & BRDF_FLAG_DISABLE_AO) { return 1.0; }
#ifndef DISABLE_LSAO_SAMPLING
	...
#endif
#ifndef DISABLE_SSAO_SAMPLING
	float ssao = saturate(TEXELFETCH2D(cSSAOTex, baseInput.PixelPos.xy, 0) + cSSAOOffset);
#else
	float ssao = 1.0;
#endif
	float aoFactor = CombineOcclusionFactors(inputAO,  ssao);
	      aoFactor = CombineOcclusionFactors(aoFactor, lsao);
	      aoFactor = lerp(1.0, aoFactor, cAOIntensity);
	return aoFactor;
}
```

and the AO then **multiplies** the ambient/irradiance terms —
`functions_pbr_lighting.fxh:43` `return baseInput.PerVertexAmbientLight * diffuseColor * ambientOcclusion;`
and `:54` `float3 diffuse = EnvIrradiance(N_rotated) * diffuseColor * cLgtAmbient * ambientOcclusion;`
— and the analytical (direct-light) term carries the same factor at `:328`
(`float3 diffuse = PI * diffuseColor * radiance * nDotL * ambientOcclusion;`).

Three gates decide whether a pixel gets SSAO at all:

* `cSSAOTex` is `register(t10)` (`constants.fxh:316`), and `cSSAOOffset` is
  *"SSAO enabled (offset = 0) or disabled (offset = 1)"* (`constants.fxh:89-90`) — the
  `saturate(... + cSSAOOffset)` is the runtime off switch;
* `DISABLE_SSAO_SAMPLING` is defined per shader for geometry that is not in the depth pre-pass:
  `cloth.fx:13`, `debug.fx:11`, `distance_cluster.fx:8`, `ghost.fx:12`, `model_glass.fx:32`,
  `model_icon.fx:18`, `model_vertex_anim.fx:30`, `prop_decal.fx:15`, `prop_impostor.fx:16`,
  `prop_plant.fx:24`, `prop_simple_pbr.fx:19`;
* the stencil ref is **all-ones** (`defines.fxh:83` `#define APPLY_SSAO_STENCIL_REF 0xFFFF`),
  replacing the old per-pixel mask (`defines.fxh:75`, commented out with
  *"as we have disabled SSAO due to quality reasons"* — that comment is stale: the pass is live,
  see §2.6).

### 2.5 `SCAO` — not implemented in this build

| scan | result |
|---|---|
| raw byte scan of every initialised block for ASCII/UTF-16 `SCAO` | **0 hits** |
| `strings_matching(['SCAO'])` over 67,506 defined strings | **0 hits** |
| corpus scan (`renderer.c` 8,225 fn + `named.c` 5,121 fn) for `SCAO` | **0 hits** |
| `data/config` for `SCAO_ENABLED` | **0 hits** |
| `data/config` for `SCAO*` | only `SCAOMinAmbient` / `SCAOFadeStart` / `SCAOFadeEnd` in `ambientsettings/local/*.xml` (e.g. `fpp_storm_test.xml:126-128`) — **dead tags**: their sibling keys `PostBlur` (`0x1451e8e90`), `BloomBias` (`0x1451e8f18`), `BloomBrightness` (`0x1451e8f08`) *are* strings in the exe, the `SCAO*` names are not |
| shaders for `SCAO` | **0 hits** in 89 `.fx` + 67 `.fxh` |

`SCAO_ENABLED` appears only inside shipped `.cfg` material configs (e.g.
`docs/anno1800/engine/ENGINE-DEBUGGING.md:101`, the `failure_config.cfg` material) and is never resolved by the
executable. **The only ambient occlusion that exists is the SSAO of §2.1-2.4** (plus the
per-vertex LSAO of `functions_lighting_base.fxh:823-832`, which is a probe-volume term, not a
screen-space pass).

### 2.6 Resources

| RT name (string) | dims | size | format id | source |
|---|---|---|---|---|
| `SSAO_VIEW_DEPTH` (`0x14520c620`) | 2D | full res (`W<<16` OR `H`) | `0x12` | `0x141eb047e-0x141eb04cd` |
| `SSAO_QUARTERSIZE_VIEW_DEPTH_ARRAY` (`0x14520c640`) | 2D array | `ceil(W/4) × ceil(H/4)`, 16 slices | `0x12` | `0x141eb04e6-0x141eb054c` |
| `SSAO_QUARTERSIZE_AO_TEX_ARRAY` (`0x14520c548`) | 2D array | `ceil(W/4) × ceil(H/4)`, 16 slices | `0x0b` | `0x141eb059d-0x141eb0620` |
| `SSAO_Z_TEX_0` (`0x14520c588`) | 2D | full res | `0x16` | `0x141eb060a` |
| `SSAO_Z_TEX_1` (`0x14520c5a8`) | 2D | full res | `0x16` | `0x141eb0656` |

Created by `FUN_141eb0410` through `FUN_141ebdc40` (the RT factory). The descriptor layout is
read straight off the stores (`0x141eb047e`-`0x141eb0497`): `+0x00` = texture type (`2` = 2D,
`3` = 2D array), `+0x04` = subtype, `+0x08` = **format id**, `+0x0c` = `(W<<16)|H`,
`+0x10` = flags (`0x10001` / `0x100001`), `+0x1c` = flag byte.

The format ids are the engine's `RenderFormat` enum, **not** DXGI — the enum↔DXGI table was not
located (§2.8). The array slice count is 16 (`ambient_ssao.fx:59` `cSliceIndex` = 0 then 8, 8
slices per dispatch).

### 2.7 DX12 implementation checklist

1. **Pass 1** — full-res `LinearizeDepth` CS: `1/(depth*cLinearizeDepth0 + cLinearizeDepth1)`,
   16×16 groups.
2. **Pass 2** — `DeInterleaveDepth`: 8 `Gather` of `cLinearDepthTex` per pixel, one dispatch per
   8-slice half (16 array slices), `cOffset` = `(0.5,0.5)` then `(0.5,2.5)`.
3. **Pass 3** — `AO_Compute` per slice (16 dispatches): quarter res, 16×16, `NUM_DIRECTIONS ×
   NUM_STEPS` = 32 taps with `cJitter` rotation, `saturate(1 - ao*2)`.
4. **Pass 4** — `AO_ReInterleave`: `slice = (x&3) + (y&3)*4`, packs `float2(ao, depthVS)`.
5. **Pass 5/6** — `AO_BlurX` / `AO_BlurY`: 2 directions × `KERNEL_RADIUS` taps per side with the
   depth-slope weight `exp2(-(r²·blurFalloff) - Δz²)`, `blurSigma = (KERNEL_RADIUS+1)/2`.
6. Bind the result as `t10` and multiply it into ambient/irradiance with
   `lerp(min(a,b), a*b, 0.5)` then `lerp(1.0, ao, cAOIntensity)`.
7. Needs: full-res depth, full-res normals (octahedral/2·n−1 encoded, world space), view matrix,
   projection `m11`/`m22`, near/far. **No position buffer, no velocity buffer.**
8. Copy the off-switch: `saturate(ao + cSSAOOffset)` with `cSSAOOffset ∈ {0,1}` — that is how the
   engine disables SSAO without recompiling.

### 2.8 UNKNOWN

| gap | scans performed |
|---|---|
| ~~`RenderFormat` id → DXGI mapping~~ RESOLVED 2026-11-09 | `0x12` = `RF_R16F`, `0x16` = `RF_R16G16F`, `0x0b` = `RF_R8`: the name→id map is built by `0x141eeb3a0` (ANNO1800-RENDER-FORMAT-IDS.md); the earlier "hash-ordered" array was the map's storage, not its builder |
| exact packed-size encoding of the quarter-res desc | the stores at `0x141eb04f4-0x141eb050e` are XOR-obfuscated (`(W+3)<<14 ^ (H+3)>>2`), so the field is not the plain `(W<<16)|H` of the full-res case; decoded only as "quarter resolution, round up" |
| `cSSAOOffset` / `cAOIntensity` numeric values | `cSSAOOffset` is a `cbPerFrame` member (`constants.fxh:90`); no writer found by name (constant names are not strings — the block is filled as a struct, as with `cbSSAOGlobal`) |
| `cBlurSharpnessNearDepth` base | `CEngineSettings+0x13c` is **never written** by the ctor `0x141c34cd0` (`renderer.c:34436-34447`), so it is 0 after allocation; the value is therefore `near` — but the zero comes from the allocator, not from a literal |

### 2.9 Verdict for the viewer

**Worth implementing.** It is one 6-technique chain, every constant is now known with an address
(radius 0.5, bias 0.2, power 2.0, 8×4 taps, `lerp(min, mul, 0.5)` combine), it needs no extra
G-buffer data beyond depth + normals, and it is the single largest visual difference between the
viewer's unoccluded ambient (`EnvIrradiance * ambientShare`, `Dx12Viewer.cs:1113`) and the game.

---

## 3. Bloom

### Verdict (one line)

**A 3-target ping-pong bloom**: one 2×2 downsample "bright" pass with a subtractive threshold
(`max(c − cBloomBias, 0) · cBloomBrightness`), two 9-tap separable blurs (scale 1.0 then 2.0),
and a combine that mixes the two blurred buffers at fixed `(1, 0.75, 0.25)` / `(0, 0.75, 0.25)`
weights and masks the addition by the scene alpha. Threshold and scale are **per-scene shipped
data** (`CAmbientSettings` `BloomBias` / `BloomBrightness`), not code literals.
The viewer implements it: six draws, three half-res `R11G11B10F` targets (§3.9).

### 3.1 The chain — `data/config/engine/posteffects/post/default.pfx`

```text
default.pfx:1-3
	rendertarget bright0 = new(0.5, 0.5, RF_R11G11B10F);
	rendertarget bright1 = new(0.5, 0.5, RF_R11G11B10F);
	rendertarget bright2 = new(0.5, 0.5, RF_R11G11B10F);

default.pfx:7     setTexture(2, g_ColorInput);
default.pfx:12    bright0 = shade("data/shaders/fx/posteffect_aa_bloom.fx", 0);   // Bright
default.pfx:19    bright1 = shade(..., 1);   // BlurHorizontal       (scale 1.0)
default.pfx:23    bright2 = shade(..., 2);   // BlurVertical         (scale 1.0)
default.pfx:27    bright1 = shade(..., 3);   // BlurHorizontalWide   (scale 2.0)
default.pfx:31    bright0 = shade(..., 4);   // BlurVerticalWide     (scale 2.0)
default.pfx:39    setTexture(3, g_Stencil);
default.pfx:41    g_Result = shade(..., 5);  // BloomCombineAA
```

There is **no mip chain and no downsample pyramid**: three half-res targets are ping-ponged, and
the combine reads `bright0` (the wide-blur result) and `bright2` (the narrow-blur result)
(`default.pfx:37-38`).

### 3.2 The bright pass / threshold

`posteffect_aa_bloom.fx:137-206` (the whole pass), the threshold at **`:184-190`**:

```hlsl
			colorSample = DecompressLDR(colorSample);

			float3 blurSample  = colorSample.rgb;
			float3 bloomSample = max(colorSample.rgb - cBloomBias, 0) * cBloomBrightness;

			sum.rgb += lerp(bloomSample, blurSample, cPostBlur);
			sum.a   += colorSample.a;
```

So the threshold is a **subtractive bias in linear HDR units** (`cBloomBias`), not a luma/key
threshold, and `cBloomBrightness` is a plain multiplier. `cPostBlur` blends the bright result
against the raw colour (that is the engine's "post blur" toggle, and it also switches the combine
weights — §3.4).

Four details that change the result:

* the pass is a **2×2 box downsample**: `int2 pixelCoords = input.Position.xy * 2.0 + float2(x, y)`
  (`:164`, `:171`) with `output.Color.rgba = sum.rgba / 4.0` (`:194`) — 4 full-res texels per
  half-res output, "so we get a better result (reduced flickering) by applying the brightness
  threshold to every sub-pixel individually" (`:139-140`);
* `const float MAX_BRIGHTNESS = 256.0;` (`:151`) clamps each sample before the threshold;
* exposure is applied **before** the threshold when eye adaptation is on (`:175-182`,
  `colorSample.rgb *= cExposureBuffer[0]`);
* the output is LDR-compressed for storage in `R11G11B10F` (`:196` `CompressLDR`), so the blur
  passes operate on compressed values and the combine `DecompressLDR`s them (`:321-322`).

### 3.3 The blur — 9 taps, two scales

`posteffect_aa_bloom.fx:218-278`:

```hlsl
#define NUM_SAMPLES 9//17

void psBlur(in VSOutBrightAndBlur input, out PSOut output, uniform float2 dir, uniform float scale)
{
	if (scale == 0.0) { output.Color = SAMPLETEXTURE2D(cTexture0, cLinearClampSampler, input.TexCoord.xy); return; }
	...
	float2 texelSize = float2(1.0, 1.0) / textureDimensions.xy;
	float2 ht = texelSize * float2(0.5, 0.5);        // half texel

	offsets[0]  = float2(0.0, 0.0);							weights[0] = 1.0;
	offsets[1]  = dir * (texelSize *  1.0 * scale + ht);	weights[1] = 0.2;
	offsets[2]  = dir * (texelSize * -1.0 * scale - ht);	weights[2] = 0.2;
	offsets[3]  = dir * (texelSize *  3.0 * scale + ht);	weights[3] = 0.08;
	offsets[4]  = dir * (texelSize * -3.0 * scale - ht);	weights[4] = 0.08;
	offsets[5]  = dir * (texelSize *  5.0 * scale + ht);	weights[5] = 0.02;
	offsets[6]  = dir * (texelSize * -5.0 * scale - ht);	weights[6] = 0.02;
	offsets[7]  = dir * (texelSize *  7.0 * scale + ht);	weights[7] = 0.005;
	offsets[8]  = dir * (texelSize * -7.0 * scale - ht);	weights[8] = 0.005;
```

Note the **+ half-texel offset on every tap** (`ht`): the kernel is deliberately shifted by half a
texel, and the weights sum to `1.61` (`1 + 2·(0.2+0.08+0.02+0.005)`) and are normalised at `:277`
(`output.Color /= weightSum`).
The texture size is taken from the viewport, not the texture (`:235-241`, an NVIDIA 347.09
workaround) — a viewer should use the target size.

Techniques (`:531-585`): `BlurHorizontal`/`BlurVertical` pass `scale = 1.0`;
`BlurHorizontalWide`/`BlurVerticalWide` pass `scale = 2.0`.

### 3.4 The combine

`posteffect_aa_bloom.fx:419-444` (non-MSAA branch; the MSAA branch `:313-332` is identical in
structure):

```hlsl
	#ifdef BLOOM_ENABLED
		float2 textureDimensions;
		GET_TEXTURE2D_SIZE(cTexture1, textureDimensions);
		float2 halfTexelSize = float2(0.5, 0.5) / textureDimensions;

		float2 sampleCoordsTopLeft = input.TexCoord.xy - halfTexelSize;
		float4 bright1 = DecompressLDR(SAMPLETEXTURE2D(cTexture1, cLinearClampSampler, sampleCoordsTopLeft));
		float4 bright2 = DecompressLDR(SAMPLETEXTURE2D(cTexture0, cLinearClampSampler, sampleCoordsTopLeft));

		// lerp between the bloom version and the blur version
		float3 bloomFactors	= float3(1, 0.75, 0.25);
		float3 blurFactors	= float3(0, 0.75, 0.25);

		float3 factors = lerp(bloomFactors, blurFactors, cPostBlur);

		float3 bloomAddition = (factors.y * bright1.rgb) + (factors.z * bright2.rgb);

		// Note that we have to mask the bloom/post-blur to prevent additive halos. This is because
		// the bright render targets don't have alpha (using R11G11B10F)
		color.rgb = (factors.x * color.rgb) + (bloomAddition * color.a);
	#endif
```

i.e. `out = f.x·scene + (0.75·blurNarrow + 0.25·blurWide)·sceneAlpha`, with
`f.x = 1 − cPostBlur`. `BLOOM_ENABLED` is a hard `#define` at `:25` and is only undefined for
environment-map rendering (`:29-31`) — so bloom is **always on** in the normal frame; there is no
`if (cBloom)` around it in `default.pfx`.

### 3.5 The constants — per-scene shipped data, not code literals

`cbPostEffect` (`constants_posteffect.fxh:12-17`) carries `cPostBlur`, `cBloomBias`,
`cBloomBrightness` at `+0x00/+0x04/+0x08`. The writer is `0x141ee6030`
(`renderer.c:483134-483150`):

```c
  lVar15 = *(longlong *)(DAT_1462bc7d0 + 0x4d60);                    // current CAmbientSettings
  uVar20 = FUN_1443fe4c0(*(undefined4 *)(lVar15 + 0xc20),DAT_14550da78);   // BloomBias
  uVar21 = FUN_1443fe4c0(*(undefined4 *)(lVar15 + 0xc24),uVar21);          // BloomBrightness
  ...
  if ((*(byte *)(DAT_1462d7748 + 0x310) >> 5 & 1) != 0) {            // render-pass hint
    uVar21 = 0;                                                      // -> bloom brightness 0
  }
  ...
  if (*(char *)(param_1 + 0x10) != '\0') {
    uVar2 = *(undefined4 *)(lVar15 + 0xc0c);                         // PostBlur
    *(undefined4 *)(param_1 + 0x54) = uVar20;                        // cBloomBias
    *(undefined4 *)(param_1 + 0x58) = uVar21;                        // cBloomBrightness
    *(float *)(param_1 + 0xd4) = fVar22;                             // cDarkeningFactor
    *(undefined4 *)(param_1 + 0x50) = uVar2;                         // cPostBlur
```

`renderer.c:483147/483148/483150` — `0x50 + 0x04 = 0x54`, `+0x08 = 0x58`, `+0x00 = 0x50`: the
offsets match `cbPostEffect` exactly, so the mapping is `CAmbientSettings+0xc20 = BloomBias`,
`+0xc24 = BloomBrightness`, `+0xc0c = PostBlur`.

The values are **shipped per-scene XML**, e.g.:

```
data/config/engine/ambientsettings/local/moderate_01.xml:90-91
  <BloomBias>1.800000</>
  <BloomBrightness>0.650000</>
data/config/engine/ambientsettings/local/fpp_south_america_adjust.xml:84-85
  <BloomBias>1.500000</>
  <BloomBrightness>0.100000</>
data/config/engine/ambientsettings/local/fpp_storm_test.xml:102-103
  <BloomBias>0.000000</>
  <BloomBrightness>0.000000</>
```

so `BloomBias ∈ [0, 1.8]` and `BloomBrightness ∈ [0, 0.65]` across the 40+ shipped ambient
settings. There is **no compiled-in threshold**: `BloomBias`/`BloomBrightness` are strings in the
exe (`0x1451e8f18`, `0x1451e8f08`) because the ambient-settings loader looks them up by name.

### 3.6 Resources

| target | format | size | source |
|---|---|---|---|
| `bright0`, `bright1`, `bright2` | `R11G11B10F` (`RF_R11G11B10F`) | `0.5 × 0.5` of the frame | `default.pfx:1-3` |
| `BloomCombineAA` output | `RTT_POST_INTERMEDIATE` | full frame | `posteffect_aa_bloom.fx:589` |
| blue-noise dither | 32×32 `R8_UNORM` | `blue_noise_32_0.dds` | `posteffect_aa_bloom.fx:98`, see `docs/anno1800/engine/ENGINE-POST-CONSTANTS.md` §4 |
| exposure | `StructuredBuffer<float> cExposureBuffer`, read as `cExposureBuffer[0]` | eye-adaptation exposure | `constants_posteffect.fxh:75`, `posteffect_aa_bloom.fx:180` |

Total extra memory: `3 × (W/2)·(H/2)·4 B` (R11G11B10F is 4 B/px) — at 1920×1080 that is 3 × 2 MB.

### 3.7 DX12 implementation checklist

1. Three `R11G11B10_FLOAT` textures at `ceil(W/2) × ceil(H/2)`, `RENDER_TARGET | PIXEL_SHADER_RESOURCE`,
   no mips, `D3D12_RESOURCE_STATE_PIXEL_SHADER_RESOURCE` as the steady state.
2. Pass 1 (Bright): fullscreen triangle, read `g_ColorInput` with **4 explicit texel fetches** at
   `2·p + (0..1)` — not a bilinear tap — clamp to 256, `DecompressLDR`, ×exposure,
   `max(c − cBloomBias, 0) · cBloomBrightness`, `lerp(·, c, cPostBlur)`, ÷4, `CompressLDR`.
3. Passes 2-5: 9-tap separable with the weights above, `ht = 0.5 texel`, scale 1 then 2,
   ping-pong `bright0→bright1→bright2→bright1→bright0`.
4. Pass 6 (combine): read `bright0` and `bright2` at `uv − 0.5 texel` (half-texel shift),
   `factors = lerp((1,0.75,0.25), (0,0.75,0.25), cPostBlur)`,
   `out = factors.x·scene + (0.75·bright0 + 0.25·bright2)·sceneAlpha`.
5. Feed `cBloomBias`/`cBloomBrightness` from the shipped ambient-settings XML (default
   `1.8 / 0.65` for the `Moderate_01` island), `cPostBlur` likewise; never hardcode a threshold.
6. `R11G11B10F` has **no alpha** — the `sceneAlpha` mask is the reason additive halos do not
   appear. Keep it, or use `RGBA16F` and drop the mask.

### 3.8 UNKNOWN

| gap | scans performed |
|---|---|
| `PostBlur` value in the shipped ambient settings | the key exists in the exe (`0x1451e8e90`) and at `CAmbientSettings+0xc0c`, but **no `PostBlur` tag in any of the 40+ `ambientsettings/local/*.xml`** — so it comes from the *global* `ambientsettings/default` (not extracted) or from `FUN_1443fe4c0`'s default (`DAT_14550da78`, value not read) |
| `CompressLDR` / `DecompressLDR` exact transfer | defined in `include/functions.fxh`; not needed for a viewer that keeps `RGBA16F` bloom targets |
| which render-pass hint bit 5 of `DAT_1462d7748+0x310` is | only its effect is proved: `uVar21 = 0` (bloom brightness forced to 0) |

### 3.9 What the viewer implements

The six-draw chain is in `src\IslandEditor.Viewer\Rendering\Dx12Viewer.cs:1124-1133`: Bright (`default.pfx:12`),
BlurHorizontal (`:19`), BlurVertical (`:23`), BlurHorizontalWide (`:27`), BlurVerticalWide (`:31`) and
BloomCombineAA (`:41`), into three half-res `R11G11B10F` targets. The only game data it needs
(`BloomBias`, `BloomBrightness`, `PostBlur`) comes from the ambient settings the viewer parses. The
combine also carries the tone map and the dither; the MSAA resolve is not used because the viewer
renders single-sampled.

---

## 4. What actually runs on UltraHigh

| pipeline | runs? | evidence |
|---|---|---|
| **Bloom** | **always** — no gate in `default.pfx`; `BLOOM_ENABLED` is a hard define (`:25`) | `default.pfx:12-41`, `posteffect_aa_bloom.fx:25` |
| **SSAO** | **yes**, whenever `Lighting` ≥ 1; on UltraHigh (`Lighting = 3`, the max of `0x1451e3780[1] = 3`) it runs at **8 directions × 4 steps, KERNEL_RADIUS 4, adaptive sampling on** | `0x14f8db933-0x14f8db993`, `0x1451e3780`, `0x141da3ee0` |
| **MSAA (AA)** | **yes, as the only AA** — the resolve is inside the mandatory combine pass; the sample count is the `Anti-Aliasing` slot | `posteffect_aa_bloom.fx:334-400`, `0x141e98a73` |
| **SMAA** | **never** — no shader, no pass, no reader of the slot | §1.4 |

The `Anti-Aliasing` / `SMAA` values themselves are ini data, and the ini is written per machine
(no `engine.ini` ships, none on this machine). What is provable from the binary is the sentinel
behaviour: the constructor sets all 13 slots to `INT_MAX`, and the validator clamps with
`min(value, max)`, so `INT_MAX` decodes to the **maximum** (`Anti-Aliasing = 3`, `SMAA = 1`) — not
to 0/off. Which value the game writes for a fresh profile is UNKNOWN (§1.8).

---

## 5. Corrections to existing docs

| doc | claim | correction |
|---|---|---|
| `docs/anno1800/engine/ENGINE-RENDERER.md:270` | "bloom (bright pass + 5 blur/combine passes), **SMAA (commented in this file)**" | correct: `default.pfx` carries the SMAA block commented out (`//if (cSMAA)`, four `posteffect_smaa.fx` shades). Bloom is Bright + 4 blurs + combine = 6 draws (`default.pfx:12-41`). |
| `docs/anno1800/engine/ENGINE-RENDERER.md:272` | lists `ambient_ssao.fx` among post effects | it is not a post effect: it is a **compute** chain that runs before lighting, writing `cSSAOTex` (`t10`) which every lit shader samples. |
| `defines.fxh:75` (shader comment) | "as we have disabled SSAO due to quality reasons" | stale: the stencil ref was replaced by all-ones (`:83`) and the pass is live and gated on the Lighting quality level (§2.2). |

---

## 6. Tooling notes

* **The reference database is empty.** `ghidra_cli.py xref` returns `REFS=0` for everything. Use
  `%TEMP%\opencode\postscan\scanref.py` (RIP-disp32, all four byte alignments) for code references,
  and an **absolute 8-byte pointer scan** (`%TEMP%\opencode\aascan\ptrscan.py abs8 <va>`) for the
  `.rdata` tables — the ini-key array and the RT-name array are only reachable that way (they are
  referenced from a data table, not from code).
* **`MemoryBlock.getBytes(Address,int)` does not exist**; the working call is
  `mem.getBytes(addr, JArray(JByte)(n))` from `jpype`. A Python `array.array` buffer silently
  stays zero (JPype copies it), which makes a byte scan report "0 hits" for strings that provably
  exist. That cost one wrong scan in this session.
* **`.text1` (320 MB) is largely undecompiled** and holds obfuscated helpers such as
  `FUN_14f8db900`. `decomp <addr> --create` works there (in-memory only, never saved).
* **Obfuscated literals.** `FUN_14f8db900` encodes the medium SSAO preset as
  `code_bytes_at(0x1526a9f2c) ^ 0x4824348f`. If a literal looks like a random 32-bit constant,
  dump the bytes at the address it XORs and decode.
* **Useful globals added by this pass**

  | global | meaning | evidence |
  |---|---|---|
  | `0x145f046a0` | 13 engine-settings key names (index = `(offset−0x4c)/4`) | `0x141cd13c0` |
  | `0x1451e3780` | 13 per-setting maxima `{2,3,4,2,2,3,1,2,1,1,4,4,5}` | `0x141c35770` |
  | `0x145f04900` | 26 render-target names (`RT_MODEL` … ) | `0x141eb2446` |
  | `0x1462bc5e8` | `CEngineSettings` singleton | `0x141c34cd0` |
  | `0x1462bc5e0` | render-engine object (AA-mode table at `+0x40`, 0x30 stride) | `0x141cd0d80` |
  | `0x1451ec688` | render-engine vtable (slot `+0xd8` = `IsValidAntiAliasMode`) | `0x141cd0d80` |
  | `0x14520b890` / `0x14520b8a0` | `AA_SAMPLES` / `MSAA_ENABLED` define names | `0x141e989ad`, `0x141e98a77` |
  | `0x145200620` / `0x145200630` / `0x145200708` | `NUM_STEPS` / `NUM_DIRECTIONS` / `KERNEL_RADIUS` define names | `0x141da3ee0` |
