# RD3D terrain **bake** pipeline — `Anno1800.exe`

Game: 1800        Topic: archive
Status: historical
Last verified: 2026-11-03 (mtime)
Supersedes: -        Superseded by: -

Scope: `CTerrainBakeNode`, `CTerrainCompressNode`, `CTerrainIsland::CreateBakedTextures`,
`cbTerrainBaking`, `cbTerrainCompress`, and the `l_terrain.fx` techniques that do the work.
Companion file: `RD3D-TERRAIN-BAKE-DECOMPILED.txt` (raw verbatim Ghidra output, one block per
function).

Project used: `ghproj_bake` / program `Anno1800.exe`, Ghidra 12.2, `-readOnly`, image base
`0x140000000`. No MSVC RTTI; every name below is derived from code, logged literals, or the
effect-file parameter names that `BindMaterial` searches for.

> **Headline correction to `RD3D-TERRAIN.md` §5.6:** `0x141e0f100` is **not** a dispatch.
> It is the *constant-buffer upload* for `cbTerrainBaking`. The GPU work per node is a
> **4-vertex draw** issued by `CTerrainBakeNode::Bake` itself (`device->vtbl[0x98](device,4)`),
> inside a pass that `CTerrainBakeNode::BakeMaterials` opens with `BeginTechnique(4)`.

---

## 1. Address map

`called-from` = direct callers found by `Callers.java`; `(slot)` = reached only through a
function pointer / static table.

| address | class::method | called-from | notes |
|---|---|---|---|
| `0x141da5590` | `CTerrainBakeQueue::RunPending` | (virtual / per-frame; caller not resolved) | walks the pending job list, calls `BakeAll` per job |
| `0x141de5840` | `CTerrainBakeNode::BakeAll(job, arcticFlag)` | `0x141da56e1` in `0x141da5590` | **top-level driver**; transform → materials → nodes → mips |
| `0x141de6d00` | `CTerrainBakeNode::BakeMaterials()` | `0x141de5dcc` in `0x141de5840` | binds ID/alpha/page textures, runs material passes + technique 4 |
| `0x141de7470` | `CTerrainBakeNode::BakeMaterialDiffuse(mat)` | `0x141de6d00` | technique 0 (temperate) / 1 (arctic); indexed draw |
| `0x141de76a0` | `CTerrainBakeNode::BakeMaterialGrit(mat)` | `0x141de6d00` | technique 2 / 3; adds `cGritBakedNormalTexture` |
| `0x141de7e60` | `CTerrainBakeNode::CollectGroundMaterials(flag)` | `0x141de6d00` ×2 | binds `CTerrainGroundMaterial` sets (`0x141de8470`) |
| `0x141de8100` | `CTerrainBakeNode::Bake(desc)` | `0x141de739b` in `0x141de6d00` | **per node descriptor**; 4-vertex draw per sub-node |
| `0x141e0f100` | `CTerrainBakeNode::UploadConstants()` | `Bake`, `BakeMaterialDiffuse`, `BakeMaterialGrit`, `BakeMipOne`, `BakeAll` | 0xFC-byte `cbTerrainBaking` upload |
| `0x141de6020` | `CTerrainBakeNode::BindMaterial(mat)` | (slot) — one static pointer at `0x1451fa2c0` | 15 textures + `cbTerrainBaking` |
| `0x141de5fc0` | `CTerrainBakeNode::IsReady()` | `0x141de58ab` in `0x141de5840` | effect valid + 4 mip-gen textures present |
| `0x141de7b60` | `CTerrainBakeNode::BakeMipLevels(levelDesc, level)` | `0x141de5840` | per-slot mip work + slice copy |
| `0x141de78f0` | `CTerrainBakeNode::BakeMipOne(src, dstArray, techId)` | `0x141de7b60` | compute, 16×16 groups |
| `0x141d9ef70` | `RunTechniqueFullscreen(obj, effect, techId)` | `0x141de5840` | `BeginTechnique(n)` + `Draw(6)` per pass |
| `0x141dd4c40` | `CTerrainCompressNode::BindMaterial(mat)` | (slot) | 8 textures + `cbTerrainCompress` |
| `0x141dd3ae0` | `CTerrainCompressNode::Compress(src, scaleQuant)` | `0x141dd1b30` (`CHeightPage::Materialize`) | technique 4 once, technique 5 ×3 |
| `0x141dd53d0` | `DispatchTechnique(node, techId, tx, ty)` | `0x141dd3ae0` | compute dispatch, `(n+7)>>3` groups |
| `0x141cdd150` | `CEffectFile::BeginTechnique(idx)` → pass count | 6 sites | stores the technique in `device+0x128` |
| `0x141cdd240` | `CEffectFile::BeginPass(idx, a,b,c,d)` | 6 sites | stores the pass in `device+0x130` |
| `0x141ddba60` | `CTerrainIsland::CreateBakedTextures()` | `0x141dd5f60` (also `0x141c646c0`, `0x141dd7c70` per `RD3D-TERRAIN.md`) | 7 arrays at `island+0x680`; 4 per material |
| `0x141dd5f60` | `CTerrainIsland::Init(desc)` | `0x141c63c20` | tint/grit/slush, material-ID/alpha tex, `terra_01.xml`, baked arrays |
| `0x141dda9d0` | `CTerrainIsland::CreateMaterialIDTexture(flag)` | `0x141dd5f60` | `L"TerrainIsland MaterialIDTex"`, fmt `0x15` |
| `0x141ddab00` | `CTerrainIsland::CreateMaterialAlphaTexture(flag)` | `0x141dd5f60` | `L"TerrainIsland MaterialAlphaTex"`, fmt `0x15` |
| `0x141f7a980` | `ByteMap::Resize(w,h,alloc)` | `0x141dd5f60` | bit-packed map, `ceil(w/32)` u32 per row |
| `0x141dcfe00` | `ChunkLevels::FindPageTexture(...)` | `0x141de6d00`, `0x141da5590` | yields `cNormalPageTex` / `cHeightPageTex` + dims |
| `0x141dd0dc0` | `CStreamedTexture::UpdateBaseTextureData(rect,src)` | (streaming) | 8-byte texels, `L"IslandBaseTexture"`, fmt `0x21` |
| `0x141dd67d0` | `CTerrainIsland::CheckMaterialsLoaded()` | `0x141de5840` | gates the bake |
| `0x141db3080` | `CJob::Wait(handle, slot)` | `BakeAll`, `BakeMaterials` | fence waits (slots 0 and 7) |
| `0x141dd5580` | `PageTexture::CreateOrReuse(...)` | `0x141dd3ae0`, `0x141dd1b30` | builds the `CTextureDesc` (see §9) |
| `0x141de4140` | destructor, class size **0x110**, vptr `0x1451fa2e8` | (slot) | terrain-node sibling |
| `0x141def730` | destructor, class size **0x2068**, vptr `0x1451fa240` | (slot) | terrain-node sibling |

### 1.1 Ghidra names → methods

`FUN_141e0f100` `UploadConstants` (bake), `FUN_141e0e8a0` `UploadConstants` (compress),
`FUN_141de8100` `Bake`, `FUN_141de6020` `BindMaterial`, `FUN_141dd4c40` `BindMaterial`
(compress), `FUN_141dd3ae0` `Compress`, `FUN_141de5840` `BakeAll`, `FUN_141de6d00`
`BakeMaterials`, `FUN_141ddba60` `CreateBakedTextures`.

---

## 2. The dispatch at `0x141e0f100` — **it is a constant-buffer upload, not a draw**

`0x141e0f100(longlong *cb, longlong src)` is `CTerrainBakeNode::UploadConstants`. Verbatim
behaviour (see DECOMPILED file):

```c
void FUN_141e0f100(longlong *cb, longlong src)      /* src == node+0x10 */
{
  if ((*(byte *)((longlong)cb + 0xe9) & 1) == 0) return;   /* cb "dirty/bindable" bit */
  idx = *(int *)(*(longlong *)(*(longlong *)(*(longlong *)ThreadLocalStoragePointer + 0x1560) + 0x28) + 8);
                     /* per-frame-in-flight slot index (device+0x8) */
  if (cb[idx + 9] == 0) thunk_FUN_14f987b60(cb);            /* allocate the slot */
  if (!(**(code **)(*cb + 0x48))(cb, src + 0x88, 0xfc)) return;   /* Map/Write(src, 252) */
  if ((p = (**(code **)(*cb + 0x38))(cb, 0xfc)) == 0) return;      /* GetShadowPtr(252)  */
  memcpy(p, src+0x88, 0xfc);                                      /* shadow copy        */
  (**(code **)(*cb + 0x40))(cb);                                  /* Unmap/Commit       */
  (**(code **)(*cb + 0x50))(cb);                                  /* MarkBound/Upload   */
}
```

* It copies **exactly `0xFC` = 252 bytes** from `node+0x98` (because `Bake` passes
  `this+0x10` as `src`, and the first field read is `src+0x88`).
* The per-frame destination comes from a *ring* of mapped pointers at `cb+0x48 + 8*i`,
  where `i` is read from the render-device object (`*(TLS+0x1560)+0x28`, field `+0x8`).
  Same object/idiom as `CTerrainCompressNode`'s twin `0x141e0e8a0` (which copies `0xBC`
  bytes from `node+0x60`).
* **No draw, no compute, no technique id, no render targets, no thread groups.** Those live in
  `Bake` (§4) and `BakeMipOne`/`DispatchTechnique` (§9).

### 2.1 Where the actual GPU work is issued

The render device object is `dev = *(*(TLS+0x1560)+0x28)` (same singleton used all over
`CRenderEngine`; `dev+0x128` = current technique, `dev+0x130` = open pass, `dev+0xd8/+0xe0` and
`dev+0xf0..+0x108` = the command-list ring). The slots observed from the bake code:

| slot | call shape | observed semantics |
|---|---|---|
| `dev+0x50` | `(dev, 0)` | begin/reset a device job (2 calls in `BakeMaterials`) |
| `dev+0x98` | `(dev, n)` | **draw `n` vertices** — `Bake` uses 4, `RunTechniqueFullscreen` uses 6 |
| `dev+0xa8` | `(dev, idxCount, 0, baseVertex, 0)` | **indexed draw** — material bake passes |
| `dev+0xc8` | `(dev, gx, gy)` | **compute dispatch**, thread-group counts |
| `dev+0x150` | `(dev, tex, mip, slice, …, srcTex, 0,0, &a, &dims, 0)` | texture copy/blit used by the mip path |
| `dev+0x178` | `(dev, tex, state, 0xffffffff, …)` | resource barrier (all subresources) |
| `dev+0x180` | `(dev, tex, state, subresource, …)` | resource barrier (one subresource) |
| `dev+0x210` | `(dev)` | flush/commit pending barriers |
| `pass+0x28` | `(pass, 0xff, 1, 0, 0)` | `BeginPass` |
| `pass+0x30` | `(pass)` | `EndPass` |
| `pass+0x38` | `(pass, imm)` | pass-state setter, **imm = 6 before the node loop, 1 per node** (semantic NOT FOUND, see §12) |

So: **terrain bake = a full-screen/quad *draw* pipeline** (techniques 0–5) plus **compute**
only for the per-array mip generation (techniques 6,8,9,7) and for the height-page compression
(`CTerrainCompressNode`, techniques 4/5).

---

## 3. `CTerrainBakeNode`

* **A single global instance**, not one per island:
  `bakeNode = *(DAT_1462bc758 + 0xc8)` (used by `0x141da5590` and `0x141de5840`).
  `DAT_1462bc758` is the global terrain manager; it also holds the 4 baked arrays used as
  mip targets at `+0x50, +0x58, +0x60, +0x68`.
* Size ≥ `0x1B8`. Slot `0x141de6000` is `memset(this+0x10, 0, 0x188)` (a "Clear" thunk), so the
  data block `+0x10 … +0x197` is the resettable part.

### 3.1 Layout (offsets in bytes)

```
+0x000  vptr                        (see §3.2 — not isolated)
+0x008  CEffectFile*  m_pEffect      L"l_terrain.fx"; +0x151 = compiled/valid, +0x58 = technique vector
+0x010  u8   m_bDataValid
+0x018  CConstantBuffer* cbTerrainBaking
+0x020  cDiffuseTexture
+0x028  cHeightTexture
+0x030  cSpecTexture
+0x038  cNormalTexture
+0x040  cGritBakedNormalTexture
+0x048  cNormalPageTex
+0x050  cHeightPageTex
+0x058  cMipGenDiffuseTexture
+0x060  cMipGenHeightTexture
+0x068  cMipGenGlossTexture
+0x070  cMipGenNormalTexture
+0x078  cCompressSrcTex
+0x080  cCompressDstTex
+0x088  cMaterialIDTex
+0x090  cMaterialAlphaTex
+0x098  cbTerrainBaking shadow copy, 0xFC bytes  <-- the upload source (src+0x88 of +0x10)
+0x0B0  f32  (island+0xa4 * unitScale) truncated      -> cb+0x18
+0x0B4  f32  (island+0xa8 * unitScale) truncated      -> cb+0x1c
+0x0B8  f32  1/srcW  (mip pass)                       -> cb+0x20
+0x0BC  f32  1/srcH  (mip pass)                       -> cb+0x24
+0x0C0  f32  island+0xb0  (unitScale)                 -> cb+0x28
+0x0C4  f32  (island+0xa4*unitScale)/island+0xb4      -> cb+0x2c
+0x0C8..0x0D4  island+0x44,0x48,0x4c, 0             -> cb+0x30..0x3C  (matrix row 0)
+0x0D8..0x0E4  island+0x50,0x54,0x58, 0             -> cb+0x40..0x4C  (row 1)
+0x0E8..0x0F4  island+0x5c,0x60,0x64, 0             -> cb+0x50..0x5C  (row 2)
+0x0F8..0x104  island+0x68,0x6c,0x70, 0             -> cb+0x60..0x6C  (row 3)
+0x108  f32  pageW          -> cb+0x70
+0x10C  f32  pageH          -> cb+0x74
+0x110  f32  pageScale      -> cb+0x78
+0x114  u32  m_bPageValid   -> cb+0x7C
+0x118  f32  ratioA         -> cb+0x80
+0x11C  f32  ratioB         -> cb+0x84
+0x120  u32  island+0xbc    -> cb+0x88
+0x124  f32  node texel size in world units (copied from +0x220 by Bake)  -> cb+0x8C
+0x128..0x164  f32[16] node 4x4 matrix                                   -> cb+0x90..0xCC
+0x168  u32  material index (desc+0xb)                                   -> cb+0xD0
+0x16C  u64  desc->qword[7]                                              -> cb+0xD4
+0x174  u32  desc->dword[8]                                              -> cb+0xDC
+0x178  u64  (copied from +0x1F8)                                        -> cb+0xE0
+0x180..0x190  f32[5] desc+0x44,0x48,0x4c,0x50,0x54                      -> cb+0xE8..0xF8
+0x198  ptr  mip-gen level-0 descriptor  { +0x08,+0x10,+0x18,+0x20 = 4 textures }
+0x1A0  ptr  mip-gen level-1 descriptor  { same shape }
+0x1A8  u32  GPU job/fence handle (slot 7)
+0x1B0  ptr  mip-gen context object { vptr; +0x08 = destination texture;
             vtbl[0]() returns the texture whose +0x20/+0x24 give the dispatch dims }
+0x1B8  ptr  bake job descriptor (the `desc` argument of `BakeAll`)
+0x1C0  u8   flag passed to BakeAll
+0x1C1  u8   arctic flag  = *(*(desc+0x20) + 0x48)
+0x1C8  CTerrainIsland*  m_pIsland
+0x1D0  std::map  ground-material cache
+0x1E0..0x1E8  vector<node descriptor*>   <-- the outer bake loop
+0x1F8  f32  world rect  x0
+0x1FC  f32  world rect  z0
+0x200  f32  world rect  x1
+0x204  f32  world rect  z1
+0x208  f32  screen rect x0     +0x20C y0
+0x210  f32  screen rect x1
+0x214  f32  screen rect x0'    +0x218 y1
+0x21C  f32  screen rect y1'
+0x220  f32  node texel size in world units  (<= 64.0f gate, DAT_14550ddac)
```

### 3.2 vtable / ctor — **NOT FOUND** (evidence below)

* `PtrTo 0x141de8100` → **no** 8-byte or 4-byte pointer anywhere in the image ⇒ `Bake` is not
  a virtual and is only reached by the direct `call` at `0x141de739b`.
* `PtrTo 0x141de6020` → exactly **one** pointer, at `0x1451fa2c0`. `RefTo` reports *no code
  reference* to that slot and *no* reference to the table base `0x1451fa200`, so the table is
  reached by a computed index (not resolved).
* That table (`Vtable.java 0x1451fa200 40`) is **not a plain MSVC vtable**: it interleaves code
  pointers with ASCII string pointers — slots 1–6 are `"SandDiffuse"`, `"SandNormal"`,
  `"RockDiffuse"`, `"RockNormal"`, `"WeedDiffuse"`, `"WeedNormal"` (`0x1452028e0`, `…8d0`,
  `…8c0`, `…8b0`, `…930`, `…920`), slot 18 is `"Diffuse"` (`0x145201ff8`), slot 26 is the
  integer pair `0x0001000100010000`, slot 27 is `1`. It looks like a static
  terrain-material-type / default-texture registry that also holds `BindMaterial`.
  Dump:

  ```
  [0] 1451fa200 -> 14004ee00   (shared/ICF-folded stub)
  [1] 1451fa208 -> 1452028e0   "SandDiffuse"
  [2] 1451fa210 -> 1452028d0   "SandNormal"
  [3] 1451fa218 -> 1452028c0   "RockDiffuse"
  [4] 1451fa220 -> 1452028b0   "RockNormal"
  [5] 1451fa228 -> 145202930   "WeedDiffuse"
  [6] 1451fa230 -> 145202920   "WeedNormal"
  [7] 1451fa238 -> 14566f9a0   (data)
  [8] 1451fa240 -> 141def730   dtor, class size 0x2068   <-- vptr of that class
  [9..13] 1451fa248..1451fa268 -> 14004ee00
  [14] 1451fa270 -> 14566f520  (data)
  [15] 1451fa278 -> 141def0f0
  [16] 1451fa280 -> 141def130
  [17] 1451fa288 -> 140068c00
  [18] 1451fa290 -> 145201ff8  "Diffuse"
  [19] 1451fa298 -> 145106430
  [20] 1451fa2a0 -> 145202074
  [21] 1451fa2a8 -> 1450c5780
  [22] 1451fa2b0 -> 14566f6a8  (data)
  [23] 1451fa2b8 -> 141de6000  memset(this+0x10,0,0x188)  = "Clear"
  [24] 1451fa2c0 -> 141de6020  BindMaterial
  [25] 1451fa2c8 -> 140068c00
  [26] 1451fa2d0 -> 0001000100010000
  [27] 1451fa2d8 -> 0000000000000001
  [28] 1451fa2e0 -> 14566f680  (data)
  [29] 1451fa2e8 -> 141de4140  dtor, class size 0x110    <-- vptr of that class
  [30..34] 1451fa2f0..1451fa310 -> 14004ee00
  [35] 1451fa318 -> 145670468  (data)
  [36] 1451fa320 -> 141ded000
  [37] 1451fa328 -> 141d372f0
  [38..39] 1451fa330..1451fa338 -> 14004ee00
  ```

  Two of the entries are provably *class vtables*, because their own destructors store the
  address as vptr:
  * `0x141de4140`: `*this = &PTR_FUN_1451fa2e8; *this = &PTR_FUN_1451fbef8; free(this,0x110)`
  * `0x141def730`: `*this = &PTR_FUN_1451fa240; *this = &PTR_FUN_1451fbef8; free(this,0x2068)`

  i.e. `0x1451fa2e8` and `0x1451fa240` are real vtables of 0x110- and 0x2068-byte sibling
  classes, and the region before them is mixed static data. Because a vtable slot cannot hold
  an ASCII-string pointer, `0x1451fa200` cannot be `CTerrainBakeNode`'s vptr target, and no
  other candidate was found. **The ctor is therefore not identified.** The bake node is a
  global singleton, so its vptr is set once in a global-init function outside the terrain
  module; that init was not chased.

---

## 4. `cbTerrainBaking` — full field table

* Constant-buffer **name literal**: ASCII `"cbTerrainBaking"` at **`0x145201b62`**.
* Bound in `BindMaterial` from the material's **constant-buffer list** (`mat+0xd8..0xe0`),
  default `FUN_141cdd430()`.
* **Size 0xFC (252) bytes.** Upload source = `bakeNode+0x98`, copied verbatim by `0x141e0f100`.
* Written by: `BakeAll` (`0xB0..0x120`), `BakeMaterials` (`0x108..0x124`), `Bake` (`0x124..0x190`),
  `BakeMaterialDiffuse`/`Grit` (`0x98..0xAC`), `BakeMipOne` (`0xB8`, `0xBC`).

| cb offset | type | written from (node offset) | semantic |
|---|---|---|---|
| `0x00` | f32 | `+0x98` ← mat+0x80 | material id (as float) |
| `0x04` | u32 | `+0x9C` ← mat+0xa8 | material scalar A (unresolved) |
| `0x08` | u32 | `+0xA0` ← mat+0xac | material scalar B (unresolved) |
| `0x0C` | u32 | `+0xA4` = 0 | pad |
| `0x10` | u32 | `+0xA8` ← mat+0xf4 | arctic material scalar A (unresolved) |
| `0x14` | u32 | `+0xAC` ← mat+0xf8 | arctic material scalar B (unresolved) |
| `0x18` | f32 | `+0xB0` | island size X in world units, truncated to int |
| `0x1C` | f32 | `+0xB4` | island size Z in world units, truncated to int |
| `0x20` | f32 | `+0xB8` | `1.0f / srcWidth` (mip pass only) |
| `0x24` | f32 | `+0xBC` | `1.0f / srcHeight` (mip pass only) |
| `0x28` | f32 | `+0xC0` | `unitScale` = world units per cell (`island+0xb0`) |
| `0x2C` | f32 | `+0xC4` | `(island+0xa4 * unitScale) / island+0xb4` |
| `0x30` | float4 | `+0xC8` | matrix row 0 = `island+0x44,0x48,0x4c,0` |
| `0x40` | float4 | `+0xD8` | matrix row 1 = `island+0x50,0x54,0x58,0` |
| `0x50` | float4 | `+0xE8` | matrix row 2 = `island+0x5c,0x60,0x64,0` |
| `0x60` | float4 | `+0xF8` | matrix row 3 = `island+0x68,0x6c,0x70,0` |
| `0x70` | f32 | `+0x108` | page texture width (from `FindPageTexture`) |
| `0x74` | f32 | `+0x10C` | page texture height |
| `0x78` | f32 | `+0x110` | page scale = `(island+0x48 / (levelScale*pageW)) * pageW` |
| `0x7C` | u32 | `+0x114` | page valid flag (1 = `FUN_141eb74d0()` && height page non-null) |
| `0x80` | f32 | `+0x118` | `island+0x51c / (2*island+0x528 + island+0x51c)` |
| `0x84` | f32 | `+0x11C` | `island+0x528 / (2*island+0x528 + island+0x51c) + 0.5 / (…)` |
| `0x88` | u32 | `+0x120` ← `island+0xbc` | islands-per-axis / LOD scale |
| `0x8C` | f32 | `+0x124` ← `+0x220` | **node texel size in world units** |
| `0x90` | float4 | `+0x128` | node matrix column 0 |
| `0xA0` | float4 | `+0x138` | node matrix column 1 |
| `0xB0` | float4 | `+0x148` | node matrix column 2 |
| `0xC0` | float4 | `+0x158` | node matrix column 3 (translation) |
| `0xD0` | u32 | `+0x168` ← `desc[0x0b]` | material index (byte) |
| `0xD4` | u64 | `+0x16C` ← `desc->qword[7]` | node/world key (unresolved) |
| `0xDC` | u32 | `+0x174` ← `desc->dword[8]` | node flags (unresolved) |
| `0xE0` | u64 | `+0x178` ← `+0x1F8` | world rect origin pair (x0,z0) |
| `0xE8` | f32 | `+0x180` ← `desc+0x44` | per-node scalar 0 |
| `0xEC` | f32 | `+0x184` ← `desc+0x48` | per-node scalar 1 |
| `0xF0` | f32 | `+0x188` ← `desc+0x4c` | per-node scalar 2 |
| `0xF4` | f32 | `+0x18C` ← `desc+0x50` | per-node scalar 3 |
| `0xF8` | f32 | `+0x190` ← `desc+0x54` | per-node scalar 4 |

`0x90..0xCC` is a 4×4 `float` matrix copied verbatim from the sub-node record
`nodeDesc->+0x38` → `+0x60 .. +0x9c` (`Bake`, 16 `movss`). That is how the node matrix reaches
the shader: **CPU-side copy into `cbTerrainBaking+0x90`, then `0x141e0f100` uploads it** — there
is no per-instance constant or root constant path.

---

## 5. Techniques of `l_terrain.fx`

Effect file name literal: **`L"l_terrain.fx"` at `0x145201b40`**.
Technique/pass name literals nearby: `"TerrainBakingGloss0"` (`0x145201fe0`), `"Diffuse"`
(`0x145201ff8`), then `"TerrainBakingComplex"`.

| technique | issued by | primitive | evidence |
|---:|---|---|---|
| 0 | `BakeMaterialDiffuse`, arctic = 0 | indexed draw `dev->vtbl[0xa8]` | `FUN_141cdd150(effect, *(u8*)(this+0x1c1) != 0)` |
| 1 | `BakeMaterialDiffuse`, arctic = 1 | indexed draw | same |
| 2 | `BakeMaterialGrit`, arctic = 0 | indexed draw | `FUN_141cdd150(effect, (arctic != 0) + 2)` |
| 3 | `BakeMaterialGrit`, arctic = 1 | indexed draw | same |
| 4 | `BakeMaterials`, per node | **draw 4 vertices** | `FUN_141cdd150(effect,4)`, then `dev->vtbl[0x98](dev,4)` |
| 5 | `BakeAll`, per mip level | **draw 6 vertices** | `RunTechniqueFullscreen(obj, effect, 5)` → `dev->vtbl[0x98](dev,6)` |
| 6,8,9,7 | `BakeMipOne`, per array slot | **compute**, 16×16 groups | table `0x14550e9c0 = {6,8,9,7}` |

Compression effect (separate `CEffectFile` on `CTerrainCompressNode+0x8`): techniques **4**
(once) and **5** (three times, `for (uVar6 = 2; uVar6 >= 0; uVar6--)`).

---

## 6. Bake order — what runs, in what order, per frame

```
CTerrainBakeQueue::RunPending                0x141da5590
 └─ for each pending job j in (queue+0xd0 .. queue+0xd8):
     ├─ island = j->+0x10
     ├─ CTerrainBakeNode::BakeAll(bakeNode, j, arctic = (j->+0x2c & 0x3c00000) > 0x1bfffff)
     │   0x141de5840
     │   ├─ gates: j->+0x2c & 0x04000000 (bake requested)
     │   │         j->+0x10, j->+0x18, j->+0x20 != 0
     │   │         IsReady() 0x141de5fc0  (effect valid + 4 mip-gen textures)
     │   │         DAT_1462bc5e0->vtbl[0x80](0)   (device idle)
     │   │         CheckMaterialsLoaded() 0x141dd67d0
     │   ├─ clear node state (+0x1B8..+0x220), clear node list (+0x1E0/+0x1E8)
     │   ├─ store job/island/arctic, compute world rect (+0x1F8..+0x204),
     │   │   screen rect (+0x208..+0x21C), node texel size (+0x220)
     │   ├─ fill cbTerrainBaking transform: +0x18,+0x1C,+0x28,+0x2C,
     │   │   +0x30..0x6C (island matrix), +0x88
     │   ├─ CTerrainBakeNode::BakeMaterials()                     0x141de6d00
     │   │   ├─ CJob::Wait(node+0x198, 7)
     │   │   ├─ dev->vtbl[0x50](dev,0) ×2      (open device job)
     │   │   ├─ bind cMaterialIDTex    = island+0x498
     │   │   ├─ bind cMaterialAlphaTex = island+0x4A0
     │   │   ├─ ChunkLevels::FindPageTexture(island+0x4C0, …)     0x141dcfe00
     │   │   │    -> cNormalPageTex (+0x48), cHeightPageTex (+0x50),
     │   │   │       cb+0x70/0x74 = page dims, cb+0x78 = page scale, cb+0x7C = valid
     │   │   ├─ cb+0x80/+0x84 = atlas split ratios from island+0x51C / +0x528
     │   │   ├─ pass A: for each material m with m->+0x84 == 0 && m->+0xf0 == 0 &&
     │   │   │           (island->+0x40 >> (m->+0x80 & 31)) & 1
     │   │   │           BakeMaterialDiffuse(m)                    0x141de7470  (tech 0/1)
     │   │   ├─ pass B: same for m->+0xf0 == 1 (arctic)
     │   │   │           BakeMaterialGrit(m)                       0x141de76a0  (tech 2/3)
     │   │   ├─ CollectGroundMaterials(1) then (0)                 0x141de7e60
     │   │   │           (binds CTerrainGroundMaterial::Bind 0x141de8470 per ground set)
     │   │   ├─ CJob::Wait(node+0x1A0, 0)
     │   │   └─ if node list non-empty:
     │   │        BeginTechnique(effect, 4)                         0x141cdd150
     │   │        for pass p in 0..n-1:
     │   │           BeginPass(p, 0xff, 1, 0, 0)                    0x141cdd240
     │   │           for nodeDesc in (node+0x1E0 .. node+0x1E8):
     │   │               CTerrainBakeNode::Bake(node, nodeDesc)      0x141de8100
     │   │                 pass->vtbl[0x38](pass, 1)  once per sub-node
     │   │                 dev->vtbl[0x98](dev, 4)    DRAW 4 VERTICES
     │   │           EndPass (pass->vtbl[0x30])
     │   │        dev->+0x128 = 0
     │   ├─ BakeMipLevels(node+0x198, level 0)                       0x141de7b60
     │   └─ for k = 1, 2:
     │        ├─ bind cMipGenDiffuse/Height/Gloss(+Normal) from the level descriptor
     │        ├─ UploadConstants()                                   0x141e0f100
     │        ├─ CJob::Wait(node+0x1A8, 7)
     │        ├─ RunTechniqueFullscreen(DAT_1462bc690, effect, 5)     0x141d9ef70  (DRAW 6)
     │        └─ BakeMipLevels(node+0x1A8, k)                         0x141de7b60
     └─ refresh the job's page textures (FindPageTexture) and clear/set j->+0x2c bit 0x20000000
```

### 6.1 Scheduling / node budget

* **There is no per-frame node budget.** `BakeMaterials` iterates the *whole* vector
  `node+0x1E0 .. node+0x1E8`, and `Bake` iterates *all* sub-nodes of each descriptor
  (`for (n = desc[0]; n != desc[1] && (m = n->+0x38) != 0; ++n)`). `BakeAll` likewise drains
  the whole pending-job vector.
* The only throttling is **fence-based**: `CJob::Wait(node+0x198, 7)` before materials,
  `CJob::Wait(node+0x1A0, 0)` before the node draws, and `CJob::Wait(node+0x1A8, 7)` per mip
  level — plus the per-bake guard `node texel size <= 64.0f` (`DAT_14550ddac`).
* The bake does **not** run in a numbered render pass of `CRenderEngine`; it is driven from the
  terrain job queue (`0x141da5590`), which is invoked from the render thread outside the
  pass-renderer table. (No pass-id constant appears anywhere in the bake chain.)

---

## 7. Baked textures — `CTerrainIsland::CreateBakedTextures` `0x141ddba60`

### 7.1 The descriptor

All baked textures are created through the texture manager. Two wrappers are used, with
**opposite argument order** — do not confuse them:

* `FUN_141ebca50(mgr, &name /*wstring*/, &desc, flags)` — used by `CreateBakedTextures`
  (baked arrays) and by `0x141dd5580` (page textures).
* `FUN_141ebdc40(mgr, &desc, &name /*wstring*/, flags)` — used by `CTerrainIsland::Init` for
  tint / grit / slush / MaterialIDTex / MaterialAlphaTex, and by `0x141dd0dc0` for
  `IslandBaseTexture`.

The 0x20-byte `CTextureDesc` was recovered independently three times and is consistent:

| desc off | field | value used here | verified against |
|---|---|---|---|
| `0x00` | u32 dimension type | `2` | `IslandBaseTexture`, tint/grit/slush, page textures |
| `0x04` | u32 reserved | `0` (baked: `2`) | — |
| `0x08` | u32 **format** | `0` (baked) / `0x21` base / `0x15` ID+alpha / `0x27`,`0x28` grit+slush | `0x141dd0dc0`, `0x141dda9d0`, `0x141dd5f60` |
| `0x0C` | u32 `(height<<16) | width` | `0` (baked) | all four sites |
| `0x10` | u16 mipCount, u16 arraySize | `0x0001_0000` (baked) / `0x0001_0001` | `0x141dd5f60` |
| `0x14` | u32 flags | `|= 0x00FFFF00` | all sites |
| `0x18` | u32, **bits 0..9 = mip count** | `&= ~0x3FF` (0 = full chain) | `0x141dd5580` (`… ^ (… ^ mips) & 0x3FF`) |
| `0x1C` | u32 flags, bit 0 | `&= 0xF0` | `0x141ebca50` (`desc[7] & 1` → `tex+0x9c` bit 0) |

Because `CreateBakedTextures` passes **format 0, size 0, w/h = 2/2**, the descriptor is a
degenerate *fallback*: the arrays are resolved **by name** through the texture manager, and the
real size/format/mip count come from the named resource (the island's streamed ground-texture
`.dds` arrays). Only the mip field is meaningful for the fallback path.

### 7.2 The seven per-island arrays (`island+0x680 … +0x6B0`)

Created in this exact order; each is only created when the corresponding name string is
non-empty (`*(longlong*)(island + (strOff+0x10)) != 0`), otherwise a solid-colour default array
is used (`FUN_141ebe0c0`, colour `0x80808080` for slot 0).

| # | dest | name string object | name length field | format | size | mips | string address |
|---:|---|---|---|---|---|---|---|
| 0 | `island+0x680` | `island+0x2F8` (GroundTex[0]) | `+0x308` | 0 (from resource) | 2×2 fallback | 0 = full chain | runtime (`terra_01.xml`) |
| 1 | `island+0x688` | `island+0x368` (GroundTex[1]) | `+0x378` | 0 | 2×2 | 0 | runtime |
| 2 | `island+0x690` | `island+0x388` (GroundTexture[1]) | `+0x398` | 0 | 2×2 | 0 | runtime |
| 3 | `island+0x698` | `island+0x3D8` (GroundTex[2]) | `+0x3E8` | 0 | 2×2 | 0 | runtime |
| 4 | `island+0x6A0` | `island+0x3F8` (GroundTexture[2]) | `+0x408` | 0 | 2×2 | 0 | runtime |
| 5 | `island+0x6A8` | `island+0x448` | `+0x458` | 0 | 2×2 | 0 | runtime |
| 6 | `island+0x6B0` | `island+0x478` | `+0x488` | 0 | 2×2 | 0 | runtime |

Slots 5 and 6 are only created when their string is non-empty (no default fallback).
The four `cBaked*TexArray` shader parameters bound by `CTerrainNode::BindMaterial`
(`node+0x90/0x98/0xA0/0xA8` → `cBakedDiffTexArray` / `cBakedHeightTexArray` /
`cBakedSpecTexArray` / `cBakedNormalTexArray`, see `RD3D-TERRAIN.md` §5.2) are fed from the
mip-gen destination arrays `*(DAT_1462bc758+0x50 + 8*i)`, `i = 0..3` — the exact index ↔
`island+0x680…` correspondence was **not** proven (see §12).

### 7.3 The four per-material arrays (`material+0x100 … +0x118`)

For every material (`0x120`-byte record) with `material+0x84 == 0` (not yet loaded), 4 texture
arrays are created in a loop of 4:

| # | dest | name source | fallback name (if the material string is empty) | fallback string address |
|---:|---|---|---|---|
| 0 | `mat+0x100` | `mat+0x00` (std::string) | `"data/graphics/effects/default_diffuse.png"` | `0x1451f5b20` |
| 1 | `mat+0x108` | `mat+0x20` | `"data/graphics/effects/default_height.png"` | `0x1451f5c00` |
| 2 | `mat+0x110` | `mat+0x40` | `"data/graphics/effects/default_terrain_spec.png"` | `0x1451f5c60` |
| 3 | `mat+0x118` | `mat+0x60` | `"data/graphics/effects/default_normal.png"` | `0x1451f5ba0` |

Descriptor for these: same degenerate `{2,2,0,0}` but **`0x18 = (old & 0xFFFFFC04) | 4`**
⇒ **4 mips** (and bit 10 preserved). Default-name table: `PTR_DAT_145f04e58` =
`{0x1451f5b20, 0x1451f5c00, 0x1451f5c60, 0x1451f5ba0}`.

### 7.4 Other bake-relevant textures (for reference)

| texture | slot | debug name | literal address | format | size |
|---|---|---|---|---|---|
| `cMaterialIDTex` | `island+0x498` | `L"TerrainIsland MaterialIDTex"` | `0x145201c40` | `0x15` | `(island+0xb4 / island+0xbc) × (island+0xb8 / island+0xbc)` |
| `cMaterialAlphaTex` | `island+0x4A0` | `L"TerrainIsland MaterialAlphaTex"` | `0x145201c00` | `0x15` | `(u16)island+0xb4 × island+0xb8` |
| tint | `island+0x4A8` | `L"TerrainIsland TintTex"` | `0x145201d08` | `0x21` | `island+0xc0 × island+0xc4` |
| grit | `island+0x4B0` | `L"TerrainIsland GritTex"` | — | `0x27` | same |
| slush | `island+0x4B8` | `L"TerrainIsland SlushTex"` | — | `0x27` | same |
| base (IDs/alphas) | streamed | `L"IslandBaseTexture"` | `0x1452017f8` | `0x21` | `island+0x90 × island+0x94`, **8 bytes/texel** |
| vegetate mask | `session+0x78` | `L"TerrainVegetateMask"` | `0x145201668` | — | session size |

Format values are the rd3d format enum; the enum→DXGI mapping table lives in
`RD3D-DEVICE12.md` §3.7. Note a conflict: that table maps `0x21`→BC1 and `0x27/0x28`→BC4/BC5,
but `IslandBaseTexture` copies 8 raw bytes per texel and grit/slush are single-channel float
work textures, which reads as `R32_*`. I report the raw enum values and do not re-derive the
table here.

---

## 8. Material IDs / alphas → bake inputs

1. **Authoring data.** `MaterialIDs2` / `MaterialAlphas2` are 5-bit packed per texel (see
   `RD3D-TERRAIN.md` §5.7). They land in the island's **8-byte-per-texel** map
   `island+0x1F8 { +0x1F8 w, +0x1FC h, +0x200 count, +0x208 vector<u64> }`, sized in
   `CTerrainIsland::Init` as `w = island+0xc0 >> 2`, `h = island+0xc4 >> 2` (element size 8
   bytes proven by the `*8` in the resize copy loop).
2. **GPU upload.** `CStreamedTexture::UpdateBaseTextureData` (`0x141dd0dc0`) copies those rows
   (`w*8` bytes per row) into a texture named `L"IslandBaseTexture"`, format `0x21`,
   `desc+0x0c = (island+0x94 << 0x12) | ((island+0x90*4) & 0xffff)`, `desc+0x10 = 0x00010001`,
   mip count 1.
3. **Bake inputs.** The bake node binds two *separate* R32-style textures, not the base texture:
   * `cMaterialIDTex`  ← `island+0x498` (`L"TerrainIsland MaterialIDTex"`, format `0x15`)
   * `cMaterialAlphaTex` ← `island+0x4A0` (`L"TerrainIsland MaterialAlphaTex"`, format `0x15`)
   Both are created in `CTerrainIsland::Init` *before* `LoadMaterialSet`, with
   `desc+0x18 = (… & 0xFFFFFC01) | 1` (1 mip) and, for the ID texture,
   `desc+0x0c = (island+0xb8/island+0xbc) << 16 | ((island+0xb4/island+0xbc) & 0xffff)`.
   So the bake sees **one 32-bit packed ID word per texel** (6 × 5 bits fits in 30 bits) and one
   packed alpha word per texel; the 5-bit unpacking itself is done in the shader
   (`matIDsPart1.x = packed & 31; .y = (packed >> 5) & 31; …`, `alphas / 31.0`) — there is no
   unpacking code in the binary.
4. **Which materials are baked.** `BakeMaterials` walks `island+0x2d8 .. island+0x2e0`
   (`vector<Material>`, stride `0x120`) and bakes material `m` only if
   `m+0x84 == 0` (not already loaded) **and** `(*(u32*)(*(job+0x18)+0x40) >> (m->+0x80 & 31)) & 1`
   (a 32-bit "material used by this job" mask). Arctic materials (`m+0xf0 == 1`) go to the
   `…76a0` pass, temperate (`== 0`) to `…7470`.
5. **Per-material cb payload.** `cb+0x00 = (float)m->materialId`, `cb+0x04 = m+0xa8`,
   `cb+0x08 = m+0xac`, `cb+0x0C = 0`; the arctic pass additionally writes
   `cb+0x10 = m+0xf4`, `cb+0x14 = m+0xf8`. Textures bound per material:
   `cDiffuseTexture = m+0x100`, `cHeightTexture = m+0x108` (only if
   `DAT_1462bc5e8+0x174|+0x176|+0x177`), `cSpecTexture = m+0x110`,
   `cNormalTexture = m+0x118` (only if `DAT_1462bc5e8+0x175`), and for the grit pass
   `cGritBakedNormalTexture = *(*(node+0x198)+0x20)`.

---

## 9. `cMipGen*` — what generates the mips of the baked arrays

Two layers, both driven from `BakeAll`'s tail loop (`k = 1,2`):

### 9.1 `BakeMipLevels` `0x141de7b60` (per-slot, compute + copy)

```c
u32 order[4] = {0,1,2,3};          /* local */
u32 tech [4] = {6,8,9,7};          /* _DAT_14550e9c0, _UNK_14550e9c8  (0x14550e9c0) */
for (i = 0; i < 4; i++) {
    if (slot i disabled by the arctic/quality flags at DAT_1462bc5e8+0x174/0x175/0x176/0x177)
        continue;
    src = *(levelDesc + 8 + order[i]*8);                 /* per-slot source texture */
    BakeMipOne(src, levelDesc, tech[i]);                 /* 0x141de78f0: compute 16x16 */
    dst = *(DAT_1462bc758 + 0x50 + i*8);                 /* baked array i */
    slice = *(*(*(node+0x1b8)+0x20) + 0x2c);
    sub   = (dst->+0xb8 & 0x3ff) * slice + level;        /* mipCount*slice + mip */
    dev->vtbl[0x180](dev, dst, 0xc,  sub, …);            /* barrier */
    dev->vtbl[0x178](dev, src, 0xd, -1,  …);             /* barrier */
    dev->vtbl[0x210](dev);
    dev->vtbl[0x150](dev, dst, level, slice, …, src, 0,0, &a, &dims, 0);  /* copy */
    dev->vtbl[0x180](dev, dst, 0x15, sub, …);            /* barrier */
}
```

### 9.2 `BakeMipOne` `0x141de78f0` (the compute kernel launch)

```c
bind cCompressSrcTex (+0x78) = src;
bind cCompressDstTex (+0x80) = levelDesc[1];
cb+0x20 = 1.0f / src->+0x50;        /* 1/width  */
cb+0x24 = 1.0f / src->+0x54;        /* 1/height */
UploadConstants();
n = BeginTechnique(effect, techId);
for (p = 0; p < n; p++)
    if (BeginPass(p, 0xff,1,0,0)) {
        dev->vtbl[0xc8](dev, src->+0x20 >> 4, src->+0x24 >> 4);   /* Dispatch, 16x16 */
        EndPass();
    }
dev->+0x128 = 0;
```

`src->+0x20` / `+0x24` are the texture's element counts ⇒ `ceil(w/16) × ceil(h/16)` groups.

### 9.3 Technique 5 (`RunTechniqueFullscreen` `0x141d9ef70`)

```c
if (obj->+0x48) obj->+0x48->vtbl[0x50](obj->+0x48, 0);
n = BeginTechnique(effect, 5);
for (p = 0; p < n; p++)
    if (BeginPass(p, …)) { dev->vtbl[0x98](dev, 6);  /* DRAW 6 */ EndPass(); }
dev->+0x128 = 0;
```

Called once per mip level, after `cMipGenDiffuse/Height/Gloss/Normal` are bound from the level
descriptor and `cbTerrainBaking` is uploaded (so the mip pass reads `cb+0x20/+0x24 = 1/w,1/h`
and the `cMipGen*` samplers). This is the full-screen (6-vertex) mip generation; `BakeMipOne`
(techniques 6/8/9/7) is the per-array compute path that produces the slice contents.

---

## 10. `CTerrainCompressNode` — the GPU height compression path

`CTerrainCompressNode::Compress` `0x141dd3ae0(node, srcTex, scaleQuant)` — `scaleQuant` is
`cell+0x70` = `{ScaleFactor[0..2], QuantBits[0..2]}` (`CHeightPage` cell).

```c
if (!node->+8 || !node->+8->+0x151 || !node->+0x10 || !srcTex) return 0;
dev = *(*(TLS+0x1560)+0x28);
PageTexture::CreateOrReuse();                       /* 0x141dd5580 */
dev->vtbl[0x70](dev);                               /* bind/lock */
w = srcTex->+0xac & 0xffff;  h = srcTex->+0xac >> 16;
node->+0x60 = { w>>3, h>>3 };                       /* cb+0x00 = thread groups */
bind cSrc1      (+0x20) = srcTex,        subresource 3
bind cDstFloat  (+0x40) = node->+0x128,  subresource 3
UploadConstants();                                  /* 0x141e0e8a0, 0xBC bytes */
DispatchTechnique(node, 4, w>>3, h>>3);             /* technique 4, once */
node->+0x80 = scaleQuant[0];  node->+0xb0 = scaleQuant[3];   /* cb+0x20 / cb+0x50 */
node->+0x90 = scaleQuant[1];  node->+0xc0 = scaleQuant[4];   /* cb+0x30 / cb+0x60 */
node->+0xa0 = scaleQuant[2];  node->+0xd0 = scaleQuant[5];   /* cb+0x40 / cb+0x70 */
for (k = 2; k >= 0; k--) {                          /* 3 iterations */
    node->+0x60 = { w>>k, h>>k };                   /* cb+0x00 = source mip dims */
    bind cSrc1 (+0x20) = srcTex,  subresource k
    node->+0x68 = { dst->+0xac>>(k+1) ... };        /* cb+0x08 = dest mip dims */
    node->+0x78 = k;                                /* cb+0x18 = mip level */
    bind cDstFloat (+0x40) = node->+0x128, subresource k
    UploadConstants();
    DispatchTechnique(node, 5);                     /* technique 5 */
}
node->+0x150 = srcTex;
return node->+0x128;
```

`DispatchTechnique` `0x141dd53d0(node, techId, tx, ty)`:

```c
n = BeginTechnique(effect, techId);
for (i = 0; i < n; i++)
    if (BeginPass(i, 0xff,1,0,0)) {
        dev->vtbl[0xc8](dev, (tx+7)>>3, (ty+7)>>3);   /* Dispatch, 8x8 groups */
        EndPass();
    }
dev->+0x128 = 0;
```

### 10.1 `cbTerrainCompress` — field table

* **Size 0xBC (188) bytes.** Upload source = `compressNode+0x60`
  (`0x141e0e8a0(cb, node+0x10)` copies `src+0x50 … src+0x10B`).
* **This corrects `RD3D-TERRAIN.md` §4.5**: the `+0x80/0x90/0xa0` and `+0xb0/0xc0/0xd0`
  offsets quoted there are *node* offsets, not cb offsets. In the constant buffer they are
  `+0x20/+0x30/+0x40` and `+0x50/+0x60/+0x70`. Each value occupies a full **float4** stride
  (0x10) with only `.x` written.

| cb offset | node offset | type | semantic |
|---|---|---|---|
| `0x00` | `+0x60` | uint2 | technique 4: `{w>>3, h>>3}` thread groups · technique 5: `{w>>k, h>>k}` source mip dims |
| `0x08` | `+0x68` | uint2 | destination mip dims |
| `0x10` | `+0x70` | — | not written by `Compress` (0) |
| `0x18` | `+0x78` | u32 | mip level `k` (technique 5) |
| `0x1C` | `+0x7C` | — | not written (0) |
| `0x20` | `+0x80` | f32 (+pad) | **`ScaleFactor[0]`** |
| `0x30` | `+0x90` | f32 (+pad) | **`ScaleFactor[1]`** |
| `0x40` | `+0xA0` | f32 (+pad) | **`ScaleFactor[2]`** |
| `0x50` | `+0xB0` | f32 (+pad) | **`QuantBits[0]`** |
| `0x60` | `+0xC0` | f32 (+pad) | **`QuantBits[1]`** |
| `0x70` | `+0xD0` | f32 (+pad) | **`QuantBits[2]`** |
| `0x80..0xBB` | `+0xE0..+0x11B` | 0x3C bytes | copied verbatim, not decoded (node ctor data) |

**Where the float→16-bit arithmetic happens:** nowhere in the binary. `ScaleFactor`/`QuantBits`
are read once from `CHeightPage` (`cell+0x70`) and written into the constant buffer with no
arithmetic at all; the packing (`round((h - min) * ScaleFactor / QuantBits)` style) is in the
compression shader. `RD3D-TERRAIN.md` §4.5's conclusion holds, now with the correct cb offsets.

---

## 11. Constants resolved in this pass

| symbol | address | value | use |
|---|---|---|---|
| `DAT_14550ddac` | `0x14550ddac` | `64.0f` | bake gate: skip node if texel size (world units) > 64 |
| `DAT_14550d700` | `0x14550d700` | `0.5f` | half-texel bias in the atlas ratios |
| `DAT_14550d868` | `0x14550d868` | `1.0f` | reciprocal base in `BakeMipOne` |
| `_DAT_14550e9c0` | `0x14550e9c0` | `{6,8,9,7}` | mip-gen technique id per array slot |
| `DAT_14550e9b0` | `0x14550e9b0` | `{4,5,6,7}` | adjacent table, unused here |
| `PTR_DAT_145f04e58` | `0x145f04e58` | 4 × wchar_t* | per-material default texture names |
| `"l_terrain.fx"` | `0x145201b40` | UTF-16 | bake effect file |
| `"cbTerrainBaking"` | `0x145201b62` | ASCII | constant-buffer name |
| `"cbTerrainCompress"` | — | ASCII | constant-buffer name (searched by `BindMaterial`) |
| `"Diffuse"` / `"TerrainBakingGloss0"` | `0x145201ff8` / `0x145201fe0` | ASCII | pass/technique names |
| `"TerrainBakingComplex"` | `0x145201ff8+8` | ASCII | pass name |
| `DAT_1462bc758` | `0x1462bc758` | ptr | global terrain manager: `+0x50..0x68` baked arrays, `+0xc8` bake node |
| `DAT_1462bc690` | `0x1462bc690` | ptr | object passed to `RunTechniqueFullscreen` for technique 5 |
| `DAT_1462bc5e8` | `0x1462bc5e8` | ptr | quality flags `+0x174/+0x175/+0x176/+0x177` (spec / normal / height / grit) |
| `DAT_1462bc5e0` | `0x1462bc5e0` | ptr | render device global (`vtbl[0x80](0)` = idle check) |

---

## 12. NOT FOUND

1. **`CTerrainBakeNode` vtable and constructor.** Only one static reference to `BindMaterial`
   exists (`0x1451fa2c0`), and no code reference to that slot or to the enclosing table
   `0x1451fa200` exists; the table provably is not a plain MSVC vtable (it holds the ASCII
   literals `"SandDiffuse"`, `"SandNormal"`, `"RockDiffuse"`, `"RockNormal"`, `"WeedDiffuse"`,
   `"WeedNormal"`, `"Diffuse"` in slots 1–6 and 18, and the integer pair
   `0x0001000100010000`/`1` in slots 26–27), while the region after it *is* two real vtables
   (`0x1451fa240` → dtor `0x141def730`, size `0x2068`; `0x1451fa2e8` → dtor `0x141de4140`,
   size `0x110`). `Bake` has no pointer anywhere ⇒ not virtual. The node is a global singleton
   (`*(DAT_1462bc758+0xc8)`), so its vptr is set in a global-init function outside the terrain
   module; that init was not located.
2. **`pass->vtbl[+0x38](pass, imm)` semantics.** Called with `6` before the per-node loop and
   `1` per node in `Bake`, and never in the other dispatch sites. Candidates ruled out: it is
   not `Begin` (`+0x28`) or `End` (`+0x30`), and it is not the draw (that is `dev->vtbl[0x98]`,
   proven by `RunTechniqueFullscreen`, which draws 6 with no such call). The effect-pass class
   is owned by the shader/effect agent, so the slot was not resolved further.
3. **Index ↔ name mapping of the 7 baked arrays** (`island+0x680…0x6B0` → diffuse / height /
   spec / normal / extra). The mip path writes the 4 arrays at `*(DAT_1462bc758+0x50+8*i)`, and
   `CTerrainNode::BindMaterial` binds `cBaked*TexArray` from `node+0x90..0xA8`, but the code
   that copies `island+0x680…` into those node slots was not traced.
4. **`island+0x51c` / `island+0x528` semantics** — they feed `cb+0x80/+0x84`
   (`a/(2b+a)` and `b/(2b+a) + 0.5/(2b+a)`), which reads as a 1-D atlas split between two
   material sets with a half-texel bias, but the fields themselves were not resolved.
5. **`cbTerrainCompress+0x80..0xBB`** (node `+0xE0..+0x11B`) — copied verbatim into the
   constant buffer; contents not decoded (set by the compress node's constructor, not located).
6. **Material scalar fields `mat+0xa8`, `mat+0xac`, `mat+0xf4`, `mat+0xf8`** — they reach
   `cb+0x04/+0x08` and `cb+0x10/+0x14`, i.e. the shader's per-material parameter block, but
   which `terra_01.xml` attributes they come from was not established.
7. **The `terrain_bake` render pass id.** There is none: the bake is driven from the terrain job
   queue (`0x141da5590`), not from `CRenderEngine`'s pass-renderer table, and no pass-id
   constant occurs anywhere in the chain. Caller of `0x141da5590` not resolved.
8. **Per-frame node budget.** Does not exist in these functions: `BakeMaterials` and `Bake`
   iterate the complete node vectors. Ruled out by direct reading of the loop bounds
   (`node+0x1E0..+0x1E8`, `desc[0]..desc[1]`); throttling is fence-based only.
9. **Exact descriptor field meaning for `desc+0x04 = 2` and `desc+0x10` high word** on the baked
   arrays — the descriptor is a degenerate fallback (format 0, size 0) and is ignored when the
   named resource already exists, so its remaining fields are not observable from this path.
