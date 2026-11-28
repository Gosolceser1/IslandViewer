# RD3D terrain renderer — `Anno1800.exe` (Anno 7 / "AnnoEngine")

Game: 1800        Topic: reference
Status: current
Last verified: 2026-11-07 (mtime)
Supersedes: -        Superseded by: -

Target: `Anno1800.exe`, image base `0x140000000`, Ghidra 12.2, dedicated project
`ghproj_terrain`. All addresses below are RVAs (as printed by Ghidra).

Raw decompilations: **`RD3D-TERRAIN-DECOMPILED.txt`** (117 functions, one
`===== FUNCTION AT <addr> =====` block each).

Method: no usable MSVC RTTI (the 28 122 `.?AV` strings are 3–4 char IDs), so names
come only from the engine's own log literals (`"rd3d::CTerrainIsland::SerializeBinary"`,
`"rd3d::CSessionTerrain::CreateVegetateMask"`, `"rd3d::CStreamedTexture::UpdateBaseTextureData"`,
`__FILE__` paths). Everything else is `FUN_<addr>` plus a name justified by evidence
(vtable, ctor/dtor pairing, call site, or string set).

Two `__FILE__` paths pin the two classes:

| path literal | address | class |
|---|---|---|
| `D:\Projects\Anno7\Source\Components\RenderEngine\Common\Terrain\TerrainIsland.cpp` | `0x1452016xx` | `CTerrainIsland` |
| `D:\Projects\Anno7\Source\Components\RenderEngine\Common\Terrain\SessionTerrain.cpp` | `0x1452015xx` | `CSessionTerrain` |
| `...\Common\Terrain\StreamedTexture.cpp` | — | `CStreamedTexture` |

---

## 1. Address map

`called-from` = direct callers found by `Callers.java`. `(virtual)` = no direct caller,
reached through a vtable / function pointer.

### 1.1 `CTerrainIsland` (object size **0x6b8**, vtable **0x1451fa460**)

| address | class::method | called-from | notes |
|---|---|---|---|
| `0x141dd5980` | `CTerrainIsland::CTerrainIsland` | `0x141dbeb20`, `0x141c63c20` | writes vtable `0x1451fa460` at `+0x148`; allocates `0x6b8` at `0x141c63c20` |
| `0x141dd5d20` | `CTerrainIsland::~CTerrainIsland` | `0x141dcc720`, `0x141dbf970` | frees every member listed in §3 |
| `0x141dd5f60` | `CTerrainIsland::Init(desc)` | `0x141c63c20` | creates Tint/Grit/Slush textures, loads `terra_01.xml`, sizes the material-ID texture |
| `0x141dd6890` | `CTerrainIsland::SerializeBinary` | `0x141dbeeb0`, `0x141dbdec0` | **already recovered**; tag list in §7 |
| `0x141ddb400` | `CTerrainIsland::LoadMaterialSet` | `0x141dd5f60` | parses `data/config/engine/material_sets/terra_01.xml` |
| `0x141ddba60` | `CTerrainIsland::CreateBakedTextures` | `0x141dd5f60`, `0x141c646c0`, `0x141dd7c70` | creates the baked texture arrays (+0x680, …) |
| `0x141dd8730` | `CTerrainIsland::GetHeight(x,y)` | `0x141dccee0` | **int16 heightmap sampler**, see §4.1 |
| `0x141dd87c0` | `CTerrainIsland::GetHeightEx(x,y)` | `0x141dccf90`, `0x141dd8b50` | same map, second variant; arithmetic not recovered (see §4.1.2) |
| `0x141dd8a00` | `CTerrainIsland::GetHeightWithRaycast(x,z)` | `0x141dd6890` | 3-tap fallback that ray-casts when the map is empty |
| `0x141dd8b50` | `CTerrainIsland::GetNormal(x,z)` | `0x141dcd040` | 4-tap central difference on the int16 map |
| `0x141dd7df0` | `CTerrainIsland::RayCast(o,d,hit,nrm,dist)` | `0x141dd8a00` ×3 | normalises the ray, calls `0x141dd7fd0` |
| `0x141dd7fd0` | `CTerrainIsland::RayCastNode` | `0x141dccb50`, self, `0x141dd7df0` | recursive cluster-tree AABB test + ray/tri (`0x1411a5640`) |
| `0x141dd9320` | `CTerrainIsland::SetHeightmapBlock(x0,y0,w,h,int16*)` | (virtual) | allocates `(2·w·scale+1)²` int16 on first use |
| `0x141dd9e30` | `CTerrainIsland::AddGroundObject(x,y,lvl,matId,verts,n)` | `0x141c650b0` | 0x70-byte ground-object records |
| `0x141dd96a0` | `CTerrainIsland::ResolvePath(out,in)` | `0x141dbeeb0`, `0x141ddcf40`, `0x141dd7c70`, `0x141ddcd00` | swaps `/_gamedata/` → `/_a6mdata/` |
| `0x141dcf910` | `CTerrainIsland::ChunkLoadCTT` | (virtual) | reads `_CTT` magic, calls `0x141dd11e0` |
| `0x141dd00d0` | `CTerrainIsland::ChunkSaveCTT` | `0x141dbeeb0` | writes `%ls%d/%d%s%d%s` `.dds`/`.ctt` |
| `0x141dd1b30` | `CHeightPage::Materialize` | `0x141dcfa00` | **uploads the page pyramid, then frees it** (§4.4) |
| `0x141dd41c0` | `CHeightPage::UploadPages` | `0x141dd1b30` | row `memcpy` of every `uint16` page into a D3D12 upload texture |
| `0x141dd3ae0` | `CHeightPage::CompressPages` | `0x141dd1b30` | GPU technique 4/5 per level; writes `cbTerrainCompress` |
| `0x141dd4610` | `CHeightPage::CopyLevelWithBorder` | `0x141dd1b30` | copies level with `2·border` texel shrink, `&3` alignment check |
| `0x141dd4a00` | `CHeightPage::FindCachedTexture(x,y,lvl)` | `0x141dd1b30` | `std::map` lookup keyed `(x,y,level)` |
| `0x141dcf6f0` | `ChunkLevels::~ChunkLevels` | `0x141dd5d20` | frees the `0x90`-byte chunk cells |
| `0x141dd11e0` | `CHeightPage::DeserializeCTT` | `0x141dcf910` | §4.2 |
| `0x141dd2540` | `CHeightPage::SerializeCTT` | `0x141dd00d0` | §4.2 |
| `0x141debb60` | `CHeightPage::Serialize` | `0x141dd11e0`, `0x141dd2540` | `Downsampled` + `Deltas` |
| `0x141deb370` | `CHeightPage::SerializeDelta` | `0x141e17970`, `0x141e20ab0` | `Data{w,h,map}`, `ScaleFactor`, `QuantBits` |
| `0x141e26e40` | `ByteMap::Serialize` | `0x141deb370` | `width`, `height`, `map` |
| `0x141dd0700` | `CHeightPage::SerializeTintOrGrit` | `0x141dd6890` | 2D map + `QuantBits`-style tail |
| `0x141de1aa0` | `CTerrainMeshClusterTree::Setup` | `0x141dd5f60` | builds the level/chunk grid |
| `0x141de21d0` | `CTerrainMeshClusterTree::CollectNodes` | `0x141de1e90` | 5 633-byte node collector |
| `0x141de1e90` | `CTerrainMeshClusterTree::Cull` | `(virtual)` | frustum cull, `+0xf0` = 4-bit plane mask |
| `0x141de37e0` | `CTerrainMeshClusterTree::Serialize` | `0x141dd6890` | tags `NodeSizeWS`, `Levels` |
| `0x141de41e0` | `CTerrainNode::BindMaterial` | (virtual) | §6.2 |
| `0x141de6020` | `CTerrainBakeNode::BindMaterial` | (virtual) | §6.3 |
| `0x141dd4c40` | `CTerrainCompressNode::BindMaterial` | (virtual) | §6.4 |
| `0x141de8470` | `CTerrainGroundMaterial::Bind` | (virtual) | §6.5 |
| `0x141de8100` | `CTerrainBakeNode::Bake` | (virtual) | binds diffuse/spec/normal, dispatches `0x141e0f100` |

### 1.2 `CSessionTerrain` (source `SessionTerrain.cpp`)

| address | class::method | called-from | notes |
|---|---|---|---|
| `0x141dcd7b0` | `CSessionTerrain::CreateVegetateMask` | `0x14f415100`, `0x141c658d0` | §7.1 |
| `0x141dcd9d0` | `CSessionTerrain::DestroyVegetateMask` | `0x141dcd7b0`, `0x141dcc720` | |
| `0x141dccee0` | `CSessionTerrain::GetHeight(x,z)` | `0x141dcd420` | §4.1.3 |
| `0x141dccf90` | `CSessionTerrain::GetHeightEx(x,z)` | — | same, calls `0x141dd87c0` |
| `0x141dcd040` | `CSessionTerrain::GetNormal(x,z)` | — | analytic or island normal |
| `0x141dcd420` | `CSessionTerrain::BuildHeightTexture(rect)` | — | fills the session height texture, §4.1.4 |
| `0x141dcd2e0` | `CSessionTerrain::GetTintTexture` | — | single-island fast path |
| `0x141dcd350` | `CSessionTerrain::CheckMaterialsLoaded` | — | per-material texture vtable `+0x10` |
| `0x141dccb50` | `CSessionTerrain::RayCast` | — | per-island `0x141dd7fd0` |
| `0x141dcc720` | `CSessionTerrain::Release` | `0x141dcc8d0` | destroys islands + releases textures |
| `0x141dccad0` | `CSessionTerrain::FindIsland(x,z)` | `0x141dccee0`, `0x141dccf90`, `0x141dcd040` | linear scan over the island vector |

### 1.3 `CStreamedTexture`

| address | class::method | notes |
|---|---|---|
| `0x141dd0dc0` | `CStreamedTexture::UpdateBaseTextureData(rect,src)` | 8-byte texels, creates `L"IslandBaseTexture"`, D3D12 format `0x21` |

---

## 2. `CTerrainIsland` layout (size 0x6b8)

Derived from the ctor `0x141dd5980`, the dtor `0x141dd5d20` and the accessors. Offsets are
**bytes**.

```
+0x000  int        m_id                       (ctor: *param_1 = -1; ProcessSessionCreateEmptyIsland: *puVar9 = param_2)
+0x004  char       m_bMaterialsValid
+0x008  void*      m_pOwnerSession
+0x010  ...
+0x020  ...
+0x028  size_t     7                          (string cap of the +0x150 string)
+0x030  ...                                    (FUN_141dea710)
+0x044  float      m_worldToLocal[2][2]       (used by 0x141dd7fd0 / 0x141dcd040)
+0x050  float      m_localToWorldY[3]         (+0x50, +0x54, +0x58)
+0x05c  float      m_worldToLocalX[3]         (+0x5c, +0x60, +0x64)   <- island placement
+0x068  float      m_worldToLocalZ[3]         (+0x68, +0x6c, +0x70)
+0x0a4  int        m_sizeX                    (cells at LOD0)
+0x0a8  int        m_sizeZ
+0x0ac  int        ...
+0x0b0  float      m_unitScale                (world units per cell)
+0x0b4  int        ...
+0x0b8  int        m_nodeSizeCells
+0x0bc  int        m_nodeSizeCells2           (m_b4 / m_bc = number of nodes per axis)
+0x0c0  int        m_texSizeX                 (material-ID texture, /4 used)
+0x0c4  int        m_texSizeZ
+0x0cc  int        ...
+0x0d4  float      m_boundsMin[3]
+0x0e0  float      ...
+0x0e4  char       m_bHasTint
+0x0e8  char       ...
+0x0ec  char       m_bHasGritSlush
+0x0f0  uint       m_cullPlaneMask            (bit0..3 = frustum planes, read by 0x141de1e90)
+0x0f8  CTerrainMeshClusterTree  m_clusterTree (0x50 bytes: +0xf8 back-ptr, +0x108..+0x110 levels)
+0x148  vtable*    m_vtbl                     (0x1451fa460)
+0x150  std::string m_name                    ("CTerrainMeshClusterTree")
+0x180  int        ...
+0x1c8  vector<uint32>                      (per-node visibility/streaming)
+0x1e0  vector<...>
+0x1f8  int w; +0x1fc int h; +0x200 int count; +0x208 vector<8-byte>
+0x220  int w; +0x224 int h; +0x228 int count; +0x230 vector<0x10-byte>
+0x248  int w; +0x24c int h; +0x250 int count; +0x258 vector<8-byte>
+0x270  int w; +0x274 int h; +0x278 int count; +0x280 vector<int16>   <-- Heightmap
+0x298  void* vptr; +0x2a0; +0x2a4 int w; +0x2a8 int h; +0x2b0 void* data  <-- MaterialID/Alpha
+0x2b8  std::string m_materialSetFileName    ("data/config/engine/material_sets/terra_01.xml")
+0x2d8  vector<Material>  (0x120 bytes each)  <-- terra_01.xml materials
+0x2f0  int        m_groundTextureCount
+0x2f8  GroundTex[3]        (0x70 bytes each: 3 std::strings + 3 ints)
+0x318  GroundTexture[3]    (0x70 bytes each: 3 std::strings + 3 ints)  <-- GroundTextures
+0x448  std::string
+0x468  int; +0x46c int; +0x470 int
+0x478  std::string
+0x4a8  CTexture*  m_tintTex      ("TerrainIsland TintTex")
+0x4b0  CTexture*  m_gritTex      ("TerrainIsland GritTex")
+0x4b8  CTexture*  m_slushTex     ("TerrainIsland SlushTex")
+0x4c0  ChunkLevels m_normalMapLevels   (0xe0 bytes; SaveCTT root for "/normalmaps/")
+0x5a0  ChunkLevels m_tintMapLevels     (0xe0 bytes; SaveCTT root for "/tintmaps/")
+0x680  CTexture*  m_bakedTex[...]
```

`Material` (0x120 bytes, from `0x141ddb400` / `0x141dcd350` / `0x141dd9e30`):

```
+0x080  int        materialId            (matched against param_5 in AddGroundObject)
+0x084  int        bLoaded
+0x0d0  std::string name
+0x0e0  size_t     nameLen
+0x100  void*      textures[4]           (vtable+0x10 called on each in CheckMaterialsLoaded)
```

`ChunkLevels` (0xe0 bytes) / `Level` (0x50) / cell (0x90) — from `0x141dd00d0`, `0x141dcfa70`,
`0x141dcfae0`, `0x141dcf6f0`, `0x141de9ac0`:

```
ChunkLevels: +0x00 char m_bEnabled; +0x04 uint budget; +0x08 uint used;
             +0x10 std::list<Page*> jobList; +0x20 freelist; +0x48/0x30 arena; +0x50 count
Level (0x50):+0x00 int w; +0x04 int h; +0x10 Cell* cells; +0x28 int flagStride; +0x38 uint8* flags
Cell  (0x90):+0x00 ChunkLevels* owner
             +0x08 int x; +0x0c int y
             +0x10 int level; +0x14 int lod
             +0x18 char bVisible
             +0x38 void* tex0        (.dds resource)
             +0x40 void* tex1
             +0x48 void* tex2
             +0x50 void* cttBlob     (.ctt byte buffer)
             +0x58 CHeightPage* pages
             +0x88 char bQueued      (compression job queued)
```

Index math (proven, `0x141dcfa70` / `0x141dcfae0`):

```c
cell  = level->cells[ x + y * level->w ]          // cell stride 0x90
flags = level->flags[ x + y * level->flagStride ] // uint8, bit0 = present
```

---

## 3. `CSessionTerrain` layout

From `0x141dccee0`, `0x141dcd420`, `0x141dcd2e0`, `0x141dcc720`.

```
+0x008  int        m_sizeX            (world units, >>1 used as centre)
+0x00c  int        m_sizeZ
+0x010  vector<CTerrainIsland*>  m_islands      (+0x10 begin, +0x18 end)
+0x050  int        m_texW             (height texture, 2 texels / world unit)
+0x054  int        m_texH
+0x058  int        m_texCount
+0x060  vector<float> m_heightTexData          <-- session height texture source
+0x078  CTexture*  m_pVegetateMask
+0x080  CTexture*  m_pHeightTexture
+0x088  CTexture*  m_pTintTexture
+0x090  CTexture*  m_pGritMapTexture
+0x098  CTexture*  m_pSlushMapTexture
+0x0a0  char       m_bAnalytic        (no island: flat plane)
+0x0a4  float      m_analyticScale
+0x0a8  float      m_analyticSkewX
+0x0ac  float      m_analyticSkewZ
```

`m_pHeightTexture` / `m_pTintTexture` / `m_pGritMapTexture` / `m_pSlushMapTexture` are exactly
the four names from the `CSessionTerrain` log strings; the +0x80/+0x88/+0x90/+0x98 assignment
order is confirmed by `0x141dcd2e0` (returns `+0x88` as the tint texture when the fast path is
not taken) and by the release order in `0x141dcc720`.

---

## 4. THE HEIGHT SAMPLER

### 4.1 CPU height query chain (this is the sampler that actually exists)

```
CSessionTerrain::BuildHeightTexture  0x141dcd420     (fills the session float texture)
  └─ CSessionTerrain::GetHeight      0x141dccee0
       ├─ (m_bAnalytic) -> closed-form plane
       └─ FindIsland                 0x141dccad0
            └─ CTerrainIsland::GetHeight   0x141dd8730   <-- int16 heightmap sampler
                 └─ (map empty) CTerrainIsland::GetHeightWithRaycast 0x141dd8a00
                        └─ RayCast 0x141dd7df0 -> RayCastNode 0x141dd7fd0
```

#### 4.1.1 `CTerrainIsland::GetHeight` — `0x141dd8730` (verbatim)

```c
float FUN_141dd8730(longlong param_1, float param_2, float param_3)   // (this, x, y)
{
  if (*(int *)(param_1 + 0x278) == 0) {          // m_heightmap.count == 0
    return DAT_14550e26c;                        // == -12.0f  (ocean floor)
  }
  iVar1 = *(int *)(param_1 + 0x270) + -1;        // w-1
  iVar3 = (int)(param_2 + param_2 + DAT_14550d700);   // (int)(2*x + 0.5f)   DAT_14550d700 == 0.5f
  iVar4 = (int)(param_3 + param_3 + DAT_14550d700);   // (int)(2*y + 0.5f)
  iVar2 = 0;
  if (-1 < iVar3) iVar2 = iVar3;
  if (iVar2 < iVar1) iVar1 = iVar2;              // ix = clamp(ix, 0, w-1)
  iVar3 = *(int *)(param_1 + 0x274) + -1;        // h-1
  iVar2 = 0;
  if (-1 < iVar4) iVar2 = iVar4;
  if (iVar2 < iVar3) iVar3 = iVar2;              // iy = clamp(iy, 0, h-1)
  return (float)(int)*(short *)(*(longlong *)(param_1 + 0x280) +
                               (longlong)(*(int *)(param_1 + 0x270) * iVar3 + iVar1) * 2)
         * DAT_14550d480;                        // * 1/256  (DAT_14550d480 == 0x3b800000)
}
```

**Exact index math / interpolation / clamping**

| item | value |
|---|---|
| texel centre | `(int)(x*2 + 0.5f)` — truncation toward zero after `+0.5`, i.e. round-half-up for `x>=0` |
| texel per world unit | **2** (so texel size = 0.5 world units) |
| x clamp | `ix = min(max((int)(2x+0.5), 0), w-1)` |
| y clamp | `iy = min(max((int)(2y+0.5), 0), h-1)` |
| index | `idx = w*iy + ix` (row-major, x fastest) |
| storage | `int16`, **1/256 world units** (`raw * 0.00390625f`) |
| interpolation | **none — nearest neighbour** (single tap, no bilinear) |
| empty map | returns `-12.0f` |
| world→island | the caller supplies *island-local* coordinates; the session layer applies the island's affine transform (see 4.1.3) |

Heightmap dimensions (`0x141dd9320`, `SetHeightmapBlock`):

```c
iVar13 = (int)((float)*(uint *)(this + 0xa4) * *(float *)(this + 0xb0)) * 2 + 1;  // 2*sizeX*unitScale + 1
iVar8  = (int)((float)*(uint *)(this + 0xa8) * *(float *)(this + 0xb0)) * 2 + 1;
```

so the map is `(2·cellsX·unitScale + 1) × (2·cellsZ·unitScale + 1)` int16 — one extra row/column
so that the last world coordinate maps inside the array.

#### 4.1.2 `0x141dd87c0` — the second accessor (arithmetic NOT recovered)

120 bytes, same guard (`+0x278 == 0` → return), then two calls to `0x144c0af48` and no `return`
statement in Ghidra's output. Call sites treat the **XMM0** result as a height
(`0x141dd8b50` and `0x141dccf90` both do `(float)FUN_141dd87c0(...)`), so it is the second
heightmap accessor (the one used for gradient/normal estimation and for the `GetHeightEx` path).
Ghidra did not recover the arithmetic — see NOT FOUND #1.

#### 4.1.3 `CSessionTerrain::GetHeight` — `0x141dccee0` (verbatim)

```c
float FUN_141dccee0(longlong param_1, float param_2, float param_3)   // (this, worldX, worldZ)
{
  if (*(char *)(param_1 + 0xa0) != '\0') {                 // m_bAnalytic
    return ((param_2 - (float)(*(uint *)(param_1 + 8)  >> 1)) * *(float *)(param_1 + 0xac) -
            (param_3 - (float)(*(uint *)(param_1 + 0xc)  >> 1)) * *(float *)(param_1 + 0xa8))
           * *(float *)(param_1 + 0xa4);
  }
  lVar1 = FUN_141dccad0(param_2, CONCAT44(param_3, param_2));   // FindIsland(x,z)
  if (lVar1 == 0) return DAT_14550e26c;                        // -12.0f
  return (float)FUN_141dd8730(
      lVar1,
      param_2 * *(float *)(lVar1 + 0x5c) + param_3 * *(float *)(lVar1 + 0x60) + *(float *)(lVar1 + 0x64),
      param_2 * *(float *)(lVar1 + 0x68) + param_3 * *(float *)(lVar1 + 0x6c) + *(float *)(lVar1 + 0x70));
}
```

The island transform is stored **inside the island object** at `+0x44..+0x70` as two 2×2 blocks
plus a translation (`+0x64`, `+0x70`) and a third row (`+0x50`, `+0x54`, `+0x58`):

```
localX = worldX*M[0x5c] + worldZ*M[0x60] + M[0x64]
localZ = worldX*M[0x68] + worldZ*M[0x6c] + M[0x70]
worldY = localZ*M[0x54] + localX*M[0x50] + M[0x58]      // used by the ray-cast path
```

`FindIsland` (`0x141dccad0`, 120 bytes) is a linear scan of `m_islands` with a per-island
world-space AABB test; the result is the `CTerrainIsland*`.

#### 4.1.4 `CSessionTerrain::BuildHeightTexture` — `0x141dcd420` (the bulk sampler)

The session height texture is a **float** texture, **2 texels per world unit**:

```c
iVar8 = *(int *)(this + 0xc) * 2;     // texH = sizeZ*2
iVar3 = *(int *)(this + 8) * 2;       // texW = sizeX*2
// resize vector<float> at +0x60 preserving the overlapping top-left corner
*(this + 0x50) = texW;  *(this + 0x54) = texH;  *(this + 0x58) = texW*texH;

for (iy = y0*2; iy < y1*2; iy++) {
  for (ix = x0*2; ix < x1*2; ix++) {
    data[iy*texW + ix] = GetHeight(this, (float)ix * 0.5f, (float)iy * 0.5f);   // DAT_14550d700 = 0.5f
  }
}
FUN_141dce140(this, &rect);          // upload to m_pHeightTexture (+0x80)
```

So: **`texel (ix,iy) ↔ world (ix/2, iy/2)`**, exactly the inverse of the island sampler's
`ix = round(2x)`.

#### 4.1.5 Ray-cast fallback

`0x141dd8a00` (`GetHeightWithRaycast`) tries three rays at `y = 256.0f` (`DAT_14550de70`),
direction `(0,-1,0)` (`DAT_14550e1b0 = -1.0f`), from `(x, z)`, then `(x+0.1, z+0.1)`, then
`(x-0.1, z-0.1)` (`DAT_14550d580 = 0.1f`). It returns `-12.0f` if all three miss.

`0x141dd7fd0` walks the cluster tree recursively:

```c
// node array: stride 0x30, children pointer at node+0x28 (uint32 count at +0x18/+0x1c)
iVar = *(uint *)(lVar18 + 0x18 + uVar10*0x28);        // child count X
if (iVar <= x) return 1;
if (*(uint *)(lVar18 + 0x1c + uVar10*0x28) <= y) return 1;
lVar18 = (longlong)(int)(iVar * y + x) * 0x30 + *(longlong *)(lVar18 + uVar10*0x28);

// leaf: +0x18 = mesh, +0x28/+0x2a = int16 min/max heights, +0x2c = packed AABB
fVar31 = (float)(uint)(*(int *)(this + 0x100) << lod);      // NodeSizeWS << level
fVar28 = (float)(uint)(*(int *)(this + 0x100) << ((uVar15 >> 0x16) & 0xf));
fVar22 = (float)(uVar15 & 0x7ff)        * fVar28;           // minX
fVar24 = (float)(uVar15 >> 0xb & 0x7ff) * fVar28;           // minZ
// slab test against [minX..minX+fVar28] x [minY..maxY] x [minZ..minZ+fVar28]
// then for every triangle of the mesh: FUN_1411a5640(origin,dir,v0,v1,v2,&t,&bary)
```

Terrain vertex decoding used here (matches the shader `UNPACK_POSITION`):

```
posX = (uint16)(vert + 0x00) * *(float *)(this + 0xb0)     // unitScale
posY = (uint16)(vert + 0x02) * (1/256) - 128.0f            // DAT_14550d480, DAT_14550de08 == 0x43000000
posZ = (uint16)(vert + 0x04) * *(float *)(this + 0xb0)
```

`0x141dd8b50` (`GetNormal`) does a 4-tap central difference with `eps = DAT_14550d604 = 0.2f`
and normalises.

### 4.2 The height-page pyramid: `.ctt` decode (ground truth, re-verified)

`CHeightPage::DeserializeCTT` — `0x141dd11e0` — called from `0x141dcf910`
(`ChunkLoadCTT`, which checks the 4-byte magic `0x5454435f` = `"_CTT"` in the blob at
`cell+0x38` and passes `cell+0x58` as the target object).

Object layout produced by the loader (this is the structure the task description refers to):

```
CHeightPage (>= 0x90 bytes)
+0x00  ...
+0x08  int w0            (page width,  full resolution)
+0x0c  int h0
+0x10  int level / log2
+0x18  char
+0x38  resource*         (baked normal)
+0x40  resource*
+0x48  resource*
+0x50  void* cttBlob
+0x58  vector<PageA> Pages      begin +0x58 / end +0x60 / cap +0x68
+0x70  float  ScaleFactor[3]
+0x7c  uint32 QuantBits[3]
+0x88  char   bCompressQueued
```

`PageA` = **0x28 bytes**:

```c
struct PageA {
  int                  w;       // +0x00
  int                  h;       // +0x04
  int                  count;   // +0x08  (w*h, set by the 2D-array serializer)
  /* 4 bytes pad */
  std::vector<uint16>  data;    // +0x10 begin / +0x18 end / +0x20 cap
};
```

`Delta` = **0x30 bytes** (`0x141deb370` + `0x141e26e40`):

```c
struct Delta {
  int                 w;            // +0x00   tag from DAT_14509636c
  int                 h;            // +0x04   tag from DAT_14512aaac
  int                 count;        // +0x08   = w*h (written on read)
  /* 4 bytes pad */
  std::vector<uint8>  map;          // +0x10   tag from DAT_145202ba4 ("Data")
  float               ScaleFactor;  // +0x28
  uint32              QuantBits;    // +0x2c   FileDb field "QuantBits", default 8
};
```

Verbatim core of the loader (the part that builds `Pages`, `ScaleFactor`, `QuantBits`):

```c
uVar10 = (lStack_138 - lStack_140) / 0x30;              // number of Delta levels
if (2 < uVar10) {
  FUN_141e069c0(param_1 + 0x58, uVar10 + 1);            // Pages.resize(nLevels+1)
  *(param_1 + 0x70) = 0; *(param_1 + 0x78) = 0; *(param_1 + 0x80) = 0;   // ScaleFactor/QuantBits = 0
  lVar19 = *(param_1 + 0x60);                           // Pages.end
  piVar18 = (int *)(lVar19 + -0x28);                    // &Pages.back()
  // (a) crop Pages.back() to the Downsampled dims, then
  // (b) overwrite its data with the Downsampled int16 vector (lStack_158)
  ...
  for (k = 0; k < 3; k++) {                             // 3 delta levels
      // Pages[k].data[i] = (uint16)delta[k].map[i] << 8
      *(ushort *)(Pages[k].data + i*2) = (ushort)*(byte *)(delta[k].map + i) << 8;
      ScaleFactor[k] = delta[k].ScaleFactor;            // -> param_1 + 0x70 + 4k
      QuantBits[k]   = delta[k].QuantBits;              // -> param_1 + 0x7c + 4k
  }
}
```

Only levels `> 2` are accepted (`if (2 < uVar10)`), i.e. **exactly 3 delta levels + 1 base page**.

`.ctt` byte layout as re-verified:

```
Downsampled : int16[w0>>3][h0>>3]   (raw, no shift)
Deltas[3]   : each = { int32 w, int32 h, uint8 map[w*h], float ScaleFactor, int32 QuantBits }
Pages[0]    : uint16[ delta[0].w * delta[0].h ]  = map<<8   (full resolution)
Pages[1]    : uint16[ ... ]                                 (half)
Pages[2]    : uint16[ ... ]                                 (quarter)
Pages[3]    : int16 [ downsampled ]                          (eighth, raw)
```

Empirically verified reconstruction (given as ground truth, not re-derived):

```
fine_raw = -32768
         + upsample(Downsampled)
         + Σ_levels (delta_byte - 2^(QuantBits-1)) * ScaleFactor / 2^QuantBits
   in 1/256 world units, levels applied coarsest-first (delta[2] -> delta[1] -> delta[0])
QuantBits defaults to 8
page origin = (pageX*PageSize - HeightPageBorderTexels, pageY*PageSize - HeightPageBorderTexels)
```

The writer `0x141dd2540` is the exact inverse (same `Deltas`/`Downsampled` order), and
`0x141dd00d0` chooses `.dds` vs `.ctt` per cell depending on `ChunkLevels::m_bEnabled`
(`this+0x65`), formatting the name as `"%ls%d/%d%s%d%s"` (level, x, "/", y, ext).

### 4.3 Page → GPU texture upload: `0x141dd41c0` (verbatim, noise trimmed)

```c
undefined8 FUN_141dd41c0(ctx, longlong cell, longlong *pagesVec)   // (renderCtx, cell, &cell->Pages)
{
  if (cell == 0) return 0;
  PageA *begin = pagesVec->begin, *end = pagesVec->end;
  if (begin == end) return 0;
  uint w0 = begin->w, h0 = begin->h;
  uint numLevels = (end - begin) / 0x28;
  /* the destination texture must already match */
  if (w0 != (tex->+0xac & 0xffff)) return 0;
  if (h0 != (tex->+0xac >> 16))    return 0;
  if (numLevels != (tex->+0xb8 & 0x3ff)) return 0;

  for (uint k = 0; k < numLevels; k++) {
      uint lw = w0 >> k, lh = h0 >> k;
      Tex *sub = CreateUploadTexture(k, &rowPitch, lw, lh);       // 0x141dd56b0
      if (!sub || !rowPitch) return 0;
      for (uint y = 0; y < lh; y++)
          memcpy(rowPitch*y + subData,
                 Pages[k].data + (y * Pages[k].w) * 2,            // uint16 rows
                 lw * 2);
      sub->Unlock();                                              // vtable +0xb8
      device->CopyTextureSubresource(tex, cell, k, 0, sub, 0, 0, 1); // vtable +0x158
  }
  return 1;
}
```

**This is the only reader of the `uint16` page arrays.** Note `Pages[k].w == w0 >> k`
(page `k` is mip `k`), and the copy is `2 * (w0>>k)` bytes per row — a raw 16-bit texel copy,
no conversion.

### 4.4 The pages are destroyed right after upload — `0x141dd1b30`

```c
void FUN_141dd1b30(longlong mgr, longlong cell, ...)
{
  puVar1 = *(undefined4 **)(cell + 0x58);          // Pages.begin
  if (puVar1 != *(undefined4 **)(cell + 0x60)) {
    uVar8  = *puVar1;                              // Pages[0].w
    uVar3  = (end - begin) / 0x28;                 // numLevels
    if (*(char *)(mgr + 0x6c) == '\0')             // mode flag clear:
        lVar5 = FUN_141dd4a00(ctx, uVar8, puVar1[1], uVar3);      // cached texture lookup
    else                                          // mode flag set:
        lVar5 = (FUN_141dd5580(uVar8, cell+0x50, uVar8, puVar1[1], uVar3, 0x11), *(cell+0x50));

    if (lVar5 && FUN_141dd41c0(uVar8, lVar5, cell + 0x58)) {       // upload pages
        /* --- free every PageA.data and clear the vector --- */
        for (PageA *p = Pages.begin; p != Pages.end; p += 0x28)
            FUN_14009d580(p + 0x10);                                // vector<uint16>::~vector
        Pages.end = Pages.begin;                                    // 0x141e07770 / 0x141e07880
        /* --- then build the compressed mip chain --- */
        lVar6 = FUN_141dd3ae0(ctx, lVar5, cell + 0x70);             // ScaleFactor/QuantBits
        fVar9 = (float)(*(int *)(mgr + 0x5c) << (*(uint *)(cell + 0x10) & 0x1f)) * *(float *)(mgr + 0x58);
        if (*(mgr + 0x40)) {
            FUN_141dd3e00(ctx, cell, lVar6);
            FUN_141dd4610(ctx, cell, lVar6, *(float *)(mgr + 0x58), ..., fVar9, *(mgr + 0x40));
            FUN_141dd43f0(ctx, cell, lVar5, cell + 0x70);
        }
    }
  }
}
```

### 4.5 `ScaleFactor` / `QuantBits` are shader constants only — `0x141dd3ae0`

```c
*(undefined4 *)(this + 0x80) = param_3[0];   // ScaleFactor[0]
*(undefined4 *)(this + 0x90) = param_3[1];   // ScaleFactor[1]
*(undefined4 *)(this + 0xa0) = param_3[2];   // ScaleFactor[2]
*(undefined4 *)(this + 0xb0) = param_3[3];   // QuantBits[0]
*(undefined4 *)(this + 0xc0) = param_3[4];   // QuantBits[1]
*(undefined4 *)(this + 0xd0) = param_3[5];   // QuantBits[2]
```

`param_3` is `cell + 0x70`, i.e. `ScaleFactor[3]` immediately followed by `QuantBits[3]`
(0x70 + 12 = 0x7c). The 6 values are then bound as the `cbTerrainCompress` constant buffer for
GPU technique 4 (once) and technique 5 (per level, `for (uVar6 = 2; uVar6 >= 0; uVar6--)`),
with the page texture at subresource `uVar6` and the target at `uVar6+1`.

### 4.6 Conclusion — **there is no CPU sampler over the page pyramid**

Evidence, all negative and all reproducible:

1. The only CPU height sampler in the terrain module is `0x141dd8730`, and it reads the
   **int16** `Heightmap` at `this+0x270`, not `Pages`. Its resolution is 2 texels/unit,
   nearest-neighbour, ×1/256.
2. The `Pages` vector's *only* readers are `0x141dd11e0` (loader), `0x141dd2540` (writer) and
   `0x141dd41c0` (GPU upload). Nothing else in `0x141dc0000..0x141e40000` touches it.
3. `0x141dd1b30` **frees every `PageA::data` immediately after the upload** and sets
   `Pages.end = Pages.begin`, so after streaming in there is no CPU copy left to sample.
4. `ScaleFactor`/`QuantBits` are only read to fill `cbTerrainCompress` (§4.5).
5. A full-image byte scan for every `mov r32,[reg+0x7c]` encoding (`8b417c 8b437c 8b457c
   8b487c 8b507c`, plus `8b467c/8b477c/8b497c/8b4a7c/8b4d7c/8b4e7c/8b4f7c/8b517c/8b527c/8b537c/
   8b557c/8b567c/8b577c`) found **no** reader inside the terrain range — the only hits are
   `0x141ee6030`, `0x141e3dc80`, `0x141eaceb0`, `0x141ee3200`, `0x141ee7980`, all unrelated.
   Likewise `movss xmm,[reg+0x70]` hits only `0x141de8100` (the bake node, §6.3) and
   `0x141e5fc20`, neither of which is a page sampler.

Therefore the pyramid is **sampled on the GPU**. The shader side (already documented in
`..\..\archive\testings\RD3D-CLASSES.md`) is the sampler:

```
cHeightPageTex                 (the texture filled by 0x141dd41c0)
cTrnHeightPageUVFactor         // world -> page-texture UV scale
cTrnHeightPageUVOffset         // page origin offset, includes HeightPageBorderTexels
cTrnUnitScale                  // world units per cell
UNPACK_POSITION(v)  (v * float3(cTrnUnitScale, 1.0/256.0, cTrnUnitScale) + float3(0, -128, 0))
```

The CPU-side world→texel mapping for the *page* texture is nevertheless recoverable from
`0x141dd1b30`:

```
texelSizeWorld(level) = (float)(PageSizeCells << level) * unitScale        // mgr+0x5c, mgr+0x58
```

i.e. level `k` covers `PageSizeCells << k` cells, and the page origin is
`(pageX*PageSize - HeightPageBorderTexels, pageY*PageSize - HeightPageBorderTexels)` per the
already-proven convention.

---

## 5. Material binding — `data/config/engine/material_sets/terra_01.xml`

### 5.1 Loading (`0x141ddb400`, `CTerrainIsland::LoadMaterialSet`)

Called from `CTerrainIsland::Init` right after `FUN_14004e6a0(this+0x2b8, "data/config/engine/
material_sets/terra_01.xml")`.

```c
if (*(longlong *)(this + 0x2c8) != 0) {                     // material set present
    FUN_141d0a6d0(&parsed);
    if (FUN_141d0b460(this + 0x2b8, &entries)) {             // XML -> vector<Entry 0x80>
        *(int *)(this + 0x2f0) = (int)parsed;                // ground-texture count
        // copy 3 x 0x70 "ground texture" descriptors to this + 0x318
        for (k = 0; k < 3; k++) { copy 3 strings + 3 ints; }
        // copy two extra strings/ints
        *(this + 0x448) = <string>;  *(this + 0x468/0x46c/0x470) = <3 ints>;
        *(this + 0x478) = <string>;
        for (entry : entries) {                                  // material list
            FUN_1443d648c(dst, entry, 0x20, 4, ...);             // 0x120-byte material
            FUN_141d75a30(dst + 0x80, &tmp);                     // sub-struct at +0x80
            *(dst + 0x100..0x118) = 4 texture pointers;
            push_back(this + 0x2d8, dst);
        }
    }
}
```

Result: `this+0x2d8` = `vector<Material>` (0x120 bytes each), `this+0x318` = 3 × 0xe0 ground
texture descriptors, `this+0x2f0` = ground texture count.

### 5.2 `CTerrainNode::BindMaterial` — `0x141de41e0`

Generic binder pattern (identical in all five binders):

```c
// 1. search the material's *grouped* parameter list
for (g = mat->groups.begin; g != mat->groups.end; ++g)
    for (p = (*g)->params.begin; p != (*g)->params.end; ++p)
        if (FUN_14004e920((*p) + 8, name) == 0) { result = *p; goto found; }
// 2. search the *flat* parameter list
for (p = mat->params.begin; p != mat->params.end; ++p)
    if (FUN_14004e920((*p) + 8, name) == 0) { result = *p; goto found; }
// 3. default
result = FUN_141e676e0();                 // white/default texture
// (for constant buffers: 3rd list = mat+0xf0..0xf8, default = 0)
```

`mat` = `param_2`, with `+0x108..+0x110` = groups, `+0x138..+0x140` = flat params,
`+0xd8..+0xe0` = constant buffers, `+0xf0..+0xf8` = a third constant list, `+0x150` = bool
"material compiled".

| slot (this+) | parameter name | kind |
|---|---|---|
| `+0x18` | `cbTerrainRenderParams` | constant buffer |
| `+0x20` | `cTerrainSubSurfaceTex` | texture |
| `+0x28` | `cTerrainVegetateDiffTex` | texture |
| `+0x88` | `cbTerrainNode` | constant buffer |
| `+0x90` | `cBakedDiffTexArray` | texture |
| `+0x98` | `cBakedHeightTexArray` | texture |
| `+0xa0` | `cBakedSpecTexArray` | texture |
| `+0xa8` | `cBakedNormalTexArray` | texture |
| `+0xb0` | `cNodeNormalMap` | texture |
| `+0xb8` | `cNodeTintMap` | texture |
| `+0xc0` | `cNodeHeightMap` | texture |
| `+0xc8` | `cNodeGranularityMap` | texture |
| `+0x10` | `m_bValid` | bool — `+0x20/+0x28/+0x18` all non-null |
| `+0x80` | `m_bTexturesValid` | bool — `+0x90..+0xc8` and `+0x88` all non-null |

### 5.3 `CTerrainBakeNode::BindMaterial` — `0x141de6020`

| slot (this+) | parameter name | kind |
|---|---|---|
| `+0x18` | `cbTerrainBaking` | constant buffer (`FUN_141cdd430`) |
| `+0x20` | `cDiffuseTexture` | texture |
| `+0x28` | `cHeightTexture` | texture |
| `+0x30` | `cSpecTexture` | texture |
| `+0x38` | `cNormalTexture` | texture |
| `+0x40` | `cGritBakedNormalTexture` | texture |
| `+0x48` | `cNormalPageTex` | texture |
| `+0x50` | `cHeightPageTex` | texture |
| `+0x58` | `cMipGenDiffuseTexture` | texture |
| `+0x60` | `cMipGenHeightTexture` | texture |
| `+0x68` | `cMipGenGlossTexture` | texture |
| `+0x70` | `cMipGenNormalTexture` | texture |
| `+0x78` | `cCompressSrcTex` | texture |
| `+0x80` | `cCompressDstTex` | texture |
| `+0x88` | `cMaterialIDTex` | texture |
| `+0x90` | `cMaterialAlphaTex` | texture |
| `+0x10` | `m_bValid` | bool — **all 16** non-null |

Note the bitmap order: the object stores them contiguously `+0x20 … +0x90`, i.e. exactly the
order the task lists them.

### 5.4 `CTerrainCompressNode::BindMaterial` — `0x141dd4c40`

| slot | parameter name |
|---|---|
| `+0x20` | `cSrc1` |
| `+0x28` | `cSrc2` |
| `+0x30` | `cSrc3` |
| `+0x38` | `cSessionTerrainHeightTex` |
| `+0x40` | `cDstFloat` |
| `+0x48` | `cDstUnorm` |
| `+0x50` | `cDstNormal` |
| `+0x58` | `cDstCompressedNormal` |
| `+0x18` | `cbTerrainCompress` |

`cSessionTerrainHeightTex` is the `CSessionTerrain::m_pHeightTexture` (+0x80) produced by
`BuildHeightTexture` — i.e. the **session float height texture is the compression source**, and
the page texture is the destination.

### 5.5 `CTerrainGroundMaterial::Bind` — `0x141de8470`

Per-ground-texture (from the 3 × 0xe0 block at `this+0x318`):

| parameter name | meaning |
|---|---|
| `NORMAL_ENABLED` | bool/int |
| `HEIGHT_MAP_ENABLED` | bool/int |
| `ICE_SNOW_ENABLED` | bool/int |
| `ARCTIC_SHADING_ENABLED` | bool/int |
| `cDiffuseColor` | float4 |
| `Color` | float4 |
| `cDiffuseOpacity` | float |
| `cGlossinessFactor` | float |
| `cHeightFactor` | float |
| `cIcyness` | float |
| `cSnowness` | float |
| `cModelDiffTex` | texture |
| `cModelNormalTex` | texture |
| `cHeightMap` | texture |

### 5.6 `CTerrainBakeNode::Bake` — `0x141de8100`

```c
if (desc->flags & 1) {
    this->+0x168 = desc->byte[0xb];                 // material index
    this->+0x16c = desc->qword[7];
    this->+0x174 = desc->dword[8];
    this->+0x180/0x184/0x188/0x18c/0x190 = desc->floats[0x44,0x48,0x4c,0x50,0x54]
    this->+0x124 = this->+0x220;                    // material-ID texture dims
    this->+0x178 = this->+0x1f8;
    (*this->+0x20)->vtbl[2](tex, desc->qword[4], 0,0,0xff,0);   // cDiffuseTexture
    (*this->+0x38)->vtbl[2](tex, desc->qword[5], 0,0,0xff,0);   // cNormalTexture
    (*this->+0x28)->vtbl[2](tex, desc->qword[6], 0,0,0xff,0);   // cSpecTexture
    for (node in desc->nodes) {
        this->+0x128 .. +0x164 = node->mat[4x4] (node+0x60..0x9c);   // 16 floats
        FUN_141e0f100(this->+0x18, this->+0x10);                      // dispatch cbTerrainBaking
        ...
    }
}
```

### 5.7 Material IDs / alphas → lookup

* `terra_01.xml` gives the material table (`vector<Material>` at `+0x2d8`, `materialId` at
  `+0x80`); `CTerrainIsland::AddGroundObject` (`0x141dd9e30`) resolves a `materialId` to a
  material and copies its name into the ground-object record, and copies
  `PositionsXZ`/`RotationsY`/`Coverages` (0xc-byte elements: 2 × int16 position, 2 × uint8
  normal, …) into per-node arrays.
* The packed 5-bit IDs/alphas from `MaterialIDs2`/`MaterialAlphas2` are packed into the
  8-byte-per-texel base texture `L"IslandBaseTexture"` (format `0x21`, i.e. two 32-bit
  channels) by `CStreamedTexture::UpdateBaseTextureData` (`0x141dd0dc0`), and the shader unpacks
  them (`matIDsPart1.x = packed & 31; .y = (packed >> 5) & 31; …`, `alphas/31.0`).
* `cMaterialIDTex` / `cMaterialAlphaTex` (bake node `+0x88` / `+0x90`) are the GPU-side
  counterparts consumed by the bake passes.

---

## 6. Vegetation, grit, slush, tint

### 6.1 `CSessionTerrain::CreateVegetateMask` — `0x141dcd7b0` (verbatim, noise trimmed)

```c
ulonglong FUN_141dcd7b0(longlong this, longlong *desc)
{
  FUN_141dcd9d0();                                        // DestroyVegetateMask() first
  uStack_a8 = *(undefined8 *)(this + 8);                   // session sizeX/Z
  puStack_a0 = (undefined1 *)*desc;                        // desc->w/h
  uStackX_8 = FUN_1443d5968(0x10f0);                       // 4336-byte texture object
  uVar7 = FUN_141daf9a0(uStackX_8);                        // CTexture::CTexture
  *(undefined8 *)(this + 0x78) = uVar7;                    // m_pVegetateMask
  FUN_140051850(auStack_58, L"TerrainVegetateMask");       // debug name
  cVar5 = FUN_141dafaf0(uVar7, &uStack_a8);                // create + upload
  uVar8 = FUN_14004ee50(auStack_58);
  if (cVar5 != '\0') goto done;                            // success
  /* ---- failure path: engine log record ---- */
  *(char **)(log + 0xa8) = "D:\\Projects\\Anno7\\Source\\Components\\RenderEngine\\Common\\Terrain\\SessionTerrain.cpp";
  *(undefined4 *)(log + 0xb0) = 0x2c2;                     // line 706
  *(char **)(log + 0xa0) = "rd3d::CSessionTerrain::CreateVegetateMask";
  *(undefined4 *)(log + 0x98) = 3;                         // severity 3
  FUN_14006c490(log, &msg, FUN_140159d10(&uStack_88, &DAT_145201560, &uStack_a8));
  // DAT_145201560 = "Failed creating vegetate mask!"
done:
  return uVar8 & 0xffffffffffffff00;
}
```

`m_pVegetateMask` = `CSessionTerrain+0x78`; the texture is `L"TerrainVegetateMask"`,
allocated as a 0x10f0-byte `CTexture`, created by `CTexture::Create(desc)` `0x141dafaf0`.
There is no CPU-side mask generation in this function — the mask texture is created and then
filled by the renderer (out of scope).

### 6.2 Tint / grit / slush

* `CTerrainIsland::Init` (`0x141dd5f60`) creates the three island textures
  `L"TerrainIsland TintTex"` (`+0x4a8`), `L"TerrainIsland GritTex"` (`+0x4b0`),
  `L"TerrainIsland SlushTex"` (`+0x4b8`) only when `this+0xec` (`m_bHasGritSlush`) is set, and
  fails `Init` if any is null.
* They are bound to the terrain node as `cNodeTintMap` (`+0xb8`) and to the bake node via the
  page textures; the granularity/grit goes through `cNodeGranularityMap` (`+0xc8`).
* The per-island maps are serialized as `Tints`, `GritMap`, `TintsMap`, `GritMap2`, `SlushMap`,
  `ActiveMap` (tags confirmed inside `SerializeBinary`).
* `CSessionTerrain` keeps session-wide copies at `+0x88` (tint), `+0x90` (grit), `+0x98`
  (slush); `0x141dcd2e0` returns `+0x4a8` (the single island's `TintTex`) when there is exactly
  one island, otherwise `+0x88`.
* `0x141dcd350` (`CheckMaterialsLoaded`) walks every island's material list and calls
  `vtbl[2]` on the 4 texture pointers at `material+0x100`, caching the result in
  `material+0x84` / `island+0x04`.

### 6.3 Where the grit/slush/tint bytes are consumed

They are consumed **on the GPU only**. The `0x90`-byte chunk cells hold the streamed texture
resources at `+0x38/+0x40/+0x48`, and `ChunkLevels` for `"/normalmaps/"` and `"/tintmaps/"` are
stored at `CTerrainIsland+0x4c0` and `+0x5a0`. No CPU function in the terrain module reads the
tint/grit/slush texel data (only the texture *objects* are passed around).

---

## 7. Water on terrain — `WaterInfos` / `WaterFlow`

`WaterInfos` and `WaterFlow` exist as FileDB tag literals, and **only** in
`FUN_141dbeeb0` (the island data resource serializer; `__FILE__`
`...\Common\Session\Session.cpp`, log tag `rd3d::CSession::ProcessResource`). That function
calls `CTerrainIsland::SerializeBinary` (`0x141dd6890`) at `0x141dbefac`.

* **No function in `0x141dc0000..0x141e40000` references either tag.** The terrain renderer
  never reads the 64×64 × 2 × int16 water grid.
* `CTerrainIsland::SerializeBinary`'s own tag list (verbatim `STR:` set) is:
  `Terrain`, `Version`, `MaterialSetFileName`, `MaterialIDs2`, `MaterialAlphas2`, `TintsMap`,
  `GritMap2`, `SlushMap`, `ActiveMap`, `Tints`, `GritMap`, `AllNormalMapLevels`,
  `TintMapLevels`, `CoarseHeightMap` — **no `WaterInfos`, no `WaterFlow`, no `Heightmap`,
  no `Deltas`/`Downsampled`** (those are written by the nested
  `CHeightPage::Serialize` / `ByteMap::Serialize` calls, which is why they do not appear as
  top-level tags).
* Consumption of `WaterInfos`/`WaterFlow` therefore happens in the water renderer / inland-water
  module (out of this scope) — see NOT FOUND #6.

---

## 8. Constants resolved in the binary

| symbol | address | value | use |
|---|---|---|---|
| `DAT_14550d480` | `0x14550d480` | `0.00390625f` (1/256) | int16 height → world units |
| `DAT_14550d700` | `0x14550d700` | `0.5f` | texel rounding, world↔texel |
| `DAT_14550d868` | `0x14550d868` | `1.0f` | normalise / reciprocal |
| `DAT_14550de08` | `0x14550de08` | `128.0f` | vertex Y bias (`UNPACK_POSITION`) |
| `DAT_14550de70` | `0x14550de70` | `256.0f` | ray-cast start height |
| `DAT_14550e1b0` | `0x14550e1b0` | `-1.0f` | ray-cast direction Y |
| `DAT_14550e26c` | `0x14550e26c` | `-12.0f` | "no terrain" height (ocean floor) |
| `DAT_14550e03c` | `0x14550e03c` | `FLT_MAX` | "no hit" sentinel |
| `DAT_14550d580` | `0x14550d580` | `0.1f` | ray-cast retry offset |
| `DAT_14550d604` | `0x14550d604` | `0.2f` | normal finite-difference step |
| `DAT_14550d694` | `0x14550d694` | `0.4f` | normal cross-product term |
| `DAT_14550e264` | `0x14550e264` | `-9.81f` | gravity |
| `DAT_14550e268` | `0x14550e268` | `-10.0f` | — |

Terrain compression settings (config keys read by `0x141dd3290`):
`TERRAIN_COMPRESS_THREAD_GROUPS_X`, `TERRAIN_COMPRESS_THREAD_GROUPS_Y`,
`HEIGHT_COMPRESS_DELTA_COUNT`.

---

## 9. NOT FOUND

1. **`0x141dd87c0` arithmetic** — 120 bytes, guard `if (heightmap.count == 0) return;` then two
   calls to `0x144c0af48` and no recovered `return`. Call sites (`0x141dd8b50`,
   `0x141dccf90`, `0x141dcd040`) consume XMM0 as a height. Ruled out: it is not a different
   data source (the guard is `+0x278`, the same heightmap), and it is not the page sampler
   (it never touches `+0x58`). Ghidra lost the float expression; needs disassembly of
   `0x141dd87c0..0x141dd87ba` to recover.
2. **A CPU bilinear sampler over the `uint16` page pyramid** — does not exist. Ruled out by
   §4.6 items 1–5 (only readers are load/save/upload; pages freed after upload; no
   `[reg+0x7c]`/`[reg+0x70]` reader in the terrain range). The pyramid is sampled on the GPU.
3. **`HeightPageBorderTexels` value** — the *convention* is confirmed (page origin is
   `pageX*PageSize - HeightPageBorderTexels`), and `0x141dd4610` proves a border shrink of
   `param_5*2` texels with a `&3` alignment requirement, but the literal constant was not
   located (it is a shader constant fed through `cTrnHeightPageUVOffset`, not an immediate in
   the terrain code). Ruled out: it is not `0x141dd4610`'s `param_5` (that is a per-call border,
   not the global page border).
4. **`CTerrainIsland`'s `+0x270` heightmap *producer*** — the writer `0x141dd9320`
   (`SetHeightmapBlock`) is virtual with no resolved direct caller; the `.ctt` page path
   (`0x141dd11e0` → `0x141dd1b30` → `0x141dd41c0`) does **not** write it. Ruled out:
   `0x141dd9320` itself only allocates and copies blocks; the block source must be the
   coarse-height-map deserializer in `SerializeBinary`, which was not fully traced.
5. **`CSessionTerrain`'s constructor** — `CreateVegetateMask` is the only named method; the
   object is created outside the terrain module (`0x14f415100` is a scripting/console caller).
   Fields were recovered from the accessors (§3) but the ctor address was not identified.
6. **`WaterInfos` / `WaterFlow` consumption** — tags exist only in `0x141dbeeb0` (island data
   serializer). Ruled out: no reference in the terrain renderer range; the 64×64 × 2 × int16
   grid is not read by any terrain function.
7. **`CTerrainIsland::SerializeBinary` internals for `CoarseHeightMap`** — the tag is present
   but the per-field offsets were not extracted (the function is 5 073 bytes of FileDB chunk
   code); only the tag list was confirmed. `SerializeBinary` was declared out of scope.
8. **`0x141de21d0` (5 633 bytes) and `0x141de3c10`** — the node collector and its frustum
   helper; decompiled into the raw file but not analysed (no strings, heavy inlining). Not
   needed for any deliverable.
9. **`m_pGritMapTexture` / `m_pSlushMapTexture` byte-level consumption** — the texture objects
   are only passed around; no CPU read of their contents exists in the terrain module.
10. **Vegetate-mask content generation** — `CreateVegetateMask` only allocates and creates the
    texture; the mask is filled by the renderer's vegetation pass, which is out of scope.
