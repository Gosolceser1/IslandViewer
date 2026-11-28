# Where the predefined `RTT_*` render targets get their formats

Game: 1800        Topic: reference
Status: current
Last verified: 2026-11-03 (mtime)
Supersedes: -        Superseded by: -

Project: `ghproj_rttdefs` / `Anno1800.exe` (read-only). All addresses are image-base-relative
(`0x140000000`). Raw decompilations: `RD3D-RTT-DEFINITIONS-DECOMPILED.txt`.

**Short answer:** there is **no static descriptor table** for the 29 `RTT_*` slots. The slots are
filled at runtime by a registration API, `ITextureManager::CreatePredefined` (`0x141ebe620`), which
is called from **10 distinct engine init functions** with a literal `RTT_*` index and a literal
per-slice descriptor built on the stack. The formats are therefore **immediates in code**, not data.
Five of the 29 slots are never registered at all.

---

## 1. The container: `DAT_1462bc750` is a pointer, not a struct

`0x141d4c010` (SetupRenderTargetFormats) does not use `DAT_1462bc750` as an object base. The
instruction at `0x141d4c174` is:

```
141d4c174: MOV R15, qword ptr [0x1462bc750]
141d4c185: MOV R14, qword ptr [R15 + 0x388]
```

so `DAT_1462bc750` is an **8-byte global pointer** living in the writable `.rdata`
(`0x145e55000..0x1464d3fff`, `R=1 W=1 X=0`) and is **0 in the file** — the whole
`0x1462bc000..0x1462bcfff` window is zero on disk. It is assigned at runtime.

| global | meaning | assigned at |
|---|---|---|
| `DAT_1462bc750` | `ITextureManager*` — the single live texture/render-target manager | `0x141ebb482` (`FUN_141ebaf30` ctor tail: `DAT_1462bc750 = param_1`) |
| `DAT_1462bc5e0` | backbuffer description object (colour EFormat `+0x10`, depth EFormat `+0x14`, sizes at `+0x24/+0x2c`) | ctor of `FUN_141d1fcd0` family; cleared in `FUN_141d1fcd0` |
| `DAT_1462bc600` | 0x330-byte device/swapchain config (`SampleDesc` at `+0x318/+0x31c`) | `FUN_141d37730` (`DAT_1462bc600 = puVar3`) |

### The class

`FUN_141ebaf30` is the **base constructor**. It writes

```c
FUN_14004f460(param_1 + 2, "CTextureManager", 0xf);        // +0x10 : std::string name
...
FUN_1443f16a0(uVar2, 0x21, "ITextureManager::m_pPredefinedCS");   // +0x388 : CS wrapper
...
FUN_1443d8b60(param_1 + 0x54, 0, 0xe8);   // 0x141ebb482 : memset(&m_predefined[0], 0, 29*8)
```

* `param_1 + 0x54` in `undefined8*` units = **byte offset `+0x2a0`**, length `0xe8` = 232 = **29 × 8**.
  That is exactly the array `SetupRenderTargetFormats` indexes.
* `+0x388` = `ITextureManager::m_pPredefinedCS`, the critical section that guards the array.
* Base vtable written by the base ctor: `0x145207908`; the derived ctors immediately overwrite
  `+0x00` / `+0x08` with `0x1451f3300` (D3D11 flavour) or `0x1451f4ca8` (D3D12 flavour).
* Base destructor: `FUN_141ebb4f0` (`0x141ebb4f0`) — sets `DAT_1462bc750 = 0`; it does **not** free
  `m_predefined` (the entries are owned by the manager's texture list at `+0x230/+0x238`).

### Creation path of the manager object

```
FUN_141d378e0(param_1, 3, ...)      // subsystem factory A, case 3  (0x540 bytes)
FUN_141d1d0b0(param_1, 3)           // subsystem factory B, case 3  (0x4d0 bytes)
    puVar = FUN_1443d5968(0x4d0|0x540);   // operator new
    FUN_141ebaf30(puVar);                 // base ctor  -> DAT_1462bc750 = puVar
    *puVar = &PTR_FUN_1451f4ca8;          // D3D12 CTextureManager vtable  (factory B)
    *puVar = &PTR_FUN_1451f3300;          // D3D11 CTextureManager vtable  (factory A)
```

`FUN_141d37730` constructs the neighbouring 0x330-byte object (`DAT_1462bc600`).

---

## 2. The writer: `ITextureManager::CreatePredefined` @ `0x141ebe620`

`FUN_141ebe620` is virtual — slot `0xb8` of both derived vtables
(`0x1451f4ca8+0xb8 = 0x1451f4d60`, `0x1451f3300+0xb8 = 0x1451f33b8`).

```c
longlong *CreatePredefined(this, void** slices /*+0*/, void* extra /*+8*/, int rttIndex)
{
  tex = (*this->vtbl[0xb0])();                 // create the ITexture object
  if (!tex->Init(slices, extra)) { release; return 0; }   // vtbl[0x18]
  push tex into this->[0x46] vector (this+0x230 / this+0x238);
  if (rttIndex < 0x1c && tex != 0) {                       // < 28 !
      lock(this->[0x71]);                                  // m_pPredefinedCS (+0x388)
      this[0x54 + rttIndex] = tex;                         // *** m_predefined[rttIndex] = tex ***
      notify(*(DAT_1462bc728 + 200));
      unlock(this->[0x71]);
  }
  return tex;
}
```

* `0x54 + rttIndex` in `longlong*` units = **`0x2a0 + rttIndex*8`** — the array from the task.
* The bound is `0x1c` = 28, so **slot 28 (`RTT_UNKNOWN`) can never be filled**.
* The counterpart remover is `FUN_141ebe730` (`ITextureManager::RemovePredefined`): it scans
  `i = 0 .. 0x1c` for `m_predefined[i] == tex`, zeroes the slot, removes it from the
  `+0x230/+0x238` vector and releases it.
* Reader: `0x141d4c010` `CEffectFilePass12::SetupRenderTargetFormats`, `Type == 1` branch
  (`0x141d4c174..0x141d4c205`). If the slot is 0 the setup **fails** (`return 0`), i.e. a pass that
  declares a `Predefined = "RTT_x"` for an unregistered index silently fails to build its PSO.

Because `CreatePredefined` is tiny, the compiler **inlined** it at several init sites; those appear
as a bare `manager[0x54+i] = tex;` under the same `m_pPredefinedCS` lock. Both forms are listed in
§4.

---

## 3. The per-slice descriptor layout

Every creation site builds one descriptor **per MRT slice** on the stack and passes a
`void* slices[8]` array (NULL-terminated) to `CreatePredefined`. Layout, recovered from the
store patterns (offsets verified against the variable addresses in the decompiler output):

| off | type | meaning | evidence |
|---:|---|---|---|
| `+0x00` | `std::string` (0x20) | debug name, e.g. `"RT_DEFAULT"` | `FUN_14004f460(&slice, "RT_DEFAULT", 10)` |
| `+0x20` | `u32` | width (0 = take from backbuffer) | `uStack_2f8 = 0x20000000200` → 512×512 |
| `+0x24` | `u32` | height | idem |
| `+0x28` | `u32` | always `1` at every site | — |
| `+0x2c` | `u32` | `1` normally, **`6` for the sky cubemap** | `uStack_dc = 6` in `FUN_141eae440` |
| `+0x30` | `u32` | `1` normally, **`3` for the sky cubemap** | `uStack_d8 = 3` in `FUN_141eae440` |
| `+0x34` | `u32` | **kind**: `2` = plain 2D, `5` = cube, **`6` = MSAA** | `SetupRenderTargetFormats`: `*(int*)(d+0x34)==6 ⇒ bVar5` |
| `+0x38` | `u32` | **colour EFormat** (0..45) | `if (*(int*)(slice+0x38) != 0) stack[n++] = *(int*)(slice+0x38);` in `0x141d4c010` |
| `+0x3c` | `u32` | **depth EFormat** (0..45; `0` = none) | `iVar2 = *(int*)(desc+0x3c);` in `0x141d4c010` |
| `+0x40` | `u32` | flags (`0x50`, `0x51`, `0xd1`, `0x300`, `8`, …) | — |
| `+0x44` | `f32` | `1.0` default | `0x3f800000` |
| `+0x48` | `f32` | `1.0` default | `0x3f800000` |
| `+0x4c`..`+0x5c` | 4 × `u32` | defaults from `.rdata 0x14550f350`; for the backbuffer-sized targets overwritten from `DAT_1462bc5e0+0x24/+0x2c` | — |
| `+0x60` | `u32` | `0` at every site | — |

The MSAA flag therefore is **not** a per-target boolean: the site computes
`kind = 2; if (msaaEnabled) kind = 6;` where `msaaEnabled` is
`(**(code**)(*DAT_1462bc5e0 + 200))()` — the backbuffer MSAA query.

### Format tables (length settled)

* `0x1451f5920` — **EFormat → DXGI_FORMAT**, `u32[46]` (indices `0..45`).
  `[0]=0, [1]=0x37(D16), [2]=0x2d(D24S8), [3]=0x14(D32FS8), [4]=0x28(D32F), …,
  [44]=0x63(BC7_SRGB), [45]=0` and `0x1451f59d8..0x1451f59df` is zero padding.
  A different table starts at `0x1451f59e0`. **The earlier `u32[48]` reading in `RD3D-SHADERS.md §7`
  is wrong**: its rows 46/47 (`RTT_BACKBUFFER`, `RTT_DEFAULT`) are literally the first two entries
  of the `RTT_*` name table.
* `0x145f04a70` — EFormat → name, `char*[46]` (`0x145f04a70 + 46*8 = 0x145f04be0`).
* `0x145f04be0` — `RTT_*` name, `char*[29]` (ends `0x145f04cc8`).

`AsciiFind "RT_SHADOW" / "RT_REFLECTION"` etc. confirms the debug names used at the creation sites
are **not** the `RTT_*` strings — they are the resource names (`RT_DEFAULT`, `RT_NORMALS`,
`SSR_MainColor`, …). That is why the `RTT_*` literals have no code references: the mapping
`RTT_* → index` is a compile-time enum, and the array is indexed numerically.

---

## 4. Registration sites (index ← creating function ← resource name)

`P` = called through `FUN_141ebe620`; `I` = `CreatePredefined` inlined as `mgr[0x54+i] = tex`.

| idx | `RTT_*` | site | mode | resource name(s) built there |
|---:|---|---|---|---|
| 0 | `RTT_BACKBUFFER` | — | special-cased | `SetupRenderTargetFormats` never looks it up; `param_3[1]==0` branch reads `DAT_1462bc5e0+0x10` / `+0x14` |
| 1 | `RTT_DEFAULT` | `0x141e86360` | I (`plVar13[0x55]`) | `RT_DEFAULT_DEPTH` |
| 2 | `RTT_DEFAULT_WITHOUT_DEPTH` | `0x141e86360` | P | `RT_DEFAULT` |
| 3 | `RTT_NORMALS` | `0x141e86360` | I (`plVar13[0x57]`) | `RT_NORMALS` |
| 4 | `RTT_SHADOW` | `0x141ea05d0` | I (`plVar2[0x58]`) | `RT_SHADOW_DEPTH` |
| 5 | `RTT_REFLECTION` | `0x141ec3b70` | I (`plVar11[0x59]`) | `RT_REFLECTION_MAP_COLOR` |
| 6 | `RTT_SSR` | `0x141e4b9e0` | I (`plVar8[0x5a]`) | `SSR_MainColor` + `SSR_MainGloss` + `SSR_MainDepth` (3 MRT slices) |
| 7 | `RTT_OVERDRAW` | **none** | — | NOT FOUND |
| 8 | `RTT_DEFAULT_DEPTH_COPY` | `0x141e86360` | I (`plVar13[0x5c]`) | `RT_DEFAULT_DEPTH_COPY` |
| 9 | `RTT_POST_INTERMEDIATE` | `0x141e86360` | P (`uVar10=9`) | `RT_INTERMEDIATE_0` |
| 10 | `RTT_SSR_BLUR` | `0x141e4b9e0` | P | `SSR_Blur0` |
| 11 | `RTT_SKY_CUBEMAP` | `0x141eae440` | P | `RT_SKY_CUBEMAP` |
| 12 | `RTT_PHYSICAL_WAVES_COLOR_0` | `0x141ec4440` | P | `RT_PHYSICAL_WAVES_0` |
| 13 | `RTT_PHYSICAL_WAVES_COLOR_1` | `0x141ec4440` | P | `RT_PHYSICAL_WAVES_1` |
| 14 | `RTT_WATER_REFLECTION` | `0x141ec3b70` | P | `RT_REFLECTION_MAP_COLOR` (second instance) |
| 15 | `RTT_WATER_PARTICLES` | `0x141ec3b70` | P | `RT_WATER_PARTICLES_MAP_0_*` / `_1_*` (6 slices) |
| 16 | `RTT_FOAM_PARTICLES` | **none** | — | NOT FOUND |
| 17 | `RTT_TERRAIN_BAKE` | `0x141de8af0` | P | `TerrainBakingDiff0` + `TerrainBakingHeight0` + `TerrainBakingGloss0` + `TerrainBakingNormal0` |
| 18 | `RTT_TERRAIN_GRIT_BAKE` | `0x141de8af0` | P | `TerrainBakingDiff1` + `TerrainBakingHeight1` + `TerrainBakingGloss1` |
| 19 | `RTT_TERRAIN_BAKE_COMPRESS` | `0x141de8af0` | P | `TerrainBakingCompress` |
| 20 | `RTT_PROP_VISIBILITY_MAP_BLURRED` | `0x141e93760` | P | `RT_PROP_VISIBILITY_MAP_BLURRED` |
| 21 | `RTT_PROP_DENSITY_MAP` | `0x141e8ee40` | P (`0x15`) | (density map, name in `FUN_141e8ee40`) |
| 22 | `RTT_PROP_DENSITY_MAP_BLURRED` | `0x141e8ee40` | P (`0x16`) | idem |
| 23 | `RTT_SCATTERING_VOLUMES` | `0x141d8a4d0` | P (`0x17`) | `RT_SCATTERING_VOLUME` |
| 24 | `RTT_SCATTERING_VOLUMES_DEPTH` | `0x141d8a4d0` | P (`0x18`) | `RT_DOWNSAMPLED_DEPTH` |
| 25 | `RTT_UNDERWATER_BUILDER` | **none** | — | NOT FOUND |
| 26 | `RTT_EQUIRECTANGULAR_COLOR` | **none** | — | NOT FOUND |
| 27 | `RTT_GI_SAMPLE` | **none** | — | NOT FOUND |
| 28 | `RTT_UNKNOWN` | — | rejected | `CreatePredefined` requires `index < 0x1c`; `0x141d8a4d0` tries `0x1c` and it is silently dropped |

---

## 5. The table (formats actually set in code)

`EFormat` names/DXGI from the 46-entry tables (§3). "size" = the `+0x20/+0x24` literal, `0` = taken
from the backbuffer. `kind` = the `+0x34` value (`2` plain, `6` MSAA, `5` cube).

| idx | name | colour (EFormat → DXGI) | depth (EFormat → DXGI) | size | kind/MSAA |
|---:|---|---|---|---|---|
| 1 | `RTT_DEFAULT` | `8 R8G8B8A8_SRGB → 29`; **HDR: `27 R16G16B16A16F → 10`** | `3 D32FS8 → 20` | 0 (backbuffer) | 2 / 6 by backbuffer MSAA |
| 2 | `RTT_DEFAULT_WITHOUT_DEPTH` | `8 → 29`; HDR `27 → 10` | `0` (none) | 0 (backbuffer) | 2 / 6 |
| 3 | `RTT_NORMALS` | `32 R11G11B10F → 26` | `0` (none) | 0 (backbuffer) | 2 / 6 (inherited) |
| 4 | `RTT_SHADOW` | NOT FOUND | NOT FOUND | — | — |
| 5 | `RTT_REFLECTION` | `RT_REFLECTION_MAP_COLOR`: `0x1b`/`8`-selected pair, see NOT FOUND | `RT_REFLECTION_MAP_DEPTH`: `3 D32FS8 → 20` | — | — |
| 6 | `RTT_SSR` | slice0 `8 → 29`, slice1 `6 → 28` | slice2 depth `3 D32FS8 → 20` | 0 (backbuffer) | — |
| 7 | `RTT_OVERDRAW` | NOT FOUND | NOT FOUND | — | — |
| 8 | `RTT_DEFAULT_DEPTH_COPY` | `0` (none) | `3 D32FS8 → 20` | 0 (backbuffer) | — |
| 9 | `RTT_POST_INTERMEDIATE` | `6 R8G8B8A8 → 28` | `0` (none) | 0 (backbuffer) | 6 (MSAA) |
| 10 | `RTT_SSR_BLUR` | `8 R8G8B8A8_SRGB → 29` | `0` (none) | 0 (backbuffer) | 2 |
| 11 | `RTT_SKY_CUBEMAP` | `27 R16G16B16A16F → 10` | `3 D32FS8 → 20` | 64 × 64 | 5 (cube), `+0x2c=6` |
| 12 | `RTT_PHYSICAL_WAVES_COLOR_0` | NOT FOUND | NOT FOUND | — | — |
| 13 | `RTT_PHYSICAL_WAVES_COLOR_1` | NOT FOUND | NOT FOUND | — | — |
| 14 | `RTT_WATER_REFLECTION` | NOT FOUND | `3 D32FS8 → 20` (depth slice) | — | — |
| 15 | `RTT_WATER_PARTICLES` | NOT FOUND | NOT FOUND | — | — |
| 16 | `RTT_FOAM_PARTICLES` | NOT FOUND | NOT FOUND | — | — |
| 17 | `RTT_TERRAIN_BAKE` | s0 `6 R8G8B8A8 → 28`, s1 `11 R8 → 61`, s2 `12 R8G8 → 49`, s3 `6 → 28` | `0` (none) | 512 × 512 | 2 |
| 18 | `RTT_TERRAIN_GRIT_BAKE` | s0 `6 → 28`, s1 `11 R8 → 61`, s2 `12 R8G8 → 49` | `0` (none) | 512 × 512 | 2 |
| 19 | `RTT_TERRAIN_BAKE_COMPRESS` | `28 R16G16B16A16_UINT → 12` | `0` (none) | 128 × 128 (512/4) | 2 |
| 20 | `RTT_PROP_VISIBILITY_MAP_BLURRED` | `6 R8G8B8A8 → 28` | `0` (none) | from caller (`param_2+8`, `+0xc`) | 2 |
| 21 | `RTT_PROP_DENSITY_MAP` | NOT FOUND | NOT FOUND | — | — |
| 22 | `RTT_PROP_DENSITY_MAP_BLURRED` | NOT FOUND | NOT FOUND | — | — |
| 23 | `RTT_SCATTERING_VOLUMES` | `27 R16G16B16A16F → 10` | `0` (none) | from depth source | 2 |
| 24 | `RTT_SCATTERING_VOLUMES_DEPTH` | `0` (none) | `3 D32FS8 → 20` | from depth source | 2 |
| 25 | `RTT_UNDERWATER_BUILDER` | NOT FOUND | NOT FOUND | — | — |
| 26 | `RTT_EQUIRECTANGULAR_COLOR` | NOT FOUND | NOT FOUND | — | — |
| 27 | `RTT_GI_SAMPLE` | NOT FOUND | NOT FOUND | — | — |

Mips: **no mip field exists in the descriptor.** The `+0x28/+0x2c/+0x30` triple is `1/1/1` at every
site except the sky cubemap (`1/6/3`). There is no observed `+0x2c`/`+0x30` write anywhere else, so
"mips" per target is **NOT FOUND** — nothing in the creation path sets a mip count.

---

## 6. NOT FOUND

| item | why / evidence that rules it out |
|---|---|
| a static 29-entry descriptor/format table | `PtrTo` on the `RTT_*` string addresses finds **exactly one** pointer each, the `char*[29]` at `0x145f04be0`; no parallel record table exists. The only tables in the area are the two EFormat tables (46 entries) and the RTT name table (29 entries). |
| formats for `RTT_SHADOW` (4) | `RT_SHADOW_DEPTH` is registered at `0x141ea05d0` (`plVar2[0x58]`), but the descriptor stores in that function are **copied in from `DAT_1462bc5e0`** (backbuffer state) and the decompiler's stack-slot coalescing makes the `+0x38/+0x3c` values ambiguous. Not asserted. |
| formats for `RTT_REFLECTION` (5) / `RTT_WATER_REFLECTION` (14) / `RTT_WATER_PARTICLES` (15) | `FUN_141ec3b70` builds 9 slices (`RT_REFLECTION_MAP_COLOR/DEPTH/TEMP`, `RT_WATER_PARTICLES_MAP_{0,1}_{0,1,2}`) whose format dwords are assembled through `CONCAT44` of values loaded from other stack structs; only the depth slice's `3` (`D32FS8`) is unambiguous. |
| formats for `RTT_PHYSICAL_WAVES_COLOR_0/1` (12/13) | `FUN_141ec4440` copies a template struct (`FUN_14004ecc0(&slice, &uStack_248)`) and only overrides the name; the format dwords live in the template, which is built before the visible window. |
| formats for `RTT_PROP_DENSITY_MAP` / `_BLURRED` (21/22) | `FUN_141e8ee40` was decompiled; the two registrations are at `0x15`/`0x16` but the descriptor dwords are again template-copied. |
| mip count per target | no mip field in the descriptor (§5). |
| `RTT_OVERDRAW` (7), `RTT_FOAM_PARTICLES` (16), `RTT_UNDERWATER_BUILDER` (25), `RTT_EQUIRECTANGULAR_COLOR` (26), `RTT_GI_SAMPLE` (27) | **never registered.** Exhaustive check: (a) `RefTo 0x141ebe620` lists all 17 direct call sites — none uses these indices; (b) all functions that reference `DAT_1462bc750` were decompiled and grepped for every inlined `mgr[0x54+i]` store (`0x2a8 … 0x2e0`) — none writes slots 7/16/25/26/27; (c) `AsciiFind "RT_OVERDRAW" "RT_FOAM" "RT_EQUIRECTANGULAR" "RT_GI_SAMPLE"` finds **no such string anywhere in the image**, and `"RT_UNDERWATER"` exists (`0x1451e9998`) but has no RIP-relative reference. A pass declaring one of these as `Predefined` gets `SetupRenderTargetFormats` → `return 0`. |
| meaning of `+0x28` / `+0x2c` / `+0x30` | only values `1/1/1` and `1/6/3` observed; no consumer decoded. Candidates (mip count / array size / dimension) are unproven. |
| `+0x40` flag bits | values `0x50`, `0x51`, `0xd1`, `0x300`, `8` observed; no consumer decoded. |
| `+0x4c..+0x5c` (4 dwords) | defaulted from `.rdata 0x14550f350`; for backbuffer-sized targets overwritten from `DAT_1462bc5e0+0x24/+0x2c`. Semantics unknown. |

---

## 7. Reproduction

```
analyzeHeadless <proj> Anno1800 -process Anno1800.exe -noanalysis -readOnly \
  -scriptPath <scripts> -postScript Decomp.java 141ebe620 141ebe730 141ebaf30 141e86360 ...
```

Key addresses

| addr | what |
|---|---|
| `0x141d4c010` | `CEffectFilePass12::SetupRenderTargetFormats` (reader of `m_predefined`) |
| `0x1462bc750` | `ITextureManager*` global pointer (0 in file) |
| `0x141ebaf30` | `CTextureManager` base ctor (memsets `m_predefined`, sets `DAT_1462bc750`) |
| `0x141ebb4f0` | base dtor (clears `DAT_1462bc750`) |
| `0x141ebe620` | `ITextureManager::CreatePredefined` — **the writer** (vtable slot `0xb8`) |
| `0x141ebe730` | `ITextureManager::RemovePredefined` |
| `0x141d378e0` / `0x141d1d0b0` | subsystem factories, `case 3` = `CTextureManager` |
| `0x1451f4ca8` / `0x1451f3300` | D3D12 / D3D11 `CTextureManager` vtables |
| `0x1451f5920` | EFormat → DXGI, `u32[46]` |
| `0x145f04a70` | EFormat → name, `char*[46]` |
| `0x145f04be0` | `RTT_*` → index, `char*[29]` |
