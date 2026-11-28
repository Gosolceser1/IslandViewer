# RD3D pass state binder — `Anno1800.exe`

Game: 1800        Topic: reference
Status: current
Last verified: 2026-11-03 (mtime)
Supersedes: -        Superseded by: -

Scope: the **pass state binder** family (`0x141cdd150/200/240/310`), the pass state-tracking fields
`pass+0x30d8/+0x30e0/+0x30e4`, the `IORecord` `a`/`b`/`c` fields, `SetupRenderState`,
`SetupRenderTargetFormats`, and barrier discipline.

All addresses are `Anno1800.exe` VA. Raw bodies: `RD3D-PASSBIND-DECOMPILED.txt`.
Method: Ghidra 12.2 headless, read-only, `-noanalysis` (project `ghproj_passbind`). No RTTI available;
names come from logged literals (`AsciiFind`), the name-registration function `0x141ce2c30`, and the
D3D12 structure layout recovered from the code itself.

---

## 0. Executive summary — three corrections to earlier dossiers

| Earlier claim | Status | Evidence |
|---|---|---|
| `0x141cdd150/200/240/310` are the barrier / state-transition translator | **WRONG** | None of the four functions contains a single D3D12 call. They touch only TLS render-context fields `+0x128`/`+0x130`/`+0x168` and dispatch three virtuals (`+0x18`, `+0x28`, `+0x30`) on IO-set / IO-element objects. §4 |
| `IORecord` `+0x10/+0x14/+0x18` = `a`/`b`/`c` | **CORRECT** | `DefineRenderPassIO` writes `param_4/5/6` to `+0x10/+0x14/+0x18`; call sites pass `a,b,c` as args 4,5,6. §5 |
| The `DAT_1451f39a0` remap table's per-value names are unknown | **RESOLVED** | `0x141ce2c30` builds a `name → enum` map for every index of that table. §6 |
| The PSO "state struct" is an engine-private struct | **RESOLVED** | It is a **`D3D12_GRAPHICS_PIPELINE_STATE_DESC`**, 0x290 bytes, verified field-by-field against the Win32 layout. §7 |

---

## 1. Function table

| Address | Name | Role |
|---|---|---|
| `0x141c389b0` | `RegisterPasses` (70 `RegisterPass` calls; 73 xrefs incl. 3 data) | registers every render pass as `(passId, subId, callback, name)` |
| `0x141c398e0` | `DefineAllRenderPassIO` (149 records) | the built-in pass-IO declarations; 149 × `DefineRenderPassIO` |
| `0x141c3db80` | `rd3d::CRenderEngine::DefineRenderPassIO` | appends one 0x40-byte `IORecord` to the pass's IO list |
| `0x141cdd150` | IO-set **open** | select the descriptor set for `(resource, state)`; returns element count |
| `0x141cdd200` | IO-set **close** | clears the current set pointer |
| `0x141cdd240` | IO-element **bind** | dispatches element vtable `+0x28` |
| `0x141cdd310` | IO-element **unbind** | dispatches element vtable `+0x30` |
| `0x141ce2c30` | render-state / sampler **name table builder** | builds `name → key` (1…0x2c) and `valueName → enum` |
| `0x141d4ba70` | `CEffectFilePass12::CreateGraphicsPipelineStateObject` | builds the `D3D12_GRAPHICS_PIPELINE_STATE_DESC` |
| `0x141d4c010` | `SetupRenderTargetFormats` | `NumRenderTargets`, `RTVFormats[8]`, `DSVFormat`, `SampleDesc` |
| `0x141d4c330` | `SetupRenderState` | blend / rasterizer / depth-stencil blocks from the key/value list |
| `0x141d4d050` | `BuildInputLayout` | `D3D12_INPUT_ELEMENT_DESC[]` |
| `0x141d4d2a0` | `DebugCheckRenderTargetFormat` | validates bound RT formats (re-runs `SetupRenderTargetFormats`) |
| `0x141d51900` | PSO **cache** `GetOrCreate` | hashes the desc, `std::map` lookup, creates on miss |
| `0x141edfa10` | **per-pass IO bind loop** | walks the `IORecord` array, drives the `0x141cdd*` cursor |
| `0x141ee0090` | bind one `IORecord` | resolves the resource, dispatches device virtual `+0xb0` |

Call graph of the binder:

```
RegisterPasses 0x141c389b0 ──registers──> per-pass stub  (LAB_141c39320 … LAB_141c398d0)
                                              │
                                              ▼
                                      0x141edfa10  (bind loop, one call per IO list)
                                        │  │  │  └── 0x141ee0090 (bind one record)
                                        │  │  └───── 0x141cdd240 (bind element)
                                        │  └──────── 0x141cdd150 (open set)
                                        └─────────── 0x141cdd310 / 0x141cdd200 (unbind/close)

CEffectFilePass12::CreateGraphicsPipelineStateObject 0x141d4ba70
   ├─ 0x141d4c010 SetupRenderTargetFormats
   ├─ 0x141d4c330 SetupRenderState
   ├─ 0x141d4d050 BuildInputLayout
   └─ 0x141d51900 PSO cache GetOrCreate
```

---

## 2. `IORecord` — exact layout (0x40 bytes)

Recovered verbatim from `DefineRenderPassIO` `0x141c3db80`:

```c
*piVar3       = spec[0];                                    // +0x00
piVar3[1]     = spec[1];                                    // +0x04
piVar3[2]     = spec[2];                                    // +0x08
piVar3[3]     = spec[3];                                    // +0x0c
*(u64*)(piVar3+4) = CONCAT44(param_5, param_4);             // +0x10 = a, +0x14 = b
*(u64*)(piVar3+6) = CONCAT44(uStack_2c, param_6);           // +0x18 = c, +0x1c = uninit
*(u64*)(piVar3+8) = param_7;                                // +0x20 = resource name
*(char**)(piVar3+10) = "rd3d::CRenderEngine::DefineRenderPassIO";  // +0x28
*(u64*)(piVar3+0xc) = CONCAT44(uVar4, param_9) & …;         // +0x30 = __LINE__, +0x34 = uninit
piVar3[0xe] = 3;                                            // +0x38
piVar3[0xf] = 3;                                            // +0x3c
```

| Offset | Width | Field |
|---|---|---|
| `+0x00` | `int` | `spec[0]` — target/usage spec word 0 |
| `+0x04` | `int` | `spec[1]` |
| `+0x08` | `int` | `spec[2]` |
| `+0x0c` | `int` | `spec[3]` |
| `+0x10` | `u32` | **`a`** — binding kind (see §5) |
| `+0x14` | `u32` | **`b`** — `EFormat` index of the view (see §5) |
| `+0x18` | `u32` | **`c`** — resource lifetime/role (see §5) |
| `+0x1c` | `u32` | uninitialised padding |
| `+0x20` | `char*` | resource name string |
| `+0x28` | `char*` | `"rd3d::CRenderEngine::DefineRenderPassIO"` |
| `+0x30` | `u32` | `__LINE__` |
| `+0x34` | `u32` | uninitialised |
| `+0x38` | `u32` | constant `3` |
| `+0x3c` | `u32` | constant `3` |

Signature: `DefineRenderPassIO(this, passId, int spec[4], u32 a, u32 b, u32 c, char* name, unused, u32 line)`.

Records live in a `std::vector<IORecord>` at `passObject+0xd8 … +0xe0` (`+0xe8` = capacity).
Duplicate suppression key = `(spec[0], spec[2], spec[3])`; `a` is range-guarded to `0…4`.

**`+0x10` is overwritten at bind time.** `0x141ee0090` reads `*(u64*)(record+0x10)` and treats it as a
resolved resource object (`if (*(char*)(res+0x19) == 0) return;` then `res+8` / `res+0x10`). So `a` is a
*declaration-time* value that the binder replaces with the resource pointer.

---

## 3. `a` / `b` / `c` enum tables

### 3.1 `a` — binding kind, `a ∈ {0, 2, 3, 4}`

Derived from the 149 declaration sites in `0x141c398e0` (all four values observed; `1` never appears
and is excluded by the range guard in `DefineRenderPassIO`).

| `a` | Meaning | Representative resources | Correlated `b` |
|---:|---|---|---|
| 0 | **buffer / raw typed-buffer view** (structured or typed SRV) | `modelMatrices`, `clothSimVertexSB`, `particlePerConfigData`, `particlePerConfig`, `particlePerDrawCall` | always `0x15` |
| 2 | **texture read-write** (compute in/out, UAV) | `fftH0`, `fftOmega`, `fftHt`, `fftTemp`, `fftDxyz`, `physWavesCur`, `physWavesNorm` | 4, 5, 8 |
| 3 | **texture write target** (UAV/RTV output) | `defaultDepth`, `defaultNormals`, `shadowInfo`, `ssrMain`, `ssrBlurCurFrame`, `fftLargeWaveDisplCompute`, `fftGradients0/1`, `physWavesNext`, `ssaoZTex1` | 4, 5 |
| 4 | **texture write target, alternate slot** | `shadowInfoTemp`, `ssrBlur0`, `ssaoViewDepth`, `ssaoQuarterViewDepth`, `ssaoQuarterAO`, `ssaoZTex0` | 4, 5 |

Hard correlation: **`a == 0` ⟹ `b == 0x15`** in every one of the 149 declarations. `a ≥ 2` always
carries a real `EFormat`. `a == 1` does not occur.

The same resource appears with different `a` depending on direction — e.g. `defaultDepth` is declared
`(a=3, b=4)` as a write target and `(a=0, b=0x15)` as a raw read view; `physWavesCur` appears as
`(2,4,2)`, `(0,0x15,2)` and `(0,0x15,0)`. So `a` is a *per-declaration* binding mode, not a property of
the resource.

### 3.2 `b` — `EFormat` index of the view, `b ∈ {4, 5, 8, 0x15, 0x16}`

`b` is an index into the engine `EFormat` enum, fully decoded in `RD3D-SHADERS.md` §7
(`DAT_1451f5920` = `EFormat → DXGI_FORMAT`, `PTR_s_UNKNOWN_145f04a70` = `EFormat → name`).

| `b` | `EFormat` | `DXGI_FORMAT` | Used for |
|---:|---|---:|---|
| `4` | `D32F` | 40 (`D32_FLOAT`) | depth views: `defaultDepth`, `defaultNormals`, `ssrMain`, `ssrBlurCurFrame`, `ssrBlur0`, `physWavesCur/Norm` |
| `5` | `R8G8B8X8` | 88 (`B8G8R8X8_UNORM`) | colour views: `shadowInfo`, `shadowInfoTemp`, `ssaoViewDepth`, `ssaoQuarterAO`, `ssaoZTex0/1`, `physWavesNext`, `fftHt`/`fftTemp`/`fftDxyz` |
| `8` | `R8G8B8A8_SRGB` | 29 (`R8G8B8A8_UNORM_SRGB`) | sRGB compute: `fftH0`, `fftOmega` |
| `0x15` | `R32_UINT` | 42 (`R32_UINT`) | raw / typed-buffer view — **always** when `a == 0` |
| `0x16` | `R16G16F` | 34 (`R16G16_FLOAT`) | 2-channel half-float view |

### 3.3 `c` — resource lifetime / role, `c ∈ {0, 1, 2, 4, 6}`

| `c` | Meaning | Evidence (declaration sites) |
|---:|---|---|
| 0 | **per-pass transient** | `defaultDepth`, `defaultNormals`, `shadowInfo`, `shadowInfoTemp`, `ssrMain`, `ssrBlur0`, `ssao*`, `fftLargeWaveDisplCompute`, `fftGradients0/1` |
| 1 | **per-draw / per-object** (constant for a draw call) | `modelMatrices`, `clothSimVertexSB`, `particlePerConfigData`, `particlePerConfig`, `particlePerDrawCall` |
| 2 | **previous-frame / history read** | `depthAfterTransparent`, `shadowInfoLastFrame`, `ssrBlurLastFrame`, `ssrCopy`, `fftLargeWaveDisplRead`, `physWavesCur` |
| 4 | **next-frame / ping-pong write** | `ssrBlurCurFrame`, `physWavesNext`, `physWavesNorm` |
| 6 | **scratch / temporary** | `fftH0`, `fftOmega`, `fftHt`, `fftTemp`, `fftDxyz` |

`c` is the ping-pong / lifetime selector: a `2`-declared resource is read as the previous frame's
result and the matching `4`-declared resource is written as the next frame's result
(`physWavesCur` ↔ `physWavesNext`, `ssrBlurLastFrame` ↔ `ssrBlurCurFrame`).

> `a` and `c` have **no name strings** in the binary — they are compile-time integer constants in the
> built-in declaration table (`0x141c398e0`) and in the `.fxo` schema reader (`0x141e30890`, owned by
> another agent). The names above are derived from usage, not read from an enum table. See §11.

---

## 4. The pass state binder family `0x141cdd150 / 200 / 240 / 310`

All four operate on the **TLS render context**:

```
ctx = *(TLS + 0x1560) -> +0x28
ctx+0x128 : currently open IO descriptor set   (0 = none)
ctx+0x130 : currently bound IO element         (0 = none)
ctx+0x168 : auxiliary cursor, cleared by 0x141cdd310
```

### `0x141cdd150` — open the IO set for `(resource, state)`

```c
if ((u32)state < (res->0x60 - res->0x58) >> 3) {        // state indexes a pointer array
    if (ctx->0x128 == 0) {
        set = ((void**)res->0x58)[state];
        if (set && (count = (set->0x38 - set->0x30) >> 3) != 0) {
            ctx->0x128 = set;
            set->vtable[0x18]();                         // "open" virtual
            return count;                                // number of elements
        }
    }
}
return 0;
```

`res+0x58/+0x60` is an array of **IO-set objects indexed by `state`** — i.e. one descriptor set per
*abstract usage/state* of the resource. Returns the element count, or 0.

### `0x141cdd200` — close the set

```c
ctx->0x128 = 0;
```

### `0x141cdd240` — bind element `index` of the open set

```c
set = ctx->0x128;
if (set && index < (set->0x38 - set->0x30) >> 3 && ctx->0x130 == 0) {
    elem = ((void**)set->0x30)[index];
    if (elem && elem->vtable[0x28](elem, arg3, arg4, arg5, arg6)) {
        ctx->0x130 = elem;
        return 1;
    }
}
return 0;
```

The five arguments reach the element's virtual `+0x28` unchanged. In the only caller
(`0x141edfa10`) they are `(0, 0, 0, 0, subresource)`.

### `0x141cdd310` — unbind the current element

```c
if (ctx->0x130) ctx->0x130->vtable[0x30]();
ctx->0x130 = 0;
ctx->0x168 = 0;
```

### What this family is *not*

There is **no `ResourceBarrier`, no `OMSetRenderTargets`, no viewport and no scissor** anywhere in the
four bodies. The only external effects are:

* three virtual dispatches (`set+0x18`, `elem+0x28`, `elem+0x30`),
* writes to `ctx+0x128`, `ctx+0x130`, `ctx+0x168`.

So the answer to "which one transitions a bound texture's state / binds render targets / sets
viewport-scissor" is: **none of them**. They are a *cursor* over the resource's pre-built descriptor
sets. `state` selects which set; `subresource` is forwarded to the element binder.

---

## 5. State-tracking fields `pass+0x30d8 / +0x30e0 / +0x30e4`

Written and read in exactly one place: the bind loop `0x141edfa10`.

| Field | Type | Meaning | Init |
|---|---|---|---|
| `pass+0x30d8` | `void*` | currently bound **texture** (the effect material slot) | `0` |
| `pass+0x30e0` | `int` | current **abstract state** selector (`0…3`) | `-1` |
| `pass+0x30e4` | `u32` | current **subresource** selector (`0…3`) | `-1` |

### The rebind cache

```c
if (tex == pass->0x30d8 && state == pass->0x30e0 && sub == pass->0x30e4)
    goto already_bound;                                   // skip all binder work

if (pass->0x30d8) { 0x141cdd310(); 0x141cdd200(); }       // unbind + close previous
pass->0x30d8 = tex; pass->0x30e0 = state; pass->0x30e4 = sub;
if (0x141cdd150(tex, state)) {                            // open the set for (tex,state)
    if (!0x141cdd240(…, 0,0,0,0, sub)) 0x141cdd200();     // bind element 0, close on failure
}
already_bound:
    … bind the record (0x141ee0090) …
```

Flush at the end of the pass:

```c
if (pass->0x30d8) {
    0x141cdd310();
    ctx->0x128 = 0;
    pass->0x30d8 = 0;
    *(u64*)(pass + 0x30e0) = 0xffffffffffffffff;          // both +0x30e0 and +0x30e4 = -1
}
```

**This is a redundant-bind cache, not a barrier tracker.** It prevents re-opening the same descriptor
set when consecutive IO records resolve to the same `(texture, state, subresource)` triple. It holds
one entry for the whole pass, so a target touched by two different passes is re-bound by each.

### Where `state` and `sub` come from

`state` (`iVar12`) is computed from `IORecord` `spec` bits:

| `state` | Condition |
|---:|---|
| 0 | `record+0x10 == 0`, `spec[3]` bit 10 clear, feature-gate false |
| 1 | `record+0x10 != 0` |
| 2 | `spec[3]` bit 10 clear, feature-gate **true** and `spec[0]` low byte non-zero |
| 3 | `spec[3]` bit 10 (`0x40000000000`) set |

`sub` (`uVar18`) is a 2-bit selector combining the IO-list index (`param_2`, 0…3) with `spec[3]` bits 8
and 11, and is forced to 0 for `state ∈ {2,3}`.

`param_2 ∈ {0,1,2,3}` selects which of four IO lists is being bound — the four lists are the vector
pairs at `DAT_1462bc6a8 + {0x90/0xa8, 0xc0/0xd8, 0xf0/0x108, 0x120/0x138}`.

---

## 6. Render-state enums (resolves `DAT_1451f39a0`)

`0x141ce2c30` builds two maps:

* `this+0xa0` : **state key name → key** (1 … 0x2c)
* `this+0xb0` : **value name → enum index** — the index is exactly the subscript into `DAT_1451f39a0`
* `this+0xc0` : border colour name → value

So `DAT_1451f39a0` is a **flat `enum value → D3D12 value` remap array, 47 entries (0…46)**, and the
engine's render-state enum values are *direct subscripts into it*. That is why the array looks like a
concatenation of unrelated tables: each enum owns a contiguous slice.

`SetupRenderState` `0x141d4c330` walks a `std::vector` of **12-byte records** `{key, value, rtIndex}`
at `param_3+0x28 … +0x30` and applies each to the PSO descriptor.

### 6.1 State keys (1 … 0x21 are consumed by `SetupRenderState`)

| Key | Name (from `0x141ce2c30`) | D3D12 destination | Offset |
|---:|---|---|---:|
| `0x01` | `ZEnable` | `DepthStencilState.DepthEnable` | `+0x1f0` |
| `0x02` | `ZFunc` | `DepthStencilState.DepthFunc` | `+0x1f8` |
| `0x03` | `ZWriteEnable` | `DepthStencilState.DepthWriteMask` (`==1` → `ALL`) | `+0x1f4` |
| `0x04` | `FillMode` | `RasterizerState.FillMode` | `+0x1c4` |
| `0x05` | `CullMode` | `RasterizerState.CullMode` | `+0x1c8` |
| `0x06` | `AlphaBlendEnable` | `BlendState.RenderTarget[i].BlendEnable` | `+0x80+i*0x28` |
| `0x07` | `IndependentBlendEnable` | `BlendState.IndependentBlendEnable` | `+0x7c` |
| `0x08` | `AlphaToCoverageEnable` | `BlendState.AlphaToCoverageEnable` | `+0x78` |
| `0x09` | `SrcBlend` | `RenderTarget[i].SrcBlend` | `+0x88+i*0x28` |
| `0x0a` | `DstBlend` | `RenderTarget[i].DestBlend` | `+0x8c+i*0x28` |
| `0x0b` | `BlendOp` | `RenderTarget[i].BlendOp` | `+0x90+i*0x28` |
| `0x0c` | `SrcBlendAlpha` | `RenderTarget[i].SrcBlendAlpha` | `+0x94+i*0x28` |
| `0x0d` | `DstBlendAlpha` | `RenderTarget[i].DestBlendAlpha` | `+0x98+i*0x28` |
| `0x0e` | `BlendOpAlpha` | `RenderTarget[i].BlendOpAlpha` | `+0x9c+i*0x28` |
| `0x0f` | `StencilEnable` | `DepthStencilState.StencilEnable` | `+0x1fc` |
| `0x10` | `TwoSidedStencilMode` | **not consumed** (both faces always written) | — |
| `0x11` | `StencilFail` | `FrontFace.StencilFailOp` | `+0x204` |
| `0x12` | `StencilZFail` | `FrontFace.StencilDepthFailOp` | `+0x208` |
| `0x13` | `StencilPass` | `FrontFace.StencilPassOp` | `+0x20c` |
| `0x14` | `StencilFunc` | `FrontFace.StencilFunc` | `+0x210` |
| `0x15` | `StencilRef` | **not consumed** (not PSO state) | — |
| `0x16` | `StencilMask` | `DepthStencilState.StencilReadMask` (byte, raw) | `+0x200` |
| `0x17` | `StencilWriteMask` | `DepthStencilState.StencilWriteMask` (byte, raw) | `+0x201` |
| `0x18` | `CCWStencilFail` | `BackFace.StencilFailOp` | `+0x214` |
| `0x19` | `CCWStencilZFail` | `BackFace.StencilDepthFailOp` | `+0x218` |
| `0x1a` | `CCWStencilPass` | `BackFace.StencilPassOp` | `+0x21c` |
| `0x1b` | `CCWStencilFunc` | `BackFace.StencilFunc` | `+0x220` |
| `0x1c` | `MultiSampleAntiAlias` | `RasterizerState.MultisampleEnable` | `+0x1e0` |
| `0x1d` | `MultiSampleMask` | **not consumed** (`SampleMask` stays `0xffffffff`) | — |
| `0x1e` | `ScissorTestEnable` | **not consumed** (scissor is not PSO state) | — |
| `0x1f` | `SlopeScaledDepthBias` | `RasterizerState.SlopeScaledDepthBias` (float, raw) | `+0x1d8` |
| `0x20` | `DepthBias` | `RasterizerState.DepthBias` (int, raw) | `+0x1d0` |
| `0x21` | `ColorWriteEnable` | `RenderTarget[i].RenderTargetWriteMask` (byte, raw) | `+0xa4+i*0x28` |
| `0x22` | `Filter` | sampler state (not PSO) | — |
| `0x23` | `Address` | sampler state | — |
| `0x24` `0x25` `0x26` | `AddressU` `AddressV` `AddressW` | sampler state | — |
| `0x27` | `MaxAnisotropy` | sampler state | — |
| `0x28` | `ComparisonFunc` | sampler state | — |
| `0x29` | `MipLODBias` | sampler state | — |
| `0x2a` `0x2b` | `MinLOD` `MaxLOD` | sampler state | — |
| `0x2c` | `BorderColor` | sampler state | — |

Fields marked *raw* are stored **without** the remap (`SlopeScaledDepthBias`, `DepthBias`,
`StencilReadMask`, `StencilWriteMask`, `RenderTargetWriteMask`) — confirming the remap applies only to
enumerations.

Note the D3D9 lineage: `ZEnable`, `ZWriteEnable`, `AlphaBlendEnable`, `ScissorTestEnable`,
`MultiSampleAntiAlias` are D3D9 state names carried over into the D3D12 backend.

### 6.2 Value enums (index → name → D3D12 value)

**Boolean** (keys `0x01 0x03 0x06 0x07 0x08 0x0f 0x1c 0x1e`)

| idx | name | remapped |
|---:|---|---:|
| 0 | `FALSE` | 0 |
| 1 | `TRUE` | 1 |

**Comparison function** (`ZFunc`, `StencilFunc`, `CCWStencilFunc`, `ComparisonFunc`)

| idx | name | D3D12 | `D3D12_COMPARISON_FUNC` |
|---:|---|---:|---|
| 2 | `NEVER` | 1 | `NEVER` |
| 3 | `LESS` | 2 | `LESS` |
| 4 | `EQUAL` | 3 | `EQUAL` |
| 5 | `LESS_EQUAL` | 4 | `LESS_EQUAL` |
| 6 | `GREATER` | 5 | `GREATER` |
| 7 | `NOT_EQUAL` | 6 | `NOT_EQUAL` |
| 8 | `GREATER_EQUAL` | 7 | `GREATER_EQUAL` |
| 9 | `ALWAYS` | 8 | `ALWAYS` |

**Blend op** (`BlendOp`, `BlendOpAlpha`)

| idx | name | D3D12 | `D3D12_BLEND_OP` |
|---:|---|---:|---|
| 10 | `ADD` | 1 | `ADD` |
| 11 | `SUBTRACT` | 2 | `SUBTRACT` |
| 12 | `REV_SUBTRACT` | 3 | `REV_SUBTRACT` |
| 13 | `MIN` | 4 | `MIN` |
| 14 | `MAX` | 5 | `MAX` |

**Blend factor** (`SrcBlend`, `DstBlend`, `SrcBlendAlpha`, `DstBlendAlpha`)

| idx | name | D3D12 | `D3D12_BLEND` |
|---:|---|---:|---|
| 15 | `ZERO` | 1 | `ZERO` |
| 16 | `ONE` | 2 | `ONE` |
| 17 | `SRC_COLOR` | 3 | `SRC_COLOR` |
| 18 | `INV_SRC_COLOR` | 4 | `INV_SRC_COLOR` |
| 19 | `SRC_ALPHA` | 5 | `SRC_ALPHA` |
| 20 | `INV_SRC_ALPHA` | 6 | `INV_SRC_ALPHA` |
| 21 | `DST_ALPHA` | 7 | `DEST_ALPHA` |
| 22 | `INV_DST_ALPHA` | 8 | `INV_DEST_ALPHA` |
| 23 | `DST_COLOR` | 9 | `DEST_COLOR` |
| 24 | `INV_DST_COLOR` | 10 | `INV_DEST_COLOR` |
| 25 | `SRC_ALPHA_SATURATE` | 11 | `SRC_ALPHA_SAT` |
| 26 | `SRC1_COLOR` | 16 | `SRC1_COLOR` |
| 27 | `INV_SRC1_COLOR` | 17 | `INV_SRC1_COLOR` |
| 28 | `SRC1_ALPHA` | 18 | `SRC1_ALPHA` |
| 29 | `INV_SRC1_ALPHA` | 19 | `INV_SRC1_ALPHA` |

(`BLEND_FACTOR` / `INV_BLEND_FACTOR` are **absent** from the engine enum.)

**Cull mode** (`CullMode`)

| idx | name | D3D12 | `D3D12_CULL_MODE` |
|---:|---|---:|---|
| 30 | `CW` | 2 | `FRONT` |
| 31 | `CCW` | 3 | `BACK` |
| 32 | `NONE` | 1 | `NONE` |

**Stencil op** (`StencilFail/ZFail/Pass`, `CCWStencilFail/ZFail/Pass`)

| idx | name | D3D12 | `D3D12_STENCIL_OP` |
|---:|---|---:|---|
| 33 | `KEEP` | 1 | `KEEP` |
| 34 | `REPLACE` | 3 | `REPLACE` |
| 35 | `INCR` | 7 | `INCR` |
| 36 | `DECR` | 8 | `DECR` |
| 37 | `INVERT` | 6 | `INVERT` |

(`INCR_SAT` / `DECR_SAT` are **absent**.)

**Fill mode** (`FillMode`)

| idx | name | D3D12 | `D3D12_FILL_MODE` |
|---:|---|---:|---|
| 38 | `SOLID` | 3 | `SOLID` |
| 39 | `WIREFRAME` | 2 | `WIREFRAME` |

**Texture address** (`Address`, `AddressU/V/W`)

| idx | name | D3D12 | `D3D12_TEXTURE_ADDRESS_MODE` |
|---:|---|---:|---|
| 40 | `WRAP` | 1 | `WRAP` |
| 41 | `CLAMP` | 3 | `CLAMP` |
| 42 | `MIRROR` | 2 | `MIRROR` |
| 43 | `BORDER` | 4 | `BORDER` |

**Filter** (`Filter`)

| idx | name | D3D12 | `D3D12_FILTER` |
|---:|---|---:|---|
| 44 | `POINT` | 0 | `MIN_MAG_MIP_POINT` |
| 45 | `LINEAR` | 21 (`0x15`) | `MIN_MAG_MIP_LINEAR` |
| 46 | `ANISOTROPIC` | 85 (`0x55`) | `ANISOTROPIC` |

**Border colour** (separate map at `this+0xc0`)

| idx | name |
|---:|---|
| 0 | `TRANSPARENT_BLACK` |
| 1 | `OPAQUE_BLACK` |
| 2 | `OPAQUE_WHITE` |

### 6.3 Engine defaults (`DAT_145f248a0 … 0x145f24924`)

| Key | Default (enum name) | D3D12 |
|---|---|---|
| `ZEnable` | `TRUE` | `DepthEnable = TRUE` |
| `ZFunc` | `LESS` | `LESS` |
| `ZWriteEnable` | `TRUE` | `DepthWriteMask = ALL` |
| `FillMode` | `SOLID` | `SOLID` |
| `CullMode` | `CCW` | `BACK` |
| `AlphaBlendEnable` | `FALSE` | `BlendEnable = FALSE` |
| `IndependentBlendEnable` | `FALSE` | `FALSE` |
| `AlphaToCoverageEnable` | `FALSE` | `FALSE` |
| `SrcBlend` | `ONE` | `ONE` |
| `DstBlend` | `ZERO` | `ZERO` |
| `BlendOp` | `ADD` | `ADD` |
| `SrcBlendAlpha` | `ONE` | `ONE` |
| `DstBlendAlpha` | `ZERO` | `ZERO` |
| `BlendOpAlpha` | `ADD` | `ADD` |
| `StencilEnable` | `FALSE` | `FALSE` |
| `StencilFail/ZFail/Pass`, `CCW*` | `KEEP` | `KEEP` |
| `StencilFunc`, `CCWStencilFunc` | `ALWAYS` | `ALWAYS` |
| `StencilMask` / `StencilWriteMask` | `0xff` / `0xff` | `0xff` |
| `MultiSampleAntiAlias` | `TRUE` | `MultisampleEnable = TRUE` |
| `SlopeScaledDepthBias` / `DepthBias` | `0` / `0` | `0` |
| `ColorWriteEnable` | `0x0f` | `RGBA` |

All defaults are then overridden by the pass's 12-byte key/value records.

---

## 7. The PSO descriptor is a literal `D3D12_GRAPHICS_PIPELINE_STATE_DESC`

`SetupRenderState` and `SetupRenderTargetFormats` both fill the *same* struct, and `0x141d51900`
copies **0x290 bytes** of it into a local `auStack_2b8[82]` (82 × 8 = 0x290). Every field offset matches
the Win32 x64 layout exactly:

| Offset | Field | Written by |
|---:|---|---|
| `+0x000` | `ID3D12RootSignature* pRootSignature` | caller (`lVar7+0x50`) |
| `+0x008` | `D3D12_SHADER_BYTECODE VS` | caller (`pass+0x2f8`) |
| `+0x018` | `D3D12_SHADER_BYTECODE PS` | caller (`pass+0x300`) |
| `+0x028` | `D3D12_SHADER_BYTECODE DS` | caller (`pass+0x308`) |
| `+0x038` | `D3D12_SHADER_BYTECODE HS` | caller (`pass+0x310`) |
| `+0x048` | `D3D12_SHADER_BYTECODE GS` | caller (`pass+0x318`) |
| `+0x058` | `D3D12_STREAM_OUTPUT_DESC` | zeroed |
| `+0x078` | `D3D12_BLEND_DESC` (0x148 bytes) | `SetupRenderState` keys `0x06…0x0e`, `0x21` |
| `+0x1c0` | `UINT SampleMask` = `0xffffffff` | `SetupRenderState` |
| `+0x1c4` | `D3D12_RASTERIZER_DESC` (0x2c bytes) | `SetupRenderState` keys `0x04 0x05 0x1c 0x1f 0x20` |
| `+0x1f0` | `D3D12_DEPTH_STENCIL_DESC` (0x34 bytes) | `SetupRenderState` keys `0x01 0x02 0x03 0x0f 0x11…0x1b` |
| `+0x228` | `D3D12_INPUT_LAYOUT_DESC` | `BuildInputLayout` `0x141d4d050` |
| `+0x238` | `IBStripCutValue` | zeroed |
| `+0x23c` | `PrimitiveTopologyType` | zeroed |
| `+0x240` | `UINT NumRenderTargets` | `SetupRenderTargetFormats` |
| `+0x244` | `DXGI_FORMAT RTVFormats[8]` | `SetupRenderTargetFormats` |
| `+0x264` | `DXGI_FORMAT DSVFormat` | `SetupRenderTargetFormats` |
| `+0x268` | `D3D12_SAMPLE_DESC` (`Count`, `Quality`) | `SetupRenderTargetFormats` |
| `+0x270` | `UINT NodeMask` | zeroed |
| `+0x278` | `D3D12_CACHED_PIPELINE_STATE` | zeroed |
| `+0x288` | `D3D12_PIPELINE_STATE_FLAGS` | zeroed |

Three independent anchors make this unambiguous:

1. `BlendState` at `+0x78` = `AlphaToCoverageEnable`(`+0`), `IndependentBlendEnable`(`+4`),
   `RenderTarget[8]` at `+8` with stride **0x28** — and `0x78 + 0x148 = 0x1c0`, exactly where the code
   stops writing the blend block and writes `SampleMask = 0xffffffff`.
2. `RasterizerState` at `+0x1c4` reproduces the exact `D3D12_RASTERIZER_DESC` order:
   `FillMode`(0) `CullMode`(4) `FrontCounterClockwise`(8) `DepthBias`(0xc) `DepthBiasClamp`(0x10)
   `SlopeScaledDepthBias`(0x14) `DepthClipEnable`(0x18) `MultisampleEnable`(0x1c)
   `AntialiasedLineEnable`(0x20) — the code writes `0` to `+0x1cc` (FrontCCW), `1` to `+0x1dc`
   (DepthClipEnable), `0` to `+0x1e4` (AntialiasedLineEnable).
3. `DepthStencilState` at `+0x1f0` reproduces the exact `D3D12_DEPTH_STENCIL_DESC` order including the
   `FrontFace`/`BackFace` `D3D12_DEPTH_STENCILOP_DESC` pairs at `+0x14` and `+0x24`.

### `CreateGraphicsPipelineStateObject` `0x141d4ba70`

```
if (pass->0x2f8 || pass->0x300 || pass->0x310) {          // any shader present
    memset(desc, 0, 0x1e4);
    hash = FNV-1a-32 over every shader bytecode (basis 0x811c9dc5, prime 0x1000193);
    desc.DSVFormat = (&DAT_1451f4060)[*(int*)(subObj + 0x48)];   // fallback depth format
    if (!SetupRenderTargetFormats(&DAT_1451f4060, desc, targetSpec)) return 0;
    SetupRenderState(pass, desc, stateRecords);
    BuildInputLayout(pass, &inputElements);
    if (!BuildInputLayout(...)) { log("…EffectFilePass12.cpp", 0x180, __func__); return 0; }
    return PsoCache_GetOrCreate(device, desc, rootSignature, hash,
                                pass->0x10 + 0x10, pass + 0x18, flag);
}
return 0;
```

The log literals pin the source location:
`"D:\Projects\Anno7\Source\Components\RenderEngine\DirectX12\EffectFile\EffectFilePass12.cpp"`,
`"rd3d::CEffectFilePass12::CreateGraphicsPipelineStateObject"`, line `0x180`.

### PSO cache `0x141d51900`

`GetOrCreate(device, desc, rootSignature, hash, …)`:

1. copies the whole 0x290-byte desc into a local,
2. `key = FUN_141d53ea0(desc.CachedPSO-ish field, desc)` — a content hash of the desc,
3. `std::map` (red-black tree, colour byte at node `+0x19`) lookup at `manager+0x18`,
4. on hit: `node[10]++` (refcount) and return,
5. on miss: `new(0x58)` node, store key, copy the root-signature/name strings, and either
   `FUN_141d65d70(new(0x2a8), node, key, desc)` (lazy) or `FUN_141d534c0(manager, desc, key)`
   (immediate `ID3D12Device::CreateGraphicsPipelineState`), then insert into the map and the
   `manager+0x28` list.

**PSO identity is the full descriptor content**, not the pass pointer — two passes with identical
state, formats, shaders and root signature share one PSO.

### `SetupRenderTargetFormats` `0x141d4c010` — RT and depth format selection

`targetSpec[0]` selects the mode:

| `targetSpec[0]` | Mode | RTV formats | DSV format |
|---:|---|---|---|
| `2` | **explicit list** | `targetSpec[1…8]` are `EFormat` indices (0 = unused), packed left | `targetSpec[9]` |
| `1` | **named render-target object** | `targetSpec[1]` indexes `DAT_1462bc750 + 0x2a0`; each sub-target's `+0x38` format is collected (up to 8) | object's `+0x3c` |
| `0` | **currently bound target** | RT0 format from `DAT_1462bc5e0 + 0x10` | `DAT_1462bc5e0 + 0x14` |
| other | — | returns `false` | — |

Every `EFormat` index is translated through `(&DAT_1451f5920)[idx]` (`EFormat → DXGI_FORMAT`).

**MSAA:** `SampleDesc.Count` is initialised to `1` and `Quality` to `0` — i.e. **no MSAA by default**.
It is overridden only when a referenced sub-target reports `*(int*)(subTarget + 0x34) == 6`, in which
case `SampleDesc` is replaced by the global setting `DAT_1462bc600 + 0x318` (count) and `+0x31c`
(quality). So MSAA is driven by the *target object*, not by the pass.

`DebugCheckRenderTargetFormat` `0x141d4d2a0` re-runs `SetupRenderTargetFormats` into a scratch desc and
compares each `RTVFormats[i]`/`DSVFormat` against the formats actually bound on the command list,
logging `"Wrong render target type mixture! Expected TTT_DYNAMIC type!"` and
`"Too many RT formats specified!"` on mismatch.

### `BuildInputLayout` `0x141d4d050`

Builds a `std::vector<D3D12_INPUT_ELEMENT_DESC>` (0x20 bytes per element) from
`FUN_141db6a70`'s 0x24-byte vertex-attribute records:

| D3D12 field | Source |
|---|---|
| `SemanticName` | `(&PTR_s_SV_POSITION_1451fd4a0)[attr[-2]]` — semantic-name string table (`"SV_POSITION"`, …) |
| `SemanticIndex` | `attr[4]` |
| `Format` | `(&DAT_1451f4f30)[attr[-1]]` — `EFormat → DXGI_FORMAT` (19 entries) |
| `InputSlot` | `attr[5]` |
| `AlignedByteOffset` | `attr[1]` |
| `InputSlotClass` | `(&DAT_1451f4038)[attr[-3]]` — per-instance flag source |
| `InstanceDataStepRate` | `(attr[-3] != 0)` |

---

## 8. Barrier discipline — the answer

**Transitions are neither `ResourceBarrier` calls nor `OMSetRenderTargets`-implicit *in the pass state
binder*.** The binder issues no transition at all; it delegates to the resource wrapper's virtual
`Bind` (`resource->vtable[0x50]`), which owns the resource's state.

Evidence, in order of strength:

1. **The four `0x141cdd*` functions contain no D3D12 call.** `0x141cdd150` and `0x141cdd310` touch only
   TLS fields `ctx+0x128/+0x130/+0x168`; `0x141cdd200` is a single store; `0x141cdd240`'s only external
   effect is `elem->vtable[0x28](…)`. This directly refutes the earlier claim that
   "the actual `ResourceBarrier` call is inside `0x141cdd…`".
2. **`0x141edfa10` (the bind loop) never touches the command list.** Its D3D12-visible work is
   `resource->vtable[0x50]` on the source and destination resources, then `device->vtable[0xb0]`.
3. **`0x141ee0090` (bind one record) resolves the resource and dispatches `device->vtable[0xb0]`.**
   No barrier struct is built anywhere on the stack.
4. **`SetupRenderState` / `SetupRenderTargetFormats` write only into the PSO descriptor.** The desc is
   copied verbatim (0x290 bytes) by `0x141d51900` and hashed — it never reaches a command list as state.
5. The device layer independently confirms this (`RD3D-DEVICE12.md` §716-718: no
   `ID3D12GraphicsCommandList::ResourceBarrier` / vtable `+0xd0` call in any of the 97 device functions).

What the `pass+0x30d8/+0x30e0/+0x30e4` triple actually is: a **redundant-bind cache** (§5). Its purpose
is to skip re-opening the same descriptor set when consecutive IO records resolve to the same
`(texture, state, subresource)`. It is not a barrier tracker and carries no `D3D12_RESOURCE_STATES`.

Also note `MultiSampleAntiAlias` maps to `RasterizerState.MultisampleEnable` and *not* to
`SampleDesc.Count` — MSAA sample count comes exclusively from the target object (§7).

→ **NOT FOUND / out of scope:** the body of `resource->vtable[0x50]` and `device->vtable[0xb0]`.
Those live in the resource/`CDevice3D12` classes, which this dossier is not permitted to decompile.

---

## 9. Per-function faithful summaries

### `0x141c389b0` — `RegisterPasses`
72 × `FUN_141c3d9f0(this, passId, subId, callback, name)`. The names are the actual render-pass names,
e.g. `"Terrain (Z Pre-Pass)"` (`0xb,1`), `"SDSM Screen-Space Analysis"` (`0xd,0x18`),
`"Water FFT simulation"` (`0x12,8`), `"Model SSR"` (`0xa,0`), `"Copy Default"`, `"Bind ReadOnly Depth"`,
`"Unbind ReadOnly Depth"`, `"Copy Depth After Transparent"`, `"Copy SSR Source Targets"`, `"ImGui"`,
`"Post-GUI Post Effects"`. Shadow cascades are registered in a loop for `passId = 4…7`.

### `0x141c398e0` — `DefineAllRenderPassIO`
149 `DefineRenderPassIO(passId, spec, a, b, c, name)` calls. Representative set:

```
(0xb, …, 0, 0x15, 1, "modelMatrices")
(0xb, …, 0, 0x15, 1, "clothSimVertexSB")
(0xb, …, 3, 4,    0, "defaultDepth")
(0xb, …, 3, 4,    0, "defaultNormals")
(0xd, …, 0, 0x15, 0, "defaultDepth")
(0xd, …, 0, 0x15, 2, "depthAfterTransparent")
(0xd, …, 4, 5,    0, "shadowInfoTemp")
(0xd, …, 3, 5,    0, "shadowInfo")
(0xa, …, 0, 0x15, 2, "ssrBlurLastFrame")
(0xa, …, 3, 4,    0, "ssrMain")
(0xa, …, 3, 4,    4, "ssrBlurCurFrame")
(0x12,…, 2, 8,    6, "fftH0")
(0x12,…, 2, 5,    6, "fftHt")
(0x12,…, 3, 5,    0, "fftLargeWaveDisplCompute")
(0x12,…, 3, 5,    4, "physWavesNext")
(0x12,…, 4, 5,    0, "ssaoViewDepth")
```

This table is the authoritative source for the `a`/`b`/`c` correlations in §3.

### `0x141c3db80` — `DefineRenderPassIO`
See §2. Appends one record; suppresses duplicates on `(spec[0], spec[2], spec[3])`; grows the vector
through `FUN_140c29410` when full.

### `0x141ce2c30` — state/sampler name table builder
Registers 44 state-key names into `this+0xa0` (`"ZEnable"` = 1 … `"BorderColor"` = 0x2c) and 47
value names into `this+0xb0` (`"FALSE"` = 0 … `"ANISOTROPIC"` = 0x2e), plus 3 border-colour names into
`this+0xc0`. The assigned integers are the subscripts into `DAT_1451f39a0`. See §6.

### `0x141d4ba70` / `0x141d4c010` / `0x141d4c330` / `0x141d4d050` / `0x141d4d2a0` / `0x141d51900`
See §7.

### `0x141edfa10` — per-pass IO bind loop
Guarded by five `char` flags at `pass+0x10, +0x30, +0x98, +0x10a8, +0x30b8`. `param_2 ∈ {0,1,2,3}`
selects one of four IO-list vector pairs at `DAT_1462bc6a8 + {0x90/0xa8, 0xc0/0xd8, 0xf0/0x108,
0x120/0x138}`. For each `IORecord` it:

1. copies the 0x40-byte record onto the stack,
2. computes `state` and `sub` from `spec` bits,
3. checks the `pass+0x30d8/+0x30e0/+0x30e4` cache; on a miss unbinds, stores, opens the set and binds,
4. calls `0x141ee0090` to resolve and bind the resource,
5. at the end flushes the cursor and resets the cache to `(0, -1, -1)`.

### `0x141ee0090` — bind one `IORecord`
Picks the source/destination resource pair either from `record+0x10` (explicit) or from the default
slots `DAT_1462bc6a8 + {0x38/0x40}` or `{0x48/0x50}` selected by `record+0x0e`. Reads width/height as
`size / stride` from each resource (`+4` / `+0xc`). Calls `FUN_141ee03d0` (descriptor write), then
`resource->vtable[0x40]/[0x48]/[0x50]`, then `device->vtable[0xb0]` with the dimensions, the record's
`spec[2]` and `record+0x08`.

---

## 10. Answers to the six questions

1. **`0x141cdd150/200/240/310`** — IO-descriptor-set cursor: open / close / bind element / unbind
   element. None of them transitions a texture state, binds a render target, or sets a viewport or
   scissor. See §4.
2. **`pass+0x30d8/+0x30e0/+0x30e4`** — a single-entry redundant-bind cache `(texture, state,
   subresource)`, init `(0, -1, -1)`, flushed at pass end. `state`/`sub` are both 2-bit selectors
   derived from the `IORecord` spec bits; `state` selects which of the resource's IO-sets is opened.
   See §5.
3. **`IORecord a/b/c`** — `a` = binding kind `{0 buffer/raw, 2 texture RW, 3 texture write,
   4 texture write alt}`; `b` = `EFormat` index of the view `{4 D32F, 5 R8G8B8X8, 8 R8G8B8A8_SRGB,
   0x15 R32_UINT, 0x16 R16G16F}`; `c` = lifetime/role `{0 transient, 1 per-draw, 2 previous-frame,
   4 next-frame, 6 scratch}`. Consumer is `0x141edfa10`; definition sites in `0x141c398e0`. See §3.
4. **`SetupRenderState`** — fills `BlendState` (`+0x78`), `SampleMask` (`+0x1c0`),
   `RasterizerState` (`+0x1c4`) and `DepthStencilState` (`+0x1f0`) of a
   `D3D12_GRAPHICS_PIPELINE_STATE_DESC` from 12-byte `{key, value, rtIndex}` records, remapping every
   enum through `DAT_1451f39a0`. Full key and value tables in §6.
5. **`SetupRenderTargetFormats`** — 3 target modes (explicit list / named target object / currently
   bound target), `EFormat → DXGI_FORMAT` via `DAT_1451f5920`, `SampleDesc = {1, 0}` by default, MSAA
   only when a sub-target reports `+0x34 == 6`, in which case the global `DAT_1462bc600+0x318/+0x31c`
   pair is used. See §7.
6. **Barrier discipline** — none in this layer. Transitions are delegated to
   `resource->vtable[0x50]`; the device layer also contains no `ResourceBarrier`. See §8.

---

## 11. NOT FOUND

| Item | Status | What ruled it out |
|---|---|---|
| **Symbol names for `a` and `c`** | NOT FOUND | `a`/`c` are integer constants at the 149 declaration sites in `0x141c398e0` and in the `.fxo` schema reader (`0x141e30890`, out of scope). No name table for them exists — `0x141ce2c30` registers only *state keys* (`this+0xa0`) and *state values* (`this+0xb0`), never IO kinds. The §3 meanings are inferred from usage and the `a=0 ⟹ b=0x15` invariant. |
| **Exact semantics of `a == 2` vs `a == 3` vs `a == 4`** | PARTIAL | All three are texture views with real formats; distinguishing "read-write UAV" from "write-only target" from "alternate write slot" needs the resource class, which is out of scope. |
| **Meaning of `IORecord spec[0..3]` (`+0x00…+0x0c`)** | PARTIAL | `spec[0]` low byte is a boolean gate; `spec[3]` carries bits 8, 10, 11 used for `state`/`sub`; `spec[2]` is forwarded to `device->vtable[0xb0]`. The individual field names are not recoverable from these functions. |
| **Body of `resource->vtable[0x50]` / `device->vtable[0xb0]`** | NOT FOUND (out of scope) | These are the actual bind / barrier / copy entry points; they live in the resource and `CDevice3D12` classes, which this dossier must not decompile. |
| **Meaning of sub-target field `+0x34 == 6`** | NOT FOUND | Only used as an MSAA predicate in `SetupRenderTargetFormats`; the target object is the render-target manager's, out of scope. |
| **What `0x141cdd150`'s `set->vtable[0x18]` and the element's `+0x28`/`+0x30` actually do** | NOT FOUND (out of scope) | Dynamic dispatch on objects whose class is not identified here. |
| **`EFormat` names** | NOT DONE HERE (already solved) | Reused from `RD3D-SHADERS.md` §7 (48 values, 0…47) rather than re-derived. |
| **Per-value names of `MultiSampleMask` / `ScissorTestEnable` / `StencilRef` / `TwoSidedStencilMode`** | NOT APPLICABLE | These keys are registered but never consumed by `SetupRenderState`; they have no D3D12 destination in the PSO. |

---

## 12. Cross-references

* `RD3D-SHADERS.md` §7 — `EFormat` enum (48 values) and `DXGI_FORMAT` equivalents; §8 — the remap table.
* `RD3D-TARGETS.md` §8 — the earlier (partly superseded) barrier model; §9 — pass registry wiring.
* `RD3D-DEVICE12.md` §716-718 — device layer contains no `ResourceBarrier`.
* `RD3D-RENDERERS.md` — the 26 renderer bodies that call into the `0x141cdd*` cursor (60+ call sites).
