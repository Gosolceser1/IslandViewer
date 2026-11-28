# RD3D-TEXTURES — Anno 1800 texture / GPU-resource pipeline

Game: 1800        Topic: reference
Status: current
Last verified: 2026-11-03 (mtime)
Supersedes: -        Superseded by: -

`Anno1800.exe` (Anno 1800), renderer namespace `rd3d`, engine `AnnoEngine`, game project `Anno7`.
Ghidra 12.2, project `ghproj_textures` / `Anno1800` / `Anno1800.exe`, always `-readOnly`.
Raw decompilations: **`RD3D-TEXTURES-DECOMPILED.txt`** (69 function blocks, `===== FUNCTION AT <addr> =====`).

Class names in this binary are recovered from the engine's own log tags (`__FILE__` / `"rd3d::Class::Method"`),
not from RTTI. Every address below is an absolute virtual address in the image (image base `0x140000000`).

---

## 1. Class map (verified from ctors / vtable stores)

| Object | ctor | vtable(s) | size | evidence |
|---|---|---|---|---|
| `rd3d::CStreamedTexture` | `0x141dcecf0` | `0x1451fa388` (primary, 15 slots); base `0x1452a4d98` overwritten by the ctor | `0xe0` | ctor writes `&PTR_FUN_1451fa388`, dtor frees `0xe0` (`thunk_FUN_1443e9800(param_1,0xe0)` at `0x141dcee20`) |
| `rd3d::CTextureManager` (base) | `0x141ebaf30` | `0x1452068e0` (27 slots) + `0x145206860` (interface, 16 slots) | `0x498` | ctor logs `"CTextureManager"`, sets `DAT_1462bc750 = this` |
| `rd3d::CTextureManager12` (DX12) | `0x141d378e0` case 3 | `0x1451f3300` (28 slots) + `0x1451f33e0` (`ITextureManager`) + `0x1451f3460` (sub-object at `+0x498`) | `0x540` | `FUN_1443d5968(0x540)` → base ctor → vtable overwrite |
| `rd3d::CTexture12` | `0x141d5afa0` (manager slot 20) → `0x141db8ea0` | `0x1451f2028` (26 slots) + `0x1451f2100` (at `+0x30`) + `0x1451f2130` (at `+0xd8`) | `0x198` | `FUN_1443d5968(0x198)`, log tag `"rd3d::CTexture12::CreateViews"` |
| `rd3d::CStagingTexturePool` | factory `0x141d378e0` case 0 | `0x1451f34e0` | `0x5e0` | `DAT_1462bc608`; dtor `0x141d55930` frees `0x5e0` |

Singletons: `DAT_1462bc750` = `CTextureManager*` (set in `0x141ebaf30`), `DAT_1462bc608` = `CStagingTexturePool*`
(also mirrored into `DAT_1462bc820`, used as the command-context owner), `DAT_1462d7748` = `CRenderEngine*`
(frame counter at `+0x3e8`, device at `+0x330`), `DAT_1462bc758` = render-interface/thread object (`+0xd8` = upload thread).

The DX11 variant is built by the same factory with a different selector: `0x141d1d0b0`
(`CTextureManager11`, base ctor `0x141ebaf30` called from `0x141d1d14c`). Everything below is the DX12 path,
which is what the shipped install creates (`D3D12CreateDevice(adapter,0xC000,…)`).

### `rd3d::CStreamedTexture` field map (from ctor `0x141dcecf0` + all users)

| off | type | meaning |
|---|---|---|
| `+0x00` | vtable | `0x1451fa388` |
| `+0x08` | `std::string` | name (SSO, capacity at `+0x20`), e.g. `"IslandBaseTexture"` |
| `+0x28` | list head | 0x48-byte sentinel node |
| `+0x58` | `float` | LOD scale, ctor default `0x3f800000` (1.0) |
| `+0x5c` | `int` | LOD shift / level scale, ctor default 0 |
| `+0x64` | `u16` | 1 (ctor) |
| `+0x6c` | `u8` | async/threaded streaming enable flag |
| `+0x88` | `int` | 7 (ctor; array size default) |
| `+0x90` | `int` | width (in *blocks* for BC formats) |
| `+0x94` | `int` | height (in blocks) |
| `+0xa0` | `void*` | CPU base-texture data, 8 bytes per block |
| `+0xb8`/`+0xc0` | `vector` | page table, 0x50-byte entries |
| `+0xd0` | `CTexture12*` | the GPU texture (e.g. `IslandBaseTexture`) |
| `+0xd8` | `u32` | earliest engine frame at which a new tile may be requested (throttle) |

---

## 2. Method table

### 2.1 `rd3d::CStreamedTexture` — `StreamedTexture.cpp` (all methods found)

| address | class::method | called-from | notes |
|---|---|---|---|
| `0x141dcecf0` | `CStreamedTexture::CStreamedTexture` | factory/owner | logs `"CStreamedTexture"`; size `0xe0` |
| `0x141dcee20` | `CStreamedTexture::~CStreamedTexture` (vtable[0]) | vtable | frees `0xe0` when `flags&1` |
| `0x141dcee60` | `CStreamedTexture::~CStreamedTexture` (body) | `0x141dcee20` | releases page vector (`+0x17*8`), base data (`+0x14*8`), name |
| `0x141dce140` | `SessionTerrain::UpdateHeightTexture` | terrain update | creates **`"SessionTerrain m_pHeightTexture"`**, format `0x11` |
| `0x141dce6b0` | `SessionTerrain::CreateGroundTextures` | terrain init | creates `m_pTintTexture` (`+0x88`), `m_pGritMapTexture` (`+0x90`), `m_pSlushMapTexture` (`+0x98`) |
| `0x141dceec0` | `CStreamedTexture::RebuildPages` | terrain page stream | 0x90-byte page structs; pushes old textures into `CTextureManager+0x480` |
| `0x141dcf6f0` | `CStreamedTexture::ReleaseAll` | `~CStreamedTexture`, rebuild | releases pages, pushes `+0xd0` into `CTextureManager+0x480` |
| `0x141dcf890` | `CStreamedTexture::GetBaseLevel` | `0x141dcfe00` | returns `+0xd0`, else the single level-0 page's 4 qwords |
| `0x141dcf910` | `CStreamedTexture::OnStreamedData` (vtable[5]) | async loader | checks magic `0x5454435f` (`"_CTT"`), calls `0x141dd11e0` |
| `0x141dcfa00` | `CStreamedTexture::OnPageReady` (vtable[6]) | async loader | calls `0x141dd1b30`, clears page flag, notifies device |
| `0x141dcfa70` | `CStreamedTexture::FindPage(x,y,level)` | `0x141dcfb40` | `(level*0x50 + 0xb8)`; `(w*y + x)*0x90 + base` |
| `0x141dcfae0` | `CStreamedTexture::GetPageFlags(x,y,level)` | `0x141dcfb40` | 1 byte per page; bit0 = "data present" |
| `0x141dcfb40` | `CStreamedTexture::RequestPage(x,y,level)` | `0x141dcfe00` | builds file name, calls `CTextureManager::LoadTexture` `0x141ebca50` |
| `0x141dcfe00` | `CStreamedTexture::SelectLevel` | renderer | **mip selection**: per-level page scan + LOD scale |
| `0x141dd00d0` | `CStreamedTexture::BakeLevels` (name unresolved) | bake path | calls `0x141dd1de0` (BuildMipChain) and `rdsdk::WriteBC1ImageToDDS` `0x141fccaf0` |
| `0x141dd06d0` | page-struct destructor | `0x141dd00d0` | frees `+0x28` and `+0x10` |
| `0x141dd0700` | `CStreamedTexture::LoadFromFileDB` | stream open | FileDB lookup of key `"Levels"` (6-byte FNV-1a hash) |
| `0x141dd0dc0` | `CStreamedTexture::UpdateBaseTextureData` | island base update | logs `StreamedTexture.cpp:0x310`; creates/updates `"IslandBaseTexture"` |
| `0x141dd11e0` | `CStreamedTexture::ParseStream` | `0x141dcf910` | FileDB section parse, FNV-1a (`0xcbf29ce484222325`, `0x100000001b3`), 9-byte key |
| `0x141dd1b30` | `CStreamedTexture::UploadMipLevels` | `0x141dcfa00` | sync load `0x141dd4a00` / async load `0x141dd5580` (priority `0x11`) |
| `0x141dd1d50` | `CStreamedTexture::BuildFileName` | `0x141dcfb40`, `0x141dd1b30` | `L"%ls%d/%d%s%d%s"`, extension `L".dds"` or `L".ctt"` |
| `0x141dd1de0` | `CStreamedTexture::BuildMipChain` | `0x141dd00d0`, `0x141dcf910` | block dims `w>>2`, `h>>18` of `+0xac` |

### 2.2 `rd3d::CTextureManager12` — vtable `0x1451f3300`

| address | slot | method | notes |
|---|---|---|---|
| `0x141d5a8a0` | 0 | dtor | |
| `0x141d5ab00` | 9 | `PerFrameUpdate` | purge (`slot 24`) → flush release queues → poll async loads |
| `0x141d5ab60` | 10 | `RetireUploads` | ring `+0x520..+0x538`; releases when `frame >= submitFrame + 2` |
| `0x141d5ac20` | 18 | alloc 0x50 helper | |
| `0x141d5ac70` | 19 | `DeleteResource` | `(*(*p+0x20))(p,1)` |
| `0x141d5afa0` | 20 | **`CreateTextureObject`** | allocates `CTexture12` (0x198), vtables `0x1451f2028/0x1451f2100/0x1451f2130` |
| `0x141d5b0a0` | 21 | alloc 0x178 helper | |
| `0x141d5b0d0` | 22 | alloc 0x58 helper | |
| `0x141d5b120` | 24 | **`PurgeUnused`** | drains `+0x480` vector, `0x141ec12c0` per texture, clears `+0x4b8/+0x4d0/+0x4e8/+0x500` |
| `0x141d5b2d0` | 26 | **`ReleaseTexture`** | deferred free of `tex+0x30` into `+0x518`, then `0x141ec1670` (pool free-list) |

Interface `0x1451f33e0` (`ITextureManager`, object `+0x8`): `[5] = 0x141d5acf0` readback copy (size guard
`iVar1-1 < 0x12c00000` = 300 MiB), `[6] = 0x141d5ad50`, `[3] = 0x141d5ac90`.

Base `rd3d::CTextureManager` vtable `0x1452068e0`: slot 20 is `_purecall`-equivalent (`0x1443d7da0`),
which is why the *derived* `0x1451f3300` vtable must be used to resolve `CreateTexture`.

### 2.3 `rd3d::CTexture12` — vtable `0x1451f2028`

| address | slot | method | notes |
|---|---|---|---|
| `0x141d67c60` | 0 | dtor | |
| `0x141dba730` | 3 | `SetDesc/GetName` helper | |
| `0x141db9d60` | 15 (`0x78`) | **`Create(desc, userData)`** | → `CreateResource` then `CreateViews` |
| `0x141d67d10` | 16 (`0x80`) | **`CreateResource`** | DXGI/format tables, `CCommandContext12::CreateTexture` |
| `0x141d68220` | 17 (`0x88`) | **`CreateFromDesc`** | `0x141d41620` bind, `0x141d69640`, `0x141d69150` (views) |
| `0x141d683b0` | 18 (`0x90`) | `ReleaseStaging` | returns staging to pool, `+0xd8` vtable+0x58 |
| `0x141d68450` | 22 (`0xb0`) | **`Lock/Map`** | staging alloc + `CopyTextureRegion` + `Map` |
| `0x141d686e0` | 23 (`0xb8`) | **`Unlock/Unmap`** | `CopyTextureRegion` staging→texture, `Unmap` |
| `0x141d68870` | 5 (`0x28`) | `GetRTV(index)` | `+0x148` array, 8 bytes/slot |
| `0x141d688a0` | 6 (`0x30`) | `GetSRV(index)` | `+0x160` array, 8 bytes/slot |
| `0x141d68be0` | 25 (`0xc8`) | `FillStreamedDesc` | `3 - CTextureManager+0x48` mip delta |
| `0x141d69150` | — | **`CreateViews`** | log `"rd3d::CTexture12::CreateViews"`, `Texture12.cpp:0x397` |
| `0x141db9090` | 14 (`0x70`) | **`LoadFromMemory/DDS`** | `"DDS "`/`"DX10"`/FourCC parse → desc |
| `0x141db9af0` | — | `ValidateDesc` | type 0..5, block-format mip alignment |

### 2.4 creation / upload entry points

| address | symbol | called-from | notes |
|---|---|---|---|
| `0x141ebaf30` | `CTextureManager::CTextureManager` | `0x141d378e0` case 3, `0x141d1d0b0` | sets `DAT_1462bc750` |
| `0x141ebdc40` | **`CTextureManager::CreateTexture`** | ~60 sites (see below) | pool alloc → name → `tex->Create(desc)` → refcount++ → register |
| `0x141ebca50` | **`CTextureManager::LoadTexture`** (file) | `0x141dcfb40`, others | streamed `.ctt`/`.dds` load, 2943 bytes |
| `0x141ec12c0` | **`CTextureManager::DestroyTexture`** | `0x141d5b120`, `0x141d5b2d0` | unlink from 3 LRU lists + name map, then dtor |
| `0x141ec1670` | `CTextureManager::ReturnToPool` | `0x141d5b2d0` | free-list at `+0x400/+0x408`, index at `tex+0x90` |
| `0x141d3f8c0` | `CCommandContext12::CreateTexture` | `0x141d67d10` | log `CommandContext12.cpp:0xd87`; builds `D3D12_RESOURCE_DESC`, device vtable `+0xd8` |
| `0x141d5ce10` | `CTransientGPUDescriptorPool12::AllocateGPUDescriptors` | `0x141d5ae30` | log `TransientGPUDescriptorPool12.inl` |
| `0x141d5ae30` | descriptor-heap commit | manager `+0x498` sub-object | writes descriptors through `ctx+0x28` |

`0x141ebdc40` call sites (texture-creating code), from `Callers`: `0x141dce140`, `0x141dce6b0` (×3),
`0x141dd0dc0`, `0x141dda9d0`, `0x141ddab00`, `0x141ee47e0`, `0x141ebf8c0` (×2), `0x141d193b0`, `0x141d19620`,
`0x141e36930`, `0x141d0b970`, `0x141ece1b0`, `0x141df0480` (×2), `0x141dafaf0` (×2), `0x141db88d0`,
`0x141c5cff0`, `0x141c744d0` (×2), `0x141c612b0` (×2), `0x141dd5f60` (×3), `0x141eba9f0`, `0x141dd5580`,
`0x141eba1f0`, `0x141eba390`, `0x141eba530`, `0x141dda5b0`, `0x141e41340` (×2), `0x141cb1dd0`,
`0x141d157b0` (×3), `0x141d16800`, `0x141d18780`, `0x141d2f460`, `0x141ebb6b0`, `0x141d6c000` (×2),
`0x141d90840`, `0x141dd4a00`, `0x141dd56b0`, `0x141e44a90`, `0x141e739e0`, `0x141edb4b0`, `0x141edba50`,
`0x141edbe70`, `0x141edc110`, `0x141ede840`, `0x141ee3c60`, `0x141ef8640` (×4), `0x141eb0410` (×5),
`0x141eb7590`, `0x141eba720`, `0x141ebe2f0`.

---

## 3. `CStreamedTexture` — decompiled bodies (key methods)

### 3.1 `UpdateBaseTextureData` `0x141dd0dc0`

```
void CStreamedTexture::UpdateBaseTextureData(this, int x, int y, void* src)   // x,y packed in 2 args
{
  if (x + w > this->width || y + h > this->height)          // +0x90 / +0x94
      logError("Base texture data size ({}, {}) w/ offset ({}, {}) larger than expected!");
  // clip to [0,width) x [0,height)
  for (row = y; row < ymax; row++)
      for (col = x; col < xmax; col++)
          ((u64*)this->baseData)[row*width + col] = ((u64*)src)[(row-y)*w + (col-x)];
  if (this->texture == NULL) {                               // +0xd0
      CTextureDesc d;
      d.type = 2;                 // TEXTURE2D
      d.format = 0x21;            // BC1
      d.extent = (width*4) | (height<<18);   // pixelW = blocksW*4, pixelH<<16
      d.mipsArray = 0x10001;      // mipLevels = 1, arraySize = 1
      d.flags = (flags & ~0x3fe) | 1;
      this->texture = CTextureManager::CreateTexture(DAT_1462bc750, &d, L"IslandBaseTexture", 0);
  }
  if (this->texture->Lock(&map, 0, 0, 1 /*write*/, 0, true)) {
      for (row = 0; row < height; row++)
          memcpy(map.base + row*map.rowPitch, baseData + row*width*8, width*8);
      this->texture->Unlock(0, 0, 1);
  }
}
```

Notes: `width`/`height` are **BC1 blocks**; `width*8` bytes per row is exactly one BC1 row of `width` blocks.
`IslandBaseTexture` is therefore a `BC1_UNORM_SRGB` texture of `4*width x 4*height` pixels with 1 mip.

### 3.2 `SelectLevel` `0x141dcfe00` (mip selection)

```
*outLodScale = 1.0f; *outSize = 0;
if (pageTable.empty()) { out = {0, this->texture, 0, 0}; return; }
lodBits = (req->flags2c >> 22) & 0xf;                 // 4-bit LOD from the request
maxLevel = max(this->levelMax /*+0x4c*/, this->levelBase /*+0x48*/);
for (level = 0; level < pageCount; level++) {
    if (page->blocksPerRow <= ((1<<lodBits) + maxLevel/this->pageSize /*+0x50*/ - 1) >> lodBits) {
        scale  = this->lodShift /*+0x5c*/ << level;
        k      = this->pageSize /*+0x50*/ << lodBits;
        tx = ((req->flags2c      ) & 0x7ff) * k / scale;   // 11-bit tile X
        ty = ((req->flags2c >> 11) & 0x7ff) * k / scale;   // 11-bit tile Y
        RequestPage(this, &page, tx, ty, level);           // 0x141dcfb40
        if (page && page->IsReady()) {
            *outLodScale = (float)this->levelBase / (float)(scale * page->blocksPerRow) * page->blocksPerRow;
            outSize = { tx, ty };
            ...
            return;
        }
    }
}
return GetBaseLevel(this, out);                            // 0x141dcf890
```

### 3.3 `RequestPage` `0x141dcfb40` (streaming request + throttle)

```
page = FindPage(this, x, y, level);
if (!page) { out = 0; return; }
if (GetPageFlags(this,x,y,level)[0] & 1 && page->texture /*+0x38*/ == 0) {
    if (!this->asyncEnabled /*+0x65*/) {
        BuildFileName(this, name, x, y, level, ".ctt");        // 0x141dd1d50
        desc.type=7; desc.mips=0x10000; desc.flags |= 3 if level+1 != pageCount;
        page->texture = CTextureManager::LoadTexture(DAT_1462bc750, name, &desc, 0, x, y, ...);
    }
    else if (this->nextRequestFrame /*+0xd8*/ <= engine->frame /*DAT_1462d7748+0x3e8*/) {
        ... async path, same throttle
    }
}
```

The `+0xd8` compare is the per-texture **re-request throttle** (one attempt per N frames).

### 3.4 `UploadMipLevels` `0x141dd1b30`

```
if (page->requests.empty()) return;
first = page->requests[0];
if (!this->asyncEnabled /*+0x6c*/)  src = LoadSync (0x141dd4a00, DAT_1462bc758+0xd0)
else                                src = LoadAsync(0x141dd5580, ..., priority 0x11)
if (src && PrepareUpload(src, &page->requests)) {
    mip = BuildMip(0x141dd3ae0, src, &page->mipInfo);
    lodScale = (float)(this->lodShift /*+0x5c*/ << (page->level & 0x1f)) * this->lodScale /*+0x58*/;
    if (this->texture /*+0x40*/) {
        if (BindSrc (0x141dd3e00, page, mip))
            if (CopyToTexture (0x141dd4610, page, mip, this->lodScale, this->baseData /*+0x68*/, lodScale, this->texture))
                Commit (0x141dd43f0, page, src, &page->mipInfo);
    }
}
```

### 3.5 `UpdateHeightTexture` `0x141dce140` (terrain height map)

```
if (this->heightTex == 0) {
    CTextureDesc d; d.type=2; d.format=0x11 /*R16_UNORM*/;
    d.extent = (width*2) | (height<<17);   // pixelW = cells*2, pixelH = cells*2
    d.mipsArray = 0x10001; d.flags = 5;
    this->heightTex = CreateTexture(DAT_1462bc750, &d, L"SessionTerrain m_pHeightTexture", 0);
    this->heightTex->flags &= ~2;
}
...
if (heightTex->Lock(&map, 0, 0, mode, 0, true)) {
    for (row...) for (col...) {
        f = (height[src] - DAT_14550e2a8) * DAT_14550d480;    // bias * scale
        clamp01(f);  // clamp(0.0, DAT_14550d868)
        *(u16*)(map.base + row*pitch + col*2) = (u16)(f * DAT_14550dfd0 + DAT_14550d700);  // *65535 + 0.5
    }
    heightTex->Unlock(0,0,1);
    commandContext->Notify(heightTex, 0x15, -1, 0);
}
```
Constants: `DAT_14550d480` scale, `DAT_14550e2a8` bias, `DAT_14550d868` upper clamp, `DAT_14550dfd0` ≈ 65535.0, `DAT_14550d700` ≈ 0.5 (round).

### 3.6 `CreateGroundTextures` `0x141dce6b0` (tint / grit / slush)

```
uVar12 = width*4 & 0xffff;  uVar15 = height;
tintDesc  : type=2, format=0x21 /*BC1*/,          extent = width*4 | height<<18, mips=1, array=1
gritDesc  : type=2, format=0x28 /*BC5_SNORM*/,    extent = width*2 | height<<17, mips=1, array=1
slushDesc : type=2, format=0x27 /*BC4_SNORM*/,    extent = width*2 | height<<17, mips=1, array=1
tint  = CreateTexture(..., L"SessionTerrain m_pTintTexture",  data);
grit  = CreateTexture(..., L"SessionTerrain m_pGritMapTexture", data);
slush = CreateTexture(..., L"SessionTerrain m_pSlushMapTexture", data);
```
All three then clear bits 0 and 1 of the texture's flag byte at `+0xc`.

### 3.7 `LoadFromMemory/DDS` `0x141db9090` (vtable `0x70`)

Accepts either a DDS blob or raw pixels (via `rdsdk` `0x141fa3650`). DDS path:

* magic `0x20534444` (`"DDS "`), DX10 header `0x30315844` (`"DX10"`).
* width = `*(u32*)(dds+0x10)`, height = `*(u32*)(dds+0xc)`, mips = `*(u32*)(dds+0x1c)`.
* legacy FourCC → engine format: `"DXT1"` `0x31545844` → `0x21`; `"DXT3"` `0x33545844` → `0x23`;
  `"DXT5"` `0x35545844` → `0x25`; `"BC4U"` `0x55344342` → `0x27`; `"BC5U"` `0x55354342` → `0x28`.
* `DXGI_FORMAT` in the DX10 header → engine format through the switch reproduced in §4.2.
* raw-RGBA fallback: bit count 0x20 → `6` (R8G8B8A8_UNORM); 0x18 → `0xd`; 8 bpp → `0xb` (R8_UNORM);
  0x40/0x41 → `5`/`0xd`; etc.
* writes the desc and calls `this->CreateResource` (vtable `0x80`).

There is **no CPU-side BC decompression** in this path: block data is handed to the GPU as-is
(the per-format bytes-per-texel table in §4.3 gives 0.5/1.0 for the BC formats).

---

## 4. Format table

### 4.1 Engine format enum → `DXGI_FORMAT`

Two independent tables agree, so this mapping is not inferred:

* `0x1451f5920` — `u32[45]`, engine enum → DXGI, used by `CTexture12::CreateResource` (`0x141d67d10`):
  `auStackX_18[0] = (&DAT_1451f5920)[desc->format]`.
* `0x1451ebe70` — `float[45]`, engine enum → bytes per texel, used by `ComputeTotalSizeBytes` (`0x141dba420`):
  `bytes = pixels * *(float*)(&DAT_1451ebe70 + format*4)`.
* `0x141db9090` — the DDS loader's `DXGI_FORMAT` switch is the exact inverse of `0x1451f5920`.

| enum | DXGI value | DXGI name | B/texel | observed at a creation site |
|---|---|---|---|---|
| `0x00` | 0 | UNKNOWN | 0.0 | (invalid; `ValidateDesc` rejects) |
| `0x01` | 55 | D16_UNORM | 2.0 | |
| `0x02` | 45 | D24_UNORM_S8_UINT | 4.0 | |
| `0x03` | 20 | D32_FLOAT_S8X24_UINT | 8.0 | |
| `0x04` | 40 | D32_FLOAT | 4.0 | |
| `0x05` | 88 | R10G10B10_XR_BIAS_A2_UNORM | 4.0 | |
| `0x06` | 28 | R8G8B8A8_UNORM | 4.0 | DDS 32-bpp RGBA |
| `0x07` | 31 | R8G8B8A8_SNORM | 4.0 | |
| `0x08` | 29 | R8G8B8A8_UNORM_SRGB | 4.0 | DDS DXGI 29 |
| `0x09` | 87 | B8G8R8X8_UNORM | 4.0 | DDS 0x57 |
| `0x0a` | 65 | A8_UNORM | 1.0 | DDS 0x41 |
| `0x0b` | 61 | R8_UNORM | 1.0 | DDS 8-bpp |
| `0x0c` | 49 | R8G8_UNORM | 2.0 | DDS 0x31 |
| `0x0d` | 88 | R10G10B10_XR_BIAS_A2_UNORM | 3.0 | DDS 0x58 (non-32-bpp mask) |
| `0x0e` | 85 | B5G5R5A1_UNORM | 2.0 | DDS 0x55 |
| `0x0f` | 46 | R24_UNORM_X8_TYPELESS | 4.0 | DDS 0x2e |
| `0x10` | 62 | R8_UINT | 1.0 | |
| `0x11` | 56 | R16_UNORM | 2.0 | **terrain height map** (`0x141dce140`) |
| `0x12` | 54 | R16_FLOAT | 2.0 | |
| `0x13` | 57 | R16_UINT | 2.0 | |
| `0x14` | 41 | R32_FLOAT | 4.0 | |
| `0x15` | 42 | R32_UINT | 4.0 | |
| `0x16` | 34 | R16G16_FLOAT | 4.0 | |
| `0x17` | 16 | R32G32_FLOAT | 8.0 | |
| `0x18` | 17 | R32G32_UINT | 8.0 | |
| `0x19` | 6 | R32G32B32_FLOAT | 12.0 | |
| `0x1a` | 7 | R32G32B32_UINT | 12.0 | |
| `0x1b` | 10 | R16G16B16A16_FLOAT | 8.0 | |
| `0x1c` | 12 | R16G16B16A16_UINT | 8.0 | |
| `0x1d` | 2 | R32G32B32A32_FLOAT | 16.0 | |
| `0x1e` | 3 | R32G32B32A32_UINT | 16.0 | |
| `0x1f` | 24 | R10G10B10A2_UNORM | 4.0 | |
| `0x20` | 26 | R11G11B10_FLOAT | 4.0 | |
| `0x21` | 71 | BC1_UNORM_SRGB | 0.5 | **island base texture**, **tint map** |
| `0x22` | 72 | BC2_TYPELESS | 0.5 | |
| `0x23` | 74 | BC2_UNORM_SRGB | 1.0 | DDS `"DXT3"` |
| `0x24` | 75 | BC3_TYPELESS | 1.0 | |
| `0x25` | 77 | BC3_UNORM_SRGB | 1.0 | DDS `"DXT5"` |
| `0x26` | 78 | BC4_TYPELESS | 1.0 | |
| `0x27` | 80 | BC4_SNORM | 0.5 | **slush map** (`0x141dce6b0`) |
| `0x28` | 83 | BC5_SNORM | 1.0 | **grit map** (`0x141dce6b0`) |
| `0x29` | 95 | BC6H_SF16 | 1.0 | |
| `0x2a` | 96 | BC7_TYPELESS | 1.0 | |
| `0x2b` | 98 | BC7_UNORM | 1.0 | **terrain material diffuse** (`m_*_diff_0.dds`, every mip) |
| `0x2c` | 99 | BC7_UNORM_SRGB | 1.0 | |

Verbatim oddities kept as found: `0x05` and `0x0d` both map to DXGI 88, `0x0d` reports 3 B/texel, and
`0x22` (BC2_TYPELESS) reports 0.5 B/texel although BC2 is 1.0. The enum's BC block is exactly `0x21..0x2c`
— `ValidateDesc` `0x141db9af0` tests `format - 0x21 < 0xc` to select the block-compressed code path
(block size `0x20` halved per compressed mip, 4x4 alignment check).

### 4.1a The engine has no CPU block codec — CONFIRMED

The shipped terrain material diffuse textures are **DXGI_FORMAT 98 (BC7_UNORM) at every mip**
(`m_beach_01_diff_0.dds` 1024×1024 through `_4.dds` 64×64; `m_gras_02_diff_0`, `d_grass_03_diff_0`
likewise). The DDS loader switch (`0x141db9090`) maps DXGI `0x62` (98) to engine enum `0x2b`, which
lies inside the block-compressed range `0x21..0x2c` that `ValidateDesc` `0x141db9af0` tests.

The numeric correspondence is proven three ways: `FUN_141eeb3a0` registers the `RF_*` names to ids
(BC1 = `0x21` … BC6H_SF16 = `0x2a`, **BC7 = `0x2b` (43), BC7_SRGB = `0x2c` (44)**, invalid `0x2d`);
the name table `0x145f04a70` has 46 entries with `[43] = "BC7"` and `[44] = "BC7_SRGB"`; and the
numeric table `0x1451f5920` (`u32[45]`, followed by three zero dwords) holds `[43] = 0x62` and
`[44] = 0x63`.

The payload travels as compressed blocks with **no decode anywhere**:
`0x141d67e6a` writes `(&DAT_1451f5920)[format]` into the resource desc, `0x141d3fa4c` calls
`CreateCommittedResource`, `0x141d3def2` gets the copyable footprints, and `0x141d3e011` is a plain
`memcpy` of the block rows into the mapped upload buffer, followed by `CopyTextureRegion` at
`0x141d3e1b1`. **D3D12 decodes BC7 on the GPU.**

There is no CPU or compute-shader BC7 decoder in the binary: no `bc7enc`/`ispc`/`squish`/
`DirectXTex`/`nvtt` strings, `rdsdk::WriteBC1ImageToDDS` `0x141fccaf0` writes a header around
already-compressed bytes, and the generic CPU image decoder `0x141fa3710` explicitly returns 0 for
`"DDS "`. The only block compression the engine performs is its own GPU terrain work:
`terrain_compress.fx`, with `FUN_141dd4610` writing BC5 normal maps and `0x141dd3ae0` /
`FUN_141dd3640` handling the height-page codec.

### 4.2 `DXGI_FORMAT` → engine enum (DDS loader switch, `0x141db9090`)

`2→0x1d, 3→0x1e, 6→0x19, 7→0x1a, 10→0x1b, 0xc→0x1c, 0x10→0x17, 0x11→0x18, 0x14→3, 0x18→0x1f,
0x1a→0x20, 0x1c→6, 0x1d→8, 0x22→0x16, 0x28→4, 0x29→0x14, 0x2a→0x15, 0x2d→2, 0x2e→0xf, 0x31→0xc,
0x36→0x12, 0x37→1, 0x38→0x11, 0x39→0x13, 0x3d→0xb, 0x41→0xa, 0x47→0x21, 0x48→0x22, 0x4a→0x23,
0x4b→0x24, 0x4d→0x25, 0x4e→0x26, 0x50→0x27, 0x53→0x28, 0x55→0xe, 0x57→9, 0x58→0x0d (0x05 if the
bit-count is 0x20), 0x5f→0x29, 0x60→0x2a, 0x62→0x2b, 99→0x2c`.

### 4.3 `D3D12_RESOURCE_DIMENSION` table

`0x1451f4040`, `u32[6]`, indexed by the texture *type* enum (`desc+0x0c`) in `CreateResource`:
`{2, 2, 3, 3, 4, 3}` = `{TEXTURE1D, TEXTURE1D, TEXTURE2D, TEXTURE2D, TEXTURE3D, TEXTURE2D}`.
Type semantics enforced by `ValidateDesc` (`0x141db9af0`) and `CreateResource` (`0x141d67d10`):

| type | meaning | rule |
|---|---|---|
| 0, 2, 4 | 1D, 2D, 3D | arraySize must be 1 |
| 1, 3 | 1DArray, 2DArray | arraySize >= 2 |
| 5 | Cube | arraySize forced to 6, height forced to width |
| 6 | invalid | rejected |

### 4.4 Descriptor layout of a texture desc (0x20 bytes, as built by callers)

`+0x00` type · `+0x04` usage · `+0x08` format (engine enum) · `+0x0c` extent = `pixelWidth | (pixelHeight << 16)`
· `+0x10` `mipLevels | (arraySize << 16)` · `+0x14` flags · `+0x18` flags2 (bit0 = valid, bit1 = sRGB-ish).
`CTexture12::Create` `0x141db9d60` converts it to the internal desc read by `CreateResource`:
`+0x0c` type · `+0x10` usage · `+0x14` format · `+0x18` `u16 width` · `+0x1a` `u16 height` · `+0x1c` `u16 depth`
· `+0x1e` `u16 arraySize` · `+0x20` flags (`&0xffff00`, `0xcfff00` = "no mip chain") · `+0x24` mips (`&0x3ff`)
· `+0x28` flags2 · `+0x30` out resource · `+0x88` flag · `+0x8c` out creation flags.
The "extent" field always carries **pixel** dimensions; for BC formats the CPU-side data is addressed in
4x4 blocks, which is why the base/tint callers pass `blocksW*4` and the height caller passes `cells*2`.

### 4.5 Formats actually used (observed)

| texture | enum | DXGI | created at |
|---|---|---|---|
| `SessionTerrain m_pHeightTexture` | `0x11` | 56 R16_UNORM | `0x141dce140` |
| `SessionTerrain m_pTintTexture` | `0x21` | 71 BC1_UNORM_SRGB | `0x141dce6b0` |
| `SessionTerrain m_pGritMapTexture` | `0x28` | 83 BC5_SNORM | `0x141dce6b0` |
| `SessionTerrain m_pSlushMapTexture` | `0x27` | 80 BC4_SNORM | `0x141dce6b0` |
| `IslandBaseTexture` | `0x21` | 71 BC1_UNORM_SRGB | `0x141dd0dc0` |

An exhaustive per-call-site frequency over all ~60 `CreateTexture` callers was **not** produced (see
NOT FOUND); the DDS loader switch in §4.2 is the complete list of formats the asset path can express
(41 distinct `DXGI_FORMAT` values).

---

## 5. Streaming policy

### 5.1 Staging pool and its byte budgets — `CStagingTexturePool::Init` `0x141d69df0`

`param_2` = quality level. Budgets are the `size` field of each heap descriptor
(`{kind, size, ?, alignment, heapType}`):

| heap | tier 0 | tier 1 | tier 2 | tier 3 | tier 5 | default |
|---|---|---|---|---|---|---|
| main staging (kind 1, align `0xac3`, heap 2) | `0x19000000` **400 MiB** (`0x141d69f15`) | `0x12c00000` **300 MiB** (`0x141d69f0c`) | `0xa000000` **160 MiB** (`0x141d69efa`) | `0x2800000` **40 MiB** (`0x141d69f03`) | `0xa000000` **160 MiB** | `0x6400000` **100 MiB** (`0x141d69eca`) |
| readback (kind 2, align `0x400`, heap 3) | `3 * screenW*screenH*4` bytes | `0x200000` 2 MiB | 2 MiB | 2 MiB | 2 MiB | `0x200000` 2 MiB (`0x141d69e2d`) |
| small heaps (0x290-byte objects) | `0x400000` 4 MiB + 2 MiB | 2 MiB | 2 MiB | 2 MiB | 2 MiB | 2 MiB |
| descriptor rings (0x48-byte objects) | `0x10000`, `0x10`, `0x100` | same | same | same | same | same |

After heap creation the same function builds a 0x70-byte budget-tracker (vtable `0x1451f21b0`) and passes
it per-tier "recently used" caps: tier 0 `300000`/`30000`, tier 1 `300000`, tier 2 `330000`, tier 3
`360000`/`80000`, tier 4 `440000`, tier 5 `470000` (KB) — `0x141d6a178..0x141d6a1a7`.

### 5.2 Upload admission — `CTextureManager12::UploadPendingTextures` `0x141d5b340`

```
budget = ctx->memInfo[0];  used = ctx->memInfo[2];        // (ctx = *(device+0x330)+8, +0x50)
limit  = budget - 0x1400000;                              // 20 MiB reserve, 0x141d5b3c1
for (each queued upload, newest first) {
    if (!entry->size) { move to done list; continue; }
    if (used + entry->size <= limit) { used += entry->size; move to done list; }
}
```
`0x1400000` = **20,971,520 bytes (20 MiB) headroom** is the only hard admission constant in the upload path.

### 5.3 Residency accounting

* `CTexture12::ComputeTotalSizeBytes(mipCount)` `0x141dba420`:
  `pixels = w*h*depth*arraySize`; `total = (int)(pow(4.0, mips) * pixels * bpp[format] + 0.5)`;
  then `for i in 1..mips-1: total += (int)(total / pow(4.0, i))`; finally `* depth`.
  `DAT_14550dbec` ≈ 4.0 (mip area divisor), `DAT_14550d700` ≈ 0.5 (rounding).
* Running resident-byte counter: `CTextureManager+0x150` (`this[0x2a]`), decremented in
  `PollAsyncLoads` `0x141d5b7b0` by `ComputeTotalSizeBytes(tex, 2 - CTextureManager+0x48)`.
* `CTextureManager+0x48` is the streamed mip-count setting; `0x141d68be0` derives `3 - value` as the
  mip delta used when sizing a streamed subresource (i.e. the streamed chain is planned for 3 levels).

### 5.4 Cache, refcount, lifetime

* Name → texture: `std::map` rooted at `CTextureManager+0x1e0` (head `+0x1f0`), key = `std::string` at
  `CTexture+0x60` (copied from the caller's name in `0x141ebdc40`). Unlink on destroy in `0x141ec12c0`.
* Refcount: `int` at `CTexture+0x8`, incremented in `CreateTexture` (`0x141ebdc40`), decremented in
  `DestroyTexture` (`0x141ec12c0`).
* Registration: `std::vector<CTexture*>` at `CTextureManager+0x200/+0x208`; the pending-destroy list is
  `+0x200` scan in `0x141ec12c0`.
* Priority/LRU lists (16-byte entries, texture pointer first): `+0x438`, `+0x450`, `+0x468`.
* Pending-release vector `+0x480..+0x488`: `CStreamedTexture::ReleaseAll` `0x141dcf6f0` and the page rebuild
  `0x141dceec0` push textures here; `PurgeUnused` `0x141d5b120` drains it and unlinks each texture from
  `+0x4b8`, `+0x4d0`, `+0x4e8` (0x20-byte entries) and `+0x500` (0x28-byte entries).
* Deferred free ring `+0x520/+0x528/+0x530/+0x538`: `RetireUploads` `0x141d5ab60` frees an entry only when
  `engine->frame >= entry.submitFrame + 2` — a fixed **2-frame** GPU-latency deferral.
* Frame-fenced release list: `0x141d5b580` moves `+0x4e8`/`+0x468` entries into `+0x500` stamping them with
  `CStagingTexturePool+0x578` (the pool's frame stamp), and pushes the large allocation at `+0x4a0` into the
  pool's free list at `+0xd0`.

### 5.5 Eviction policy

No size-driven LRU eviction was found. Residency is released only by:
1. refcount → 0 (`DestroyTexture` `0x141ec12c0`, called from `PurgeUnused` and `ReleaseTexture`),
2. the streamed texture dropping a page (`ReleaseAll` `0x141dcf6f0`, page rebuild `0x141dceec0`),
3. the 2-frame deferred retire ring (§5.4).
`PurgeUnused` is called once per frame from `PerFrameUpdate` `0x141d5ab00`, and only while
`CRenderEngine+0x388 == 0` (i.e. not paused) and `CTextureManager+0x4b4 == 0`.

### 5.6 Streamed-texture flow (`.ctt` / `.dds`)

```
renderer → CStreamedTexture::SelectLevel   0x141dcfe00   (page/LOD pick, LOD scale = lodShift<<level * lodScale)
         → CStreamedTexture::RequestPage   0x141dcfb40   (throttle: this+0xd8 <= engine+0x3e8)
         → CStreamedTexture::BuildFileName 0x141dd1d50   ("%ls%d/%d%s%d%s", ".dds" | ".ctt")
         → CTextureManager::LoadTexture    0x141ebca50   (sync 0x141dd4a00 / async 0x141dd5580, priority 0x11)
async completion → CStreamedTexture::OnStreamedData 0x141dcf910  ("_CTT" magic 0x5454435f)
                 → ParseStream 0x141dd11e0 (FileDB, FNV-1a of a 9-byte key)
                 → OnPageReady 0x141dcfa00 → UploadMipLevels 0x141dd1b30
CTextureManager12::PollAsyncLoads 0x141d5b7b0 → CTexture12::CreateFromDesc 0x141d68220 → size accounting
```
FileDB hashing: FNV-1a 64, offset basis `0xcbf29ce484222325`, prime `0x100000001b3`.

---

## 6. Upload path (D3D12) — Map/Unmap + CopyTextureRegion, no UpdateSubresource

* `CTexture12::Lock` `0x141d68450` (vtable `0xb0`), signature
  `bool Lock(out {void* base; u32 ?; void* mapped; u32 rowPitch}, u32 mipSlice, u32 arraySlice, u32 mode, bool blocking)`:
  1. stores `mode` at `+0x180`;
  2. if blocking and `mode != 1`: if `tex+0x178` (staging) is null, allocate from
     `ctx+0x50` / `ctx+0x70` / `ctx+0x58` with `FUN_141d60500(..., size, 0x200)` — **512-byte alignment**;
  3. `CopyTextureRegion(ctx, tex+0xd8, subresource, staging)` `0x141d3e410`;
  4. `(*ctx->queue+0xa8)(queue, ctx, 1)` — flush/execute;
  5. `Map(staging)` `0x141d639a0`; returns `*(staging+0x18)` (CPU pointer) in `out[2]`.
* `CTexture12::Unlock` `0x141d686e0` (vtable `0xb8`): `CopyTextureRegion` staging→texture
  (`0x141d401a0` for mode 1, `0x141d3fde0` for mode 2), then `Unmap` `0x141d63b80`, then return the staging
  buffer to the pool (`0x141d60780` / `0x141d67410`) and clear `+0x178`, `+0x190`.
* Subresource index is always `(mipLevels & 0x3ff) * arraySlice + mipSlice` computed inline.
* Row pitch always comes from the `Map` result; e.g. `UpdateBaseTextureData` writes
  `map.base + row*map.rowPitch` for `width*8` bytes per row.

---

## 7. Mip generation (`cMipGen*`)

The `cMipGen*` names are **effect parameters**, resolved per material by `FUN_141db24b0`
(`cMipGenTextureSrc`, `cMipGenTextureDst`, `cMipGenTexArraySrc`, `cMipGenTexArrayDst`, `cbMipGenerator`)
and per terrain material by `FUN_141de6020` (`cMipGenDiffuseTexture`, `cMipGenHeightTexture`,
`cMipGenGlossTexture`, `cMipGenNormalTexture`, `cbMipGenerator`, plus `cCompressSrcTex`/`cCompressDstTex`).

Both functions only *resolve* the named parameters from the effect's parameter blocks
(`effect+0x108` groups → items with the name at `item+8`) into handles at `+0x18..+0x38`, then set a
"valid" byte at `+0x10`. There is **no dispatch in a texture translation unit**: mip generation is executed
as an ordinary effect pass by whoever owns the effect (the terrain baker / post-sequence compiler).

Formats supported by the engine's own mip path are constrained by `ValidateDesc` `0x141db9af0`: for the
12 block formats `0x21..0x2c` the mip chain must keep width and height multiples of 4 (block size `0x20`
halved per level), and for every other format the only rule is non-zero width/height. `CreateViews`
`0x141d69150` allocates one RTV/SRV pair per mip (`mips & 0x3ff` × arraySize), which is what a
render-target-based mip pass needs.

---

## 8. NOT FOUND

| item | why |
|---|---|
| `rd3d::CStreamedTexture` vtable slot names | 15 slots at `0x1451fa388`, but only `[0]` (dtor), `[5]` `0x141dcf910`, `[6]` `0x141dcfa00` resolve to distinct bodies; the rest are `_guard_check_icall` (`0x14004ee00`) or shared stubs `0x14006b010` / `0x141fbefc0`. No log tags exist for them. |
| Explicit `MakeResident` / `Evict` methods | the strings `"MakeResident"`, `"Evict"`, `"Residency"`, `"StreamingQueue"` do not occur anywhere in the image (whole-image `AsciiFind`, no hits). Residency is expressed as the vector/ring structures in §5.4. |
| A single "8 MiB" (or any) byte cap for streamed textures | searched; the only caps are the per-tier staging budgets (§5.1), the `0x1400000` (20 MiB) upload reserve (§5.2) and the `0x12c00000` (300 MiB) readback sanity guard in `0x141d5acf0`. No 8 MiB constant exists in the texture path. |
| Normal-map and water texture creation | no creation site in the texture TUs. `cNormalTexture` / `cNormalPageTex` / `cGritBakedNormalTexture` appear only as *bindings* in `0x141de6020` (terrain material binder, owned by the terrain agent). |
| Exhaustive per-`DXGI_FORMAT` frequency over all `CreateTexture` callers | requires decompiling ~60 caller functions outside the texture TUs; not attempted. §4.5 lists every creation site inside the texture pipeline, and §4.2 is the complete format set the asset loader can express. |
| CPU-side BC decompression | no BC decode routine in the texture path; BC blocks are uploaded verbatim (bpp 0.5/1.0 in §4.1). The only CPU image code is `rdsdk::WriteBC1ImageToDDS` `0x141fccaf0` (encoder/writer, `ImageFunctions.cpp`). |
| `CTexture12::Create` desc conversion, exact field-by-field | the 0x20-byte public desc and the 0x90-byte internal desc are byte-shuffled by the compiler in `0x141db9d60`; the offset list in §4.4 is assembled from `CreateResource` (`0x141d67d10`), `ValidateDesc` (`0x141db9af0`) and the DDS loader (`0x141db9090`), which all agree, but the literal copy sequence in `0x141db9d60` was not fully re-derived. |
| Names for `0x141dd00d0` / `0x141dceec0` | behaviour established (bake levels / page rebuild) but no log tag or string identifies them. |
