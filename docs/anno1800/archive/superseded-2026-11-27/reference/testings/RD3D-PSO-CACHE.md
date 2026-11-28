# `pso_cache.xml` — rd3d PSO cache: writer, reader, payload layout

Game: 1800        Topic: reference
Status: current
Last verified: 2026-11-07 (mtime)
Supersedes: -        Superseded by: -

**Target:** `Anno1800.exe` (Anno 1800, engine `AnnoEngine`, project `Anno7`, renderer `rd3d`)
**Artifact:** `C:\Users\vadim\OneDrive\Documents\Anno 1800\shaders\precompiled\pso_cache.xml`
**Size:** 69 475 307 bytes, 1 588 `<PSO>` records, 69 319 076 payload bytes
**Ghidra:** project `ghproj_psocache`, program `Anno1800.exe`, image base `0x140000000`, read-only

---

## 0. TL;DR

* The file is a **disk cache of D3D12 pipeline-state blobs**, written by
  `rd3d::CPSOCreator12::Init` (`0x141d51e90`) through `rdsdk::CInOut`
  (`RDSdk/IO/InOut.cpp`) and triggered from `CShaderManager::Update`
  (`0x141d57d80`, vtable slot 12).
* **`<Data>` is *not* a serialized `D3D12_GRAPHICS_PIPELINE_STATE_DESC`.**
  It is the **verbatim output of `ID3D12PipelineState::GetCachedBlob()`** —
  i.e. the D3D12 runtime's opaque "cached pipeline state" blob
  (`FUN_141d534c0`: `PSO->vtable[+0x40]` → `blob->vtable[+0x18/+0x20]` → `memcpy`).
* The blob has a decodable 954-byte header, a decodable **shader section**
  (back-to-back `DXBC` containers with `DXIL`/`PSV0`/`ISGN`/`OSGN`/`SFI0` chunks),
  and an **opaque driver "state" section**.
* **`NumRenderTargets`, `RTVFormats[8]`, `DSVFormat`, `SampleDesc.Count/Quality`
  are NOT in this file** (verified by exhaustive scan of all 1 588 payloads,
  see §6). The engine rebuilds the desc from the effect (`FXO`) at load time and
  passes it *together with* this blob as `D3D12_CACHED_PIPELINE_STATE`; the blob
  only accelerates shader/pipeline compilation.
* The engine's desc **is** a literal `D3D12_GRAPHICS_PIPELINE_STATE_DESC`,
  **0x290 bytes**, but it only ever exists on the stack (§7). Its offsets are
  given there for reference.

---

## 1. XML framing (`<Data>`)

The observed layout is exactly what the engine's IO layer emits. `FUN_14008dfe0`
(binary/compact mode, writer flag at `+0x48 == 0`):

```c
(**(code **)(*writer + 0x10))(writer, "CDATA[", 6);          // literal, 6 bytes
iVar2 = *(int *)(element + 0x18);                            // byte count
(**(code **)(*writer + 0x10))(writer, &iVar2, 4);            // <-- little-endian u32 length
(**(code **)(*writer + 0x10))(writer, *(void **)(element + 0x10), iVar2);  // raw bytes
(**(code **)(*writer + 0x10))(writer, &DAT_14504d394, 1);    // 1 terminator byte
```

`FUN_14008e0c0` emits the same `"CDATA["` + `u32` + bytes sequence for elements
that carry attributes. The element/element-name machinery (`FUN_14008b120` =
`<name>`, `FUN_14008b280` = `</name>` / `</>`) lives in `rdsdk::CInOut`
(strings: `"<"`@`0x14504d33c`, `">"`@`0x14504d348`, `"</"`@`0x145050920`,
`"</>"`@`0x145050930`, `"%d"`, `"error! Tag not found!"`,
`"D:\Projects\Anno7\Source\Components\RDSdk\IO\InOut.cpp"`).

Verified over the whole file:

| check | result |
|---|---|
| `<Size>` equals the u32 length prefix | **1588 / 1588** |
| byte after every payload | `0x5D` (`']'`) in 1588/1588 — the single terminator byte, **not** a `]]>` |
| `<Hash>` values | 1588 distinct, `0x2E27CCF3D20746` … `0xFFB7F929FFA5007F` |
| `<LastUsage>` | 1721 … 3308 |

So a record is:

```
<PSO><Hash>H</><LastUsage>L</><Size>N</><Data>CDATA[ u32 N | N bytes | 0x5D
```

---

## 2. Writer

### 2.1 Trigger — `CShaderManager::Update`, `0x141d57d80` (vtable `0x1451f2fa0` slot 12)

```c
uVar3 = *(uint *)(DAT_1462d7748 + 0x3d0);              // frame counter
... *(longlong *)(lVar4 + 0x58) + 10000U <= uVar3 ...  // >= 10 000 frames since last flush
    *(char *)(lVar4 + 0x84) = 0;                       // clear dirty
    *(ulonglong *)(lVar4 + 0x58) = uVar3;
    lVar8 = *(longlong *)(lVar4 + 0x50);               // CPSOCreator12+0x50 = disk-cache object
    if ((lVar8 != 0) && (*(char *)(lVar8 + 8) == '\0')) {
      *(char *)(lVar8 + 8) = 1;                        // "write in progress"
      FUN_14004e7f0(&uStack_b0, DAT_1462bc728 + 0xe0); // shader dir  (manager +0xe0)
      FUN_14004e610(&uStack_b0, L"pso_cache.xml", 0xd);
      FUN_14004e6a0(*(longlong *)(lVar4 + 0x50) + 0x10, &uStack_b0);  // cache->path = dir + name
      FUN_1400ca070(DAT_1462bc210, *(undefined4 *)(lVar4 + 100), *(undefined8 *)(lVar4 + 0x50), 0, 0);
    }
```

`FUN_1400ca070` is **not** the writer: it is a *task-queue submit* (`FUN_1400cc820`
allocates a work item, `FUN_1400ca250` is the completion handler). `param_3` is the
disk-cache object, whose `vtable[1]` is called first (`(**(code**)(*param_3+8))`).

### 2.2 The actual reader **and** writer — `CPSOCreator12::Init`, `0x141d51e90`

Called from the manager's create slot (`0x141d57a40`, vtable slot 3) right after
`new(0x90)` + `vtable 0x1451f34a0` for the `CPSOCreator12` at `manager+0x200`.

It builds the same path and runs a **bidirectional** XML pass
(`FUN_14007b620(dst, DAT_1462bc728+0xe0, L"pso_cache.xml")`, then
`FUN_14007ee90` opens/loads the document and `FUN_14008a4e0` opens the output;
the `cStack_427` flag then selects "read" (`!= 0`) vs "write" (`== 0`)).

**Read path** (the *load counterpart*): root element `"CachedPSOs"`
(`DAT_1451f8db0`), then for every child element it looks up children named

| element | string addr | parsed as |
|---|---|---|
| `Hash` | `0x1451f8dbc` | decimal → `uVar8` (then copied to `uVar17`) |
| `LastUsage` | `0x1451f8da0` | decimal → `uVar17` |
| `Size` | `0x145050510` | decimal → `uVar8` (buffer length) |
| `Data` | `0x145050db4` | `Size` raw bytes (`FUN_14008e6d0` → `FUN_14008e0c0`/`FUN_14008dfe0`) |

then allocates a 0x20-byte node, copies the bytes (`FUN_14009e7d0`), stores
`node[3] = LastUsage`, inserts into the creator's `std::map` at `+0x70`
(`FUN_141d6cb70`), and bumps the max-frame field at `+0x88`.
The loop is capped at `0x640 = 1600` entries (`while (*(ulonglong *)(param_1+0x78) < 0x640)`) —
which is why the file holds 1588 (just under the cap).

**Write path** iterates the same map and emits, per entry,
`<PSO>` / `<Hash>%d` / `<LastUsage>%d` / `<Size>%d` / `<Data>`+binary.

**There is no state/desc deserialization anywhere in the read path** — the bytes
go straight into a buffer that is later handed to D3D12 as `CachedPSO`
(see §4.1).

---

## 3. Payload layout

Payload = `ID3D12PipelineState::GetCachedBlob()` bytes, `N` = `<Size>`.

```
0x000  ---------------------------------------------------------------
       954-byte D3D12 runtime blob header      (0x000..0x3BA)
0x3BA  ---------------------------------------------------------------
       shader section, S bytes                 S = u64 @ 0x330
0x3BA+S----------------------------------------------------------------
       driver "pipeline state" section, T     T = u64 @ 0x338
0x3BA+S+T = N   (holds for 1588/1588 records)
```

### 3.1 Header `0x000 … 0x3B9`

| off | size | value | const? | notes |
|---:|---:|---|---|---|
| `0x000` | 16 | `DC7AFF3D 1A9BF748 B0E80281 52AFD8A3` | **yes** (1 distinct) | valid v4 GUID; session/device-scoped cache id, identical in every blob |
| `0x010` | 8 | `00 00 E5 94 55 02 04 00` | **yes** | sub-magic; **the state section starts with the same 8 bytes** |
| `0x018` | 4 | `9` | yes | |
| `0x01C` | 4 | `1` | yes | |
| `0x020` | 4 | `1` | yes | |
| `0x024` | 4 | `4318` (`0x10DE`) | **yes** | ⚠ *not* a per-record shader size — see below |
| `0x028` | 4 | `9860` (`0x2684`) | yes | " |
| `0x02C` | 4 | `6510` (`0x196E`) | yes | " |
| `0x030` | 4 | `5037` (`0x13AD`) | yes | " |
| `0x034` | 4 | `161` (`0xA1`) | yes | " |
| `0x038` | 4 | `1` | yes | |
| `0x03C` | `0x2E4` | all zero | yes | reserved |
| `0x320` | 16 | `0, 1, 2, 0` | yes | |
| `0x330` | 8 | shader-section **byte size** `S` | no (716 values) | 1592 … 45460 |
| `0x338` | 8 | state-section **byte size** `T` | no (576 values) | 624 … 41576 |
| `0x340` | 16 | per-record hash A | no (1580 distinct) | meaning unresolved |
| `0x350` | 4 | `616` (`0x268`) | yes | |
| `0x354` | 16 | `D717CBAC AB2C3944 98689820 29E5156B` | **yes** | constant across all records |
| `0x364` | 4 | `0` | yes | |
| `0x368` | 16 | per-record hash C | no (1507 distinct) | meaning unresolved |
| `0x378` | 16 | zero | yes | |
| `0x388` | 8 | zero | yes | |
| `0x390` | 8×5 | shader-container **offsets**, `-1` = absent | no | see §3.2 |
| `0x3B8` | 2 | `0` | yes | |

**The five sizes at `0x024..0x038` are constant in all 1 588 records.** They are
part of the runtime's fixed header, *not* the per-PSO shader blob sizes. Any
decoder that reads them as "shader lengths" will be wrong (the parent session's
initial reading of `0x10de, 0x2684, 0x196e, 0x13ad, 0xa1` was this trap).
The real per-PSO sizes are `S`/`T` at `0x330`/`0x338` and the `DXBC` container
headers inside the shader section.

Cross-check that the header really belongs to the blob and not to the XML
writer: `954 + S + T == N` for **1588 / 1588** records.

### 3.2 Shader section (`0x3BA`, `S` bytes)

`S` = `u64@0x330`. It is a sequence of **`DXBC` containers**, back to back:

```
'DXBC' | 16-byte checksum | u32 version(=1) | u32 total size | u32 nChunks | u32 chunkOffset[nChunks]
chunk := fourcc | u32 size | data
```

Chunks seen: `DXIL` (the DXIL bitcode), `PSV0` (pipeline-state validation),
`ISGN` (input signature), `OSGN` (output signature), `SFI0`, and `OSG5`
(128 occurrences — exactly one per 3-container PSO; a stream-output signature
variant emitted by Anno's shader compiler in place of `OSGN`).

`PSV0 + 0x04` is the shader-kind byte (D3D12 `SHADER_VERSION_TYPE`):
`0` = pixel, `1` = vertex, `2` = geometry, `3` = hull (counts: 1575 / 1686 / 9 / 28).
(The value is the compiler's, and 107 PSOs contain two containers with kind `1`,
so treat the kind byte as *strongly indicated*, not proven — see NOT FOUND.)

The five `i64` slots at `0x390 … 0x3B8` are **byte offsets of containers 1..n-1**
inside the shader section, `-1` when there is no such container. Verified:
1710 non-`-1` values, **1710/1710** are exactly the start offsets of a container.

### 3.3 State section (`0x3BA+S`, `T` bytes)

Opaque D3D12-runtime/driver pipeline payload. Only its first 32 bytes are
recognisable:

| off | size | value |
|---:|---:|---|
| `+0x00` | 8 | `00 00 E5 94 55 02 04 00` (same sub-magic as the header) |
| `+0x08` | 4 | `402` (`0x192`) — constant |
| `+0x0C` | 4 | `161` (`0xA1`) — constant |
| `+0x10` | 4 | `1` — constant |
| `+0x14` | 4 | `0` |
| `+0x18` | 4 | per-record hash (15 distinct values) |
| `+0x1C` | 4 | `0` |

The rest is compiled pipeline/microcode data. It contains **no DXGI format
dwords at all** (§6).

---

## 4. Why the state is not in the file

### 4.1 The get/store path — `FUN_141d534c0` (graphics) / `FUN_141d53710` (compute)

`CPSOCreator12::GetOrCreatePSO` (`FUN_141d51900`, `FUN_141d51bc0`) hashes the desc
and looks the key up in `map +0x18`. On a miss it calls, for the graphics path,
`FUN_141d534c0(creator, desc, key, ...)`:

```c
cVar2 = FUN_141d53aa0(0, &blobVector);            // lookup key -> copy cached blob into vector
if (cVar2 != 0) {
    *(longlong *)(desc + 0x278) = blobVector.data;          // D3D12_CACHED_PIPELINE_STATE.pCachedBlob
    *(longlong *)(desc + 0x280) = blobVector.end - data;    //  .CachedBlobSizeInBytes
    iVar3 = (**(code **)(*device + 0x50))(device, desc, &IID, &pso);  // CreateGraphicsPipelineState
    if (iVar3 != 0) { pso = 0; FUN_141d53950(creator, key); }         // bad blob -> evict entry
}
*(longlong *)(desc + 0x278) = 0;                    // retry with CachedPSO = null
*(longlong *)(desc + 0x280) = 0;
iVar3 = (**(code **)(*device + 0x50))(device, desc, &IID, &pso);
...
iVar3 = (**(code **)(*pso + 0x40))(pso, &blob);     // ID3D12PipelineState::GetCachedBlob
uVar5 = (**(code **)(*blob + 0x20))();              // ID3D12Blob::GetBufferSize
FUN_140092240(node, uVar5);                         // vector::resize
uVar6 = (**(code **)(*blob + 0x18))();              // ID3D12Blob::GetBufferPointer
FUN_1443d82b0(*node, uVar6, uVar5);                 // memcpy  <-- payload is byte-identical
node[3] = ++creator->counter;                       // LastUsage
*FUN_141d6cb70(creator + 0x70, &key) = node;        // insert into the on-disk-cache map
creator->dirty = 1;
```

`FUN_141d53710` is the same for the **compute** path: the descriptor is a
`D3D12_COMPUTE_PIPELINE_STATE_DESC` (`CachedPSO` at `+0x20`/`+0x28` instead of
`+0x278`/`+0x280`) and the call goes through device `vtable[+0x58]` =
`CreateComputePipelineState` (`FUN_141d51bc0` = compute get-or-create).
Note `ID3D12Device` derives from `ID3D12Object` (not `ID3D12DeviceChild`), so
slot 10 = `+0x50` = `CreateGraphicsPipelineState` and slot 11 = `+0x58` =
`CreateComputePipelineState`. **No compute PSO is in this file** — every one of
the 3 298 containers reports kind 0..3 (pixel/vertex/geometry/hull), never 5.

`FUN_141d53aa0` / `FUN_141d53950` / `FUN_141d53b80` are lookup / evict /
prune-to-1500 on the same map.

So: the desc **always comes from the effect file**, and the blob is only an
acceleration token. That is why the file is keyed by a hash of the *desc*.

### 4.2 The cache key — `FUN_141d53ea0`

64-bit FNV-1a-style hash (offset basis `0x811C9DC5`, prime `0x1000193`, no
truncation) over the **0x290-byte desc with every pointer/size field zeroed**:

```c
param_2[0x9e..0xa1] = 0;  // 0x278 CachedPSO (ptr+size), 0x288 Flags
param_2[0..3] = 0;        // 0x00 pRootSignature, 0x08/0x10 VS bytecode
param_2[0xe..0xf] = 0;    // 0x38/0x40 HS
param_2[10..0xb] = 0;     // 0x28/0x30 DS
param_2[0x12..0x13] = 0;  // 0x48/0x50 GS
param_2[6..7] = 0;        // 0x18/0x20 PS
param_2[0x8a..0x8b] = 0;  // 0x228 InputLayout
param_2[0x16..0x17] = 0;  // 0x58/0x60 StreamOutput.pSODeclaration + NumEntries
param_2[0x1a..0x1b] = 0;  // 0x68/0x6c StreamOutput.pBufferStrides + NumStrides
uVar4 = 0x811c9dc5;
for (puVar5 = param_2; puVar5 < param_2 + 0xa4; puVar5++)          // 0xa4 dwords = 0x290 bytes
    uVar4 = uVar4 * 0x1000193 ^ *puVar5;
... then 3 further dwords from the remaining arguments
```

`<Hash>` is in the same 64-bit range and unique per record, consistent with this
key, but it cannot be re-derived from the file (the desc is not stored). The
hash is **not** the FNV of the payload (checked: `fnv64(payload)` ≠ `<Hash>`).

The *separate* 32-bit FNV-1a in `FUN_141d4ba70`
(`uVar9 = 0x811c9dc5; for each byte: uVar9 = uVar9 * 0x1000193 ^ byte`) is taken
over the five shader bytecodes (`effect+0x2f8, +0x300, +0x308, +0x310, +0x318`)
and is only used inside the creator — it is not the XML key.

---

## 5. Decoded state table (what the file does and does not contain)

| field | present? | where |
|---|---|---|
| payload length | **yes** | `<Size>` = `u32` prefix |
| `LastUsage` (frame stamp) | **yes** | `<LastUsage>` = `state node[3]` |
| desc hash (cache key) | **yes** | `<Hash>` (64-bit FNV over desc, §4.2) |
| shader-section / state-section sizes | **yes** | `u64 @ 0x330` / `0x338` |
| per-shader bytecode | **yes** | `DXBC` containers in the shader section |
| shader kind (PS/VS/GS/HS) | partly | `PSV0+0x04` |
| `NumRenderTargets` | **NO** | — |
| `RTVFormats[8]` | **NO** | — |
| `DSVFormat` | **NO** | — |
| `SampleDesc.Count` / `.Quality` | **NO** | — |
| `BlendState`, `RasterizerState`, `DepthStencilState` | **NO** | — |
| `PrimitiveTopologyType`, `IBStripCutValue`, `SampleMask` | **NO** | — |
| root signature | **NO** | created separately by the engine |

---

## 6. Verification against the file (all 1 588 records)

Run by `pso_cache_parse.py` (see §8). Full output: `PSO-CACHE-STATS.txt`.

### 6.1 Negative evidence for the desc

Searches performed over **every 4-byte aligned offset of every payload**:

| search | hits |
|---|---|
| strict `D3D12_GRAPHICS_PIPELINE_STATE_DESC` at `X` (`1≤u32[X+0x240]≤8`, 8 DXGI-valid `RTVFormats`, valid `DSVFormat`, `1≤SampleCount≤16`, plus `BlendState`/`RasterizerState`/`DepthStencilState` value ranges) | **0** |
| loose desc signature (only `NumRT`/formats/DSV/count) | **0** |
| pipeline-state-stream subobject `0d 00 00 00 28 00 00 00` (type 13 = RTFormats) | **0** |
| PSS `0e/0c/07/08/09` subobjects | **0** |
| any dword in `0x0A..0x5B` (DXGI format range) inside a state section | only sporadic single hits (`11`, `23`, `36`), never a `NumRT + 8 formats + DSV + count` run |

Also: the first **0x330 bytes** of the header are byte-identical in all 1588
records (and 0x3BA bytes are identical in the majority) — a desc cannot live
there.

### 6.2 What the payload *does* look like (frequency tables)

Record/container structure:

| containers per PSO | records |
|---:|---:|
| 2 | 1454 |
| 3 | 128 |
| 1 | 6 |

Chunk fourcc histogram over all 3 298 containers:
`DXIL 3298, PSV0 3298, ISGN 3298, SFI0 3298, OSGN 3170, OSG5 128`.

Shader-kind sequences (`PSV0+0x04`):

| sequence | records | avg shader B | avg state B | avg DXIL B |
|---|---:|---:|---:|---:|
| vertex / pixel | 1438 | 24224 | 19613 | 22581 |
| vertex / vertex / pixel | 91 | 20534 | 16228 | 19227 |
| vertex / hull / pixel | 26 | 23000 | 11742 | 21197 |
| vertex / vertex | 16 | 5666 | 2792 | 4915 |
| vertex / geometry / pixel | 8 | 16291 | 9044 | 14538 |
| pixel | 6 | 3770 | 3453 | 3554 |
| pixel / hull / pixel | 2 | 26238 | 23696 | 24184 |
| pixel / geometry / pixel | 1 | 21560 | 13980 | 19952 |

Sizes:

| payload bytes | records | avg shader sec | avg state sec |
|---|---:|---:|---:|
| 0 … 20 000 | 210 | 7444 | 4249 |
| 20 000 … 40 000 | 429 | 16602 | 11273 |
| 40 000 … 60 000 | 550 | 26790 | 22337 |
| 60 000 … 80 000 | 375 | 35098 | 30024 |
| 80 000 … 120 000 | 24 | 43185 | 37982 |

payload: min 3 170 / median 46 034 / max 86 558 / mean 43 651.
shader section: 1 592 … 45 460 (716 distinct). state section: 624 … 41 576 (576 distinct).
Duplicates: 807 distinct shader sections, 1209 distinct state sections,
1580 distinct payloads out of 1588.

### 6.3 The requested `(NumRenderTargets, RTVFormats, DSVFormat, SampleCount)` table

**Cannot be produced from this file.** It is emitted in `PSO-CACHE-STATS.txt`
§4 with the reason and the machine-checkable evidence above; the closest
decodable grouping (shader-kind sequence) is given there instead.

---

## 7. Reference: the desc the engine *does* build (in memory only, 0x290 bytes)

Independently recovered from `FUN_141d4c010` (`SetupRenderTargetFormats`),
`FUN_141d4c330` (`SetupRenderState`) and `FUN_141d4ba70`
(`CEffectFilePass12::CreateGraphicsPipelineStateObject`); it matches the sibling
pass-state-binder agent's layout exactly. It is a **literal
`D3D12_GRAPHICS_PIPELINE_STATE_DESC`**, allocated on the stack in
`FUN_141d4ba70` (base = `&uStack_2b8`, copied with `0x290` bytes into the creator).

| offset | field | written by |
|---:|---|---|
| `+0x000` | `pRootSignature` | `FUN_141d4ba70` (`uStack_2b8 = *(rootSigObj+8)`) |
| `+0x008` | `VS` bytecode `{ptr,size}` | `FUN_141d4ba70` (effect `+0x2f8`) |
| `+0x018` | `PS` bytecode | effect `+0x318` |
| `+0x028` | `DS` bytecode | effect `+0x308` |
| `+0x038` | `HS` bytecode | effect `+0x300` |
| `+0x048` | `GS` bytecode | effect `+0x310` |
| `+0x058` | `StreamOutput` (32 B: `pSODeclaration`, `NumEntries`, `pBufferStrides`, `NumStrides`, `RasterizedStream`) | |
| `+0x078` | `BlendState` (328 B = `0x148`; `AlphaToCoverageEnable` `+0x78`, `IndependentBlendEnable` `+0x7c`, `RenderTarget[0]` `+0x80`, stride `0x28`) | `FUN_141d4c330` (`+0x78`,`+0x7c`,`+0x80`,`+0x88`,`+0x8c`,`+0x90`,`+0x94`,`+0x98`,`+0x9c`,`+0xa4+i*0x28`) |
| `+0x1c0` | `SampleMask` | `FUN_141d4c330` (`+0x1c0 = 0xFFFFFFFF`) |
| `+0x1c4` | `RasterizerState` (44 B) | `FUN_141d4c330` |
| `+0x1c4` | `.FillMode` | `+0x1c4` (enum `DAT_1451f39a0[...]`) |
| `+0x1c8` | `.CullMode` | `+0x1c8` |
| `+0x1cc` | `.FrontCounterClockwise` | `+0x1cc` (0) |
| `+0x1d0` | `.DepthBias` | `+0x1d0` |
| `+0x1d4` | `.DepthBiasClamp` | `+0x1d4` (0) |
| `+0x1d8` | `.SlopeScaledDepthBias` | `+0x1d8` |
| `+0x1dc` | `.DepthClipEnable` | `+0x1dc` (1) |
| `+0x1e0` | `.MultisampleEnable` | `+0x1e0` |
| `+0x1e4` | `.AntialiasedLineEnable` | `+0x1e4` (0) |
| `+0x1e8` | `.ForcedSampleCount` | (0) |
| `+0x1ec` | `.ConservativeRaster` | |
| `+0x1f0` | `DepthStencilState` (56 B) | `FUN_141d4c330` |
| `+0x1f0` | `.DepthEnable` | `+0x1f0` |
| `+0x1f4` | `.DepthWriteMask` | `+0x1f4` |
| `+0x1f8` | `.DepthFunc` | `+0x1f8` |
| `+0x1fc` | `.StencilEnable` | `+0x1fc` |
| `+0x200`/`+0x201` | `.StencilReadMask` / `.StencilWriteMask` | `+0x200`/`+0x201` |
| `+0x204…+0x220` | stencil ops (front `+0x204..0x213`, back `+0x214..0x223`) | `+0x204…+0x220` |
| `+0x228` | `InputLayout {pInputElementDescs,num}` | `FUN_141d4d050` (`FUN_141d65d70` deep-copies 0x20-byte elements) |
| `+0x238` | `IBStripCutValue` | |
| `+0x23c` | `PrimitiveTopologyType` | |
| **`+0x240`** | **`NumRenderTargets`** | **`FUN_141d4c010`** |
| **`+0x244`** | **`RTVFormats[8]`** | **`FUN_141d4c010`** (fills `+0x244 + n*4`, `n < 8`) |
| **`+0x264`** | **`DSVFormat`** | **`FUN_141d4c010`** |
| **`+0x268`** | **`SampleDesc.Count`** | **`FUN_141d4c010`** (default 1) |
| **`+0x26c`** | **`SampleDesc.Quality`** | **`FUN_141d4c010`** (default 0) |
| `+0x270` | `NodeMask` | |
| `+0x278` | `CachedPSO.pCachedBlob` | `FUN_141d534c0` (set from the XML blob) |
| `+0x280` | `CachedPSO.CachedBlobSizeInBytes` | `FUN_141d534c0` |
| `+0x288` | `Flags` | |

`FUN_141d4c010` in detail:

```c
*(undefined4 *)(desc + 0x268) = 1;                  // SampleDesc.Count  = 1
*(undefined4 *)(desc + 0x26c) = 0;                  // SampleDesc.Quality= 0
if (formats[0] == 2) {                              // explicit RT list
    *(desc + 0x264) = (&DAT_1451f5920)[formats[9]]; // DSVFormat
    *(desc + 0x240) = 0;                            // NumRenderTargets
    for (i = 1; i < 9; i++)
        if (formats[i]) { *(desc + 0x244 + n*4) = (&DAT_1451f5920)[formats[i]]; desc[0x240]++; }
} else if (formats[0] == 1) {                       // from the bound targets
    ... (desc + 0x264) = (&DAT_1451f5920)[dsvIndex];  desc[0x240] = n;
} ...
if (msaaSubTarget) {                                // sub-target +0x34 == 6
    desc[0x268] = *(u32 *)(DAT_1462bc600 + 0x318);  // global MSAA count
    desc[0x26c] = *(u32 *)(DAT_1462bc600 + 0x31c);  // global MSAA quality
}
```

So if the desc were ever serialized, `NumRT/RTV/DSV/Sample` would be at
`X+0x240/0x244/0x264/0x268` — but no record in `pso_cache.xml` contains such an `X`.

---

## 8. Parser script

**Location:** `C:\Users\vadim\AppData\Local\Temp\opencode\annore\pso_cache_parse.py`

```powershell
cd C:\Users\vadim\AppData\Local\Temp\opencode\annore
python pso_cache_parse.py                 # regenerate PSO-CACHE-STATS.txt
python pso_cache_parse.py --dump 0        # hexdump payload 0 (header region)
python pso_cache_parse.py --dump 1587     # hexdump last payload
```

It parses the XML framing, verifies `Size == u32 prefix`, splits every payload
into header / shader section / state section, walks the `DXBC` containers and
their chunks, and writes
`C:\Users\vadim\Desktop\IslandEditor-Old\docs\anno1800\reference\testings\PSO-CACHE-STATS.txt`.

Helper scripts used during the investigation (same directory):
`explore_pso.py`, `explore2.py` … `explore7.py`, `scan_desc.py`, `scan2.py`,
`diff.py`, `groups.py`, `hdr.py`, `hashtest.py`, `stage.py`, `merge_decomp.py`.

Decompiled source for every function cited here:
`RD3D-PSO-CACHE-DECOMPILED.txt` (28 functions).

---

## 9. NOT FOUND

1. **`NumRenderTargets`, `RTVFormats[8]`, `DSVFormat`, `SampleDesc.Count`,
   `SampleDesc.Quality`** — not stored in `pso_cache.xml`. Evidence: §4.1 (the
   bytes are a verbatim `GetCachedBlob()` copy; the desc is supplied by the
   caller) and §6.1 (0 desc / 0 PSS-subobject hits over 1588 payloads × every
   aligned offset; no DXGI format dwords in any state section).
2. **`BlendState` / `RasterizerState` / `DepthStencilState` /
   `PrimitiveTopologyType` / `SampleMask` / `IBStripCutValue`** — same reason.
3. **The exact layout of the state section** (`0x3BA+S`, 624 … 41 576 bytes).
   It is proprietary D3D12-runtime/driver data. Only the first 32 bytes
   (sub-magic, `402`, `161`, `1`, per-record hash) are identifiable.
4. **Meaning of the per-record 16-byte hashes at `0x340` and `0x368`**, and of
   the constant hash at `0x354` (`D717CBAC…`) and the constant `616` at `0x350`.
   Not any of: MD5 of a `DXBC` container, MD5 of the shader/state section, the
   engine's FNV of the payload (all checked).
5. **Meaning of the five constant u32s at `0x024..0x038`**
   (`4318, 9860, 6510, 5037, 161`). They are part of the runtime's fixed header
   (1 distinct value-set in 1588 records) and are **not** shader sizes.
6. **The exact per-stage indexing of the `0x390..0x3B8` offset table.** The
   values *are* container offsets (1710/1710 verified), but slots 0/3/4 are `-1`
   in every record while slots 1/2 hold 1 or 2 offsets depending on the container
   count, so a per-stage (`VS/HS/DS/GS/PS`) mapping is not established.
7. **Whether `PSV0+0x04` is exactly `SHADER_VERSION_TYPE`.** Values 0/1/2/3 match
   pixel/vertex/geometry/hull, but 107 PSOs contain two containers reporting
   kind `1` ("vertex/vertex" and "vertex/vertex/pixel"), which a single D3D12
   graphics PSO cannot have. Those are exactly the containers that carry the
   non-standard `OSG5` chunk instead of `OSGN`, so either the compiler emits a
   distinct kind for stream-output variants or the field is not a pure stage id.
8. **The desc hash (`<Hash>`) re-derivation.** `FUN_141d53ea0` is fully
   decompiled (§4.2) but the desc it hashes is not in the file, and the three
   extra dwords mixed into the hash come from arguments the decompiler does not
   model, so the values cannot be reproduced offline.
