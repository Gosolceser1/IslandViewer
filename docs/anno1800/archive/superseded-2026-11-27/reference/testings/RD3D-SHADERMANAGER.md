# `rd3d::CShaderManager12` — manager object, vtable, and the DX12 shader-load path

Game: 1800        Topic: reference
Status: current
Last verified: 2026-11-02 (doc)
Supersedes: -        Superseded by: -

Date: 2026-11-02
Binary: `Anno1800.exe`, PE, `x86:LE:64`, image base `0x140000000`
Ghidra 12.2 headless, project `ghproj_shadermgr` (program `Anno1800.exe`), `-readOnly`, `-noanalysis`
Scripts: `DecompS.java`, `AsciiFind.java`, `RipScan.java`, `PtrTo.java`, `ByteFind.java`,
`CallScan.java`, `Callers.java`, `CallersSym.java`, `Vtable.java`, `Ctx.java`, `HexDump.java`

Raw verbatim decompilations: `RD3D-SHADERMANAGER-DECOMPILED.txt` (53 functions,
`===== FUNCTION AT <addr> =====` blocks, unedited Ghidra C).

Scope: `CShaderManager` / `CShaderManager12`, the effect-file objects the manager owns, and the
`.fxo` → root-signature/PSO hand-off. `CDevice3D12` core, the render-target manager, the 26
renderers, terrain and texture streaming were not decompiled; they appear only as call sites.

Evidence markers used below:

| marker | meaning |
|---|---|
| **named** | a `"rd3d::Class::Method"` literal referenced by the function (the engine's own `__FUNCTION__` tag) |
| **file-attributed** | a `D:\Projects\Anno7\Source\...\X.cpp` literal + line number stored in the log record |
| **inferred** | no literal; from vtable slot, call graph, or structure only |
| **observed** | a value/offset read directly out of the decompiled body or a memory dump |

---

## 0. Executive summary

| item | value |
|---|---|
| manager id | **4** in `CRenderEngine12::CreateManager(int id)` |
| factory | `0x141d378e0` (`switch (id)`), vtable slot **7** of `0x1451f3fb8` |
| ctor | inline in the factory, case 4 — there is **no** separate ctor symbol |
| base ctor | `CShaderManager::CShaderManager` = `0x141e97670` |
| object size | **`0x260`** (`new(0x260)`) |
| primary vtable | **`0x1451f2fa0`**, 28 slots |
| secondary vtable | **`0x1451f3088`**, 15 slots (installed at object `+0x08`) |
| singleton | `DAT_1462d7880` (set by the factory, cleared by the dtor) |
| base-class singleton | `DAT_1462bc728` (`CShaderManager`, set by `0x141e97670`) |
| device singleton | `DAT_1462bc600` → `CDevice3D12`; `+0x1f8` = `ID3D12Device*` |

Only three names in this layer are literal-backed:

* `rd3d::CShaderManager12::GetD3DRootSignature` (`0x141d5a0d0`, `ShaderManager12.cpp` line `0x1cf` / `0x1d9`)
* `rd3d::CShaderManager::InitDirectories` (`0x141e9a040`, `ShaderManager.cpp` line `0x38a` / `0x391` / `0x3a3`)
* the string literal `"CShaderManager12"` (`0x1451f8ef8`), used as the manager's *name* in the factory
  (not a `__FUNCTION__` tag)

Everything else is structural. The full literal pool of the `ShaderManager12.cpp` TU is at
`0x1451f8e78 … 0x1451f9030`:

```
0x1451f8ef8 "CShaderManager12"
0x1451f8f10 "DIRECTX12"
0x1451f8f20 "Root signature creation failed!"
0x1451f8f48 "rd3d::CShaderManager12::GetD3DRootSignature"
0x1451f8f78 "Root signature serialization failed: {}"
0x1451f8fb0 "D:\Projects\Anno7\Source\Components\RenderEngine\DirectX12\Manager\ShaderManager12.cpp"
0x1451f9008 "Failed to create the descriptor heap!"     <- next TU
```

That pool is the whole of `ShaderManager12.cpp`: **four** functions live in it
(`GetD3DRootSignature` plus the three whose bodies contain no log call). The earlier "one literal
only" report is explained by this: the TU logs exactly once.

---

## 1. Which manager id, and which `CRenderEngine` slot

`0x141d378e0` is a method of the DX12 render-engine class whose vtable is `0x1451f3fb8`:

```
[0] 0x141d376e0  deleting dtor (frees 0x410)
[1] guard
[2] 0x141c42170  pass/command dispatch loop
[3] guard
[4] 0x140068c00  `return 0` stub
[5] 0x141d37730  CreateDevice        -> new(0x330), vtable 0x1451f3b70, sets DAT_1462bc600
[6] 0x141d1d0a0  thunk -> 0x141c3e920
[7] 0x141d378e0  CreateManager(int id)      <-- the manager factory
[8] 0x141d37e10  CreateX (new, vtable 0x1451f2de8)
[9] 0x141d37ed0  CreateY(id) (new(0x18), vtable 0x1451f3288)
[10] 0x14566bb40 COL pointer (end of vtable)
```

`CreateManager` is a switch over `id` with cases `0, 2, 3, 4, 5, 6, 0x26` and a default that
forwards to the base-class implementation `0x141c3dd70(this, id)`. Case **4** is the shader
manager:

```c
case 4:
    puVar6 = new(0x260);                       // FUN_1443d5968
    FUN_141e97670(puVar6);                     // CShaderManager::CShaderManager  (0x141e97670)
    *puVar6        = &PTR_FUN_1451f2fa0;       // CShaderManager12 vtable
    puVar6[1]      = &PTR_LAB_1451f3088;       // secondary vtable  (object+0x08)
    puVar6[0x41]   = 0;                        // +0x208  effect list
    puVar6[0x42]   = 0;                        // +0x210  list size
    lVar3 = new(0x28); /* self-linked sentinel */ puVar6[0x41] = lVar3;
    lVar3 = new(0x30); (*DAT_144ec95c0)(lVar3);            // mutex
    uVar4 = new(0x11); FUN_1443f16a0(uVar4, 0x11, "CShaderManager12");   // name string
    puVar6[0x44] = lVar3;                      // +0x220  mutex + name ptr at +0x28
    puVar6[0x45] = 0; puVar6[0x46] = 0;
    lVar3 = new(0x48); /* sentinel */ puVar6[0x45] = lVar3;  // +0x228 effect map
    puVar6[0x47] = 0; puVar6[0x48] = 0;
    lVar3 = new(0x38); /* sentinel */ puVar6[0x47] = lVar3;  // +0x238 root-sig map
    puVar6[0x49] = 0; puVar6[0x4a] = 0; puVar6[0x4b] = 0;    // +0x248/50/58 sampler vector
    DAT_1462d7880 = puVar6;                    // singleton
    puVar6[0x40] = 0;                          // +0x200  CPSOCreator12* (created later)
    *(byte *)(puVar6 + 0x43) &= 0xfe;          // +0x218  dirty flag, bit0 cleared
```

**Slot.** `CRenderEngine` owns a 40-entry pointer table at `+0xf0 .. +0x230`
(`0x140/8 = 0x28`), and a separate 26-entry table at `+0x230 .. +0x300` whose entries are indexed
by *pass/renderer* id and driven through `vtable+0x248` (see `0x141c42170`, which does
`*(this + 0x230 + id*8)`), i.e. `+0x230` is the **renderer** table. The factory's id space
(`0 … 0x26 = 38`) only fits the 40-entry table, so:

> manager id `4` → `CRenderEngine + 0xf0 + 4*8` = **`+0x110`**.

That arithmetic is **inferred**: the loop that stores `CreateManager(i)` into
`+0xf0 + i*8` was not located (see NOT FOUND §9.1). Note this contradicts
`..\..\archive\testings\CRENDERENGINE.md` §3, which labels `+0x230` as the manager table; the byte-indexed access in
`0x141c42170` and the id range of the factory both point the other way.

---

## 2. Object layout

### 2.1 `CShaderManager` base part, `0x000 … 0x1ff` (from `0x141e97670`)

| off | type | contents |
|---|---|---|
| `+0x000` | `void**` | primary vtable (base: `0x1452071f0`, derived overrides) |
| `+0x008` | `void**` | secondary vtable (base: `0x1452072d8`) |
| `+0x010` | `std::wstring` (0x20) | object name — `L"CShaderManager"` |
| `+0x030` | u64 | 0 |
| `+0x038` | u64 | 0 |
| `+0x040` | u64 | 0 |
| `+0x048` | `CShaderIncludes*` | `new(0x70)`, vtable `0x1451fa800`, name `L"CShaderIncludes"` |
| `+0x050` | `CShaderFiles*` | `new(0x50)`, vtable `0x1451faaf8`, name `L"CShaderFiles"` |
| `+0x058` | `CShaderDefines*` | `new(0x20)`, vtable `0x1451fabf8`; vector of 0x40-byte `{wstring name; wstring value}` |
| `+0x060` | `std::wstring` ×9 (0x20 each) | directory strings: `+0x60, +0x80, +0xa0, +0xc0, +0xe0, +0x100, +0x120, +0x140, +0x160` |
| `+0x180` | u8 | "defines changed" flag (set by every define write) |
| `+0x184` | u32 | async file-request id (`FUN_1400c9920`), `-1` when idle |
| `+0x188` | `std::map` (node 0x48) | **shader-file map**: key `wstring` at node+0x20, value `CShaderFile*` at node+0x40 |
| `+0x198` | `std::map` (node 0x28) | second file map (include/`*.fxh` bookkeeping) |
| `+0x1a0` | u32 | counter used by `GetResourceCount` |
| `+0x1a8` | `vector<void*>` | loaded shader/effect objects (begin) |
| `+0x1b0` | | end |
| `+0x1b8` | | capacity |
| `+0x1c0` | `vector<void*>` | second list (begin) |
| `+0x1c8` | | end |
| `+0x1d0` | | capacity |
| `+0x1d8` | `std::map` (node 0x40) | |
| `+0x1e8` | `std::map` (node 0x40) | |
| `+0x1f8` | u16 | reload/pending flags (tested by `0x141e98090`) |

### 2.2 `CShaderManager12` additions, `0x200 … 0x25f`

| off | type | contents |
|---|---|---|
| `+0x200` | `CPSOCreator12*` | PSO cache/creator object, `new(0x90)`, vtable `0x1451f34a0`; created lazily by vtable slot 3 |
| `+0x208` | `std::list` head | list of effect objects awaiting finalisation (sentinel `new(0x28)`) |
| `+0x210` | u64 | list size |
| `+0x218` | u8 | dirty flag; bit0 = "shader files changed, re-scan" (set by slot 25) |
| `+0x220` | `std::mutex` (0x28) + `std::string*` at `+0x28` | one mutex guards **both** maps; `+0x228` holds the `"CShaderManager12"` string |
| `+0x228` | `std::map<wstring, CEffectFile*>` (node 0x48) | **compiled-effect cache** (key = effect name) |
| `+0x238` | `std::map<u64, RootSigEntry>` (node 0x38) | **root-signature cache** (key = FNV-1a-32 of the desc) |
| `+0x240` | u64 | map size |
| `+0x248` | `vector<D3D12_SAMPLER_DESC>` (stride 0x34) | **static-sampler table** owned by the manager |
| `+0x250` | | end |
| `+0x258` | | capacity |

`CPSOCreator12` (`+0x200`, 0x90 bytes) — from `0x141d57a40` and `0x141d4b880`:

| off | contents |
|---|---|
| `+0x00` | vtable `0x1451f34a0` |
| `+0x08` | `std::map<PSO*, entry>` — live PSOs (key = PSO pointer, node 0x30) |
| `+0x18` | `std::map<PSO*, entry>` — retired PSOs kept for reuse |
| `+0x30` | `std::list` sentinel |
| `+0x50` | disk-cache state object (`+0x08` = "dirty/needs save" byte, `+0x10` = file name) |
| `+0x58` | u64 last-save frame stamp (`CRenderEngine+0x3d0` + 10000) |
| `+0x60` | u32 async request id (used to cancel on unload) |
| `+0x64` | u32 second async request id |
| `+0x68` | pointer wrapper owning `"CPSOCreator12"` name |
| `+0x80` | u32 entry count |
| `+0x84` | u8 "cache valid" |

---

## 3. Vtable table

### 3.1 Primary vtable `0x1451f2fa0` (28 slots; COL pointer at `0x1451f3080`)

| # | address | target | meaning |
|---:|---|---|---|
| 0 | `0x1451f2fa0` | `0x141d57930` | deleting dtor (`CShaderManager12::~CShaderManager12`) |
| 1 | `0x1451f2fa8` | `0x14006b010` | stub (`return this`) |
| 2 | `0x1451f2fb0` | `0x14006b010` | stub |
| 3 | `0x1451f2fb8` | `0x141d57a40` | **`Create` / `PreCreate`** — builds `CPSOCreator12` at `+0x200`, returns 1 |
| 4 | `0x1451f2fc0` | `0x141d57c60` | **`Release`** — destroys PSO creator, drains root-sig cache, releases base |
| 5 | `0x1451f2fc8` | `0x14006b010` | stub |
| 6–9 | `0x1451f2fd0…e8` | `0x14004ee00` | pure-virtual placeholders (`_guard_check_icall`) |
| 10 | `0x1451f2ff0` | `0x141e98090` | **per-frame update** (base) — reload scan, compile pump |
| 11 | `0x1451f2ff8` | `0x141e98230` | **`GetResourceCount()`** (base) — sum of 3 containers |
| 12 | `0x1451f3000` | `0x141d57d80` | **`Update`** — finalise effects, flush `pso_cache.xml` |
| 13, 14 | `0x1451f3008…10` | `0x14004ee00` | placeholders |
| 15 | `0x1451f3018` | `0x141d581e0` | **`SetShaderModelDefines()`** — `DIRECTX12`/`DX_VERSION`/`VS_VERSION`…`FX_VERSION` |
| 16, 17 | `0x1451f3020…28` | `0x140068c00` | `return 0` stub |
| 18 | `0x1451f3030` | `0x141d59b00` | factory: `new(0x48)` vtable `0x1451f3930` |
| 19 | `0x1451f3038` | `0x141d59b60` | factory: `new(0x88)` vtable `0x1451f3970` |
| 20 | `0x1451f3040` | `0x141d59be0` | factory: `new(0xa8)` vtable `0x1451f3878` |
| 21 | `0x1451f3048` | `0x141d59c80` | factory: `new(0x1b0)` vtable `0x1451f38c0` — **`CEffectFile12` (`.fxo` node)** |
| 22 | `0x1451f3050` | `0x141d59cc0` | factory: `new(0x370)` vtable `0x1451f3a68` — **`CEffectFilePass12`** |
| 23 | `0x1451f3058` | `0x141d59d30` | factory: `new(0x88)` vtable `0x1451f38f0` — technique/state-block node |
| 24 | `0x1451f3060` | `0x141d59dd0` | factory: `new(0x1b0)` vtable `0x1451f36f8` — second effect node type |
| 25 | `0x1451f3068` | `0x141d59e80` | `InvalidateShaderCache()` — sets `+0x218 \|= 1` |
| 26 | `0x1451f3070` | `0x141d5a6b0` | **`CollectStaticSamplers(vector<CSampler*>)`** → `D3D12_SAMPLER_DESC[]` at `+0x248` |
| 27 | `0x1451f3078` | `0x141d5a820` | **`UnloadEffect(effect*)`** |

### 3.2 Secondary vtable `0x1451f3088` (15 slots; COL at `0x1451f3100`)

All slots point into the shared manager base TUs (`0x141e98xxx` / `0x141fbexxx`); the DX12 class
does not override any of them.

| # | address | target | meaning |
|---:|---|---|---|
| 0 | `0x1451f3088` | `0x141d81454` | dtor (adjustor thunk) |
| 1 | `0x1451f3090` | `0x141fbef30` | `AddRef`-style |
| 2 | `0x1451f3098` | `0x14004ee00` | placeholder |
| 3 | `0x1451f30a0` | `0x14006b010` | stub |
| 4, 5 | `0x1451f30a8…b0` | `0x14004ee00` | placeholders |
| 6 | `0x1451f30b8` | `0x141e98e30` | base init/attach |
| 7–9 | `0x1451f30c0…d0` | `0x14004ee00` | placeholders |
| 10 | `0x1451f30d8` | `0x141fbefc0` | release |
| 11 | `0x1451f30e0` | `0x141e98f90` | |
| 12 | `0x1451f30e8` | `0x1400783c0` | |
| 13 | `0x1451f30f0` | `0x14004ee00` | placeholder |
| 14 | `0x1451f30f8` | `0x1400783c0` | |

`0x1451f3108` begins the next class's vtable (the `CShaderManager` base, `0x141d57680` at slot 0).

---

## 4. Methods

### 4.1 `CShaderManager12::~CShaderManager12` — `0x141d57930` (vtable 0)

```c
*this = &vtbl_1451f2fa0;  this[1] = &vtbl_1451f3088;
DAT_1462d7880 = 0;                       // singleton cleared first
FUN_140e64f70(this + 0x49);              // +0x248 vector<D3D12_SAMPLER_DESC> destructor
FUN_1408fb9b0();                         // +0x240 bookkeeping
FUN_140091650(this+0x45, ...);           // +0x228 effect map: erase all
free(*(this+0x45), 0x48);                //   free the 0x48 sentinel
if (this[0x44]) {                        // +0x220 mutex+name block
    _Mtx_destroy(this[0x44]);
    if (*(this[0x44]+0x28)) { free(name); *(this[0x44]+0x28) = 0; }
    free(this[0x44], 0x30);
}
FUN_140078790();                         // +0x230..+0x238 teardown
FUN_141e97b50(this);                     // CShaderManager::~CShaderManager
if (flags & 1) free(this, 0x260);
```

### 4.2 `Create` — `0x141d57a40` (vtable 3)

```c
if (!FUN_141e97d00(this)) return 0;          // CShaderManager::PreCreate
if (this[0x40] == 0) {                       // +0x200 == null
    p = new(0x90);
    p->vtbl = &vtbl_1451f34a0;               // CPSOCreator12
    p[1] = new(0x30) /*live map sentinel*/;
    p[3] = new(0x30) /*retired map sentinel*/;
    p[5] = new(0x10) /*list sentinel*/;
    p[0xe] = new(0x30) /*third map sentinel*/;
    *(u32*)(p+0x10) = 0; *(u8*)(p+0x84) = 0;
    p[0xc] = -1; p[0xd] = 0;
    this[0x40] = p;                          // +0x200
    if (p[0xc] == -1) p[0xc] = FUN_1400c9920(DAT_1462bc210, 1, -1, ...);   // async req #1
    if (*(u32*)(p+0x64) == -1) *(u32*)(p+0x64) = FUN_1400c9920(...);       // async req #2
    if (p[0xd] == 0) { p[0xd] = new(8); p[0xd][0] = name-object("CPSOCreator12"); }
    if (p[0x10] == 0) { q = new(0x30); q->vtbl = &vtbl_1451f4010; p[0x10] = q; }
    FUN_141d51e90(p);                        // CPSOCreator12::Init
}
return 1;
```

### 4.3 `Release` — `0x141d57c60` (vtable 4)

```c
FUN_141e97e60(this);                          // CShaderManager::Release (files, includes, async)
if (this[0x40]) {
    FUN_141d511d0(this[0x40]);                // CPSOCreator12 teardown / cache flush
    (*(*this[0x40]))(this[0x40], 1);          // CPSOCreator12 dtor
    this[0x40] = 0;
}
// root-signature cache: in-order walk of the tree at +0x238
for (n in tree(+0x238)) {
    (*(*(void**)n[6] + 0x10))(n[6]);          // release the per-entry object at node+0x30
    free(n, 0x38);
}
tree(+0x238)->head = self; *(this+0x240) = 0;
```

Note the root-signature cache is **only** destroyed here — there is no size limit, no LRU, no
eviction (§8.2).

### 4.4 `Update` — `0x141d57d80` (vtable 12)

Per-frame finalisation pass. Three phases:

1. **Effect list walk** (`+0x208`): for every list node, take the effect at `node[4]`.
   * if `effect+0x150 == 0` → skip (not loaded);
   * else `FUN_141cddc90(effect)` + `thunk_FUN_14f922d00(effect)` (unload / refcount--), and if
     `effect+0x151 != 0` the object is erased from the list;
   * otherwise it is appended to the vector at `+0x1a8` (or moved into it via `FUN_140090f10`).
2. **Shader-file re-scan**, only when `+0x218 & 1`: walk the shader-file map at `+0x188`; for each
   entry take the file at `node[8]`:
   * if the file is not loaded (`+0x150 == 0`) → look it up in the effect/PSO map (`+0x208`) and
     insert a new node if missing;
   * if it is loaded → `FUN_141cddc90` + `thunk_FUN_14f922d00` (release) and, when `+0x151 != 0`,
     move it into the vector at `+0x1a8`.
   Finally `+0x218 &= ~1`.
3. **PSO cache flush**:
   ```c
   FUN_141d51410(this[0x200]);                        // CPSOCreator12::Tick
   if (this[0x210]==0 && this[0x1a0]==0 && this[0x1a8]==this[0x1b0] &&
       this[0x1c0]==this[0x1c8] && *(this[0x200]+0x48)==0 &&
       *(int*)(this[0x200]+0x80)==0 && *(u8*)(this[0x200]+0x84)!=0 &&
       *(u8*)(*(this[0x200]+0x50)+8)==0 &&
       *(this[0x200]+0x58)+10000 <= *(u32*)(DAT_1462d7748+0x3d0))
   {
       *(u8*)(this[0x200]+0x84) = 0;                  // "cache dirty" cleared
       *(u64*)(this[0x200]+0x58) = frame;             // stamp
       if (diskCache && *(u8*)(diskCache+8)==0) {
           *(u8*)(diskCache+8) = 1;
           path = this[0xe0] + L"pso_cache.xml";      // <shader dir>pso_cache.xml
           diskCache->name = path;
           FUN_1400ca070(DAT_1462bc210, psoCreator[0x64], diskCache, 0, 0);   // save
       }
   }
   ```

**Disk cache file: `pso_cache.xml`**, written into the directory string at `+0xe0`
(= `<shader root>data/shaders/`), throttled to at most once per 10 000 frames and only when the
PSO cache is completely idle.

### 4.5 `SetShaderModelDefines` — `0x141d581e0` (vtable 15)

If the define container at `+0x58` already contains `"DIRECTX12"` (compared over the first 9
characters) the function returns immediately. Otherwise it adds `"DIRECTX12"` and then switches on
the device feature level `*(int*)(DAT_1462bc600 + 0x200)`:

| feature level | `DX_VERSION` | `VS/HS/DS/GS/PS_VERSION` | `*_max` |
|---|---|---|---|
| `0xb000` (11_0) | `DAT_1451f6ecc` | `DAT_1450dfe28` | `vs_5_0`, `hs_5_0`, `ds_5_0`, `gs_5_0`, `ps_5_0` |
| `0xb100` (11_1) | `DAT_1451f6f8c` | `DAT_1450dfe28` | same `5_0` set |
| `0xc000` (12_0) | `DAT_1451f8ef0` | `DAT_1451f8ef4` | `vs_5_1 … ps_5_1` |
| `0xc100` (12_1) | `DAT_1451f8f74` | `DAT_1451f8ef4` | `vs_5_1 … ps_5_1` |
| other | (none) | | |

Every write goes through `CShaderManager::SetDefine` (`0x141e99740`):

```c
c = FUN_141db4800(defines+8);          // already present?
if (!c) {
    this[0x180] = 1;                   // "defines changed"
    if (FUN_141db46f0(defines+8, name, value)) { (*(*defines+0x10))(defines); return 1; }
}
return 0;
```

The 5_0/5_1 choice therefore depends only on the D3D feature level, and the defines are what
select the precompiled variant inside the `.fxo`.

### 4.6 `CollectStaticSamplers` — `0x141d5a6b0` (vtable 26)

Rebuilds the manager's static-sampler array `+0x248` (stride `0x34` = `sizeof(D3D12_SAMPLER_DESC)`)
from a vector of sampler objects:

```c
resize(this+0x248, src.size());                 // grow / shrink, capacity via FUN_141d7aaa0
for (s in src) {
    dst = this[0x248] + *(u8*)(s + 0x41) * 0x34;   // slot index = sampler byte at +0x41
    dst->Filter        = *(u32*)(s+0x48);
    dst->AddressU      = *(u32*)(s+0x4c);
    dst->AddressV      = *(u32*)(s+0x50);
    dst->AddressW      = *(u32*)(s+0x54);
    dst->MipLODBias    = *(u32*)(s+0x58);
    dst->MaxAnisotropy = *(u32*)(s+0x5c);
    dst->ComparisonFunc= *(u32*)(s+0x60);
    dst->BorderColor   = (*(float*)(s+0x64) == DAT_14550d868) ? 2
                       : (*(float*)(s+0x70) == DAT_14550d868) ? 1 : 0;
    dst->MinLOD        = *(u32*)(s+0x74);
    dst->MaxLOD        = *(u32*)(s+0x78);
    *(u32*)(dst+0x28)  = *(u8*)(s+0x41);        // slot id
    *(u64*)(dst+0x2c)  = 0;
}
```

So the *manager* owns the static-sampler table, but the descriptors themselves are supplied from
outside (the caller's sampler vector).

### 4.7 `UnloadEffect` — `0x141d5a820` (vtable 27)

```c
if (!effect) return;
erase effect from vector +0x1a8;
FUN_141d6e610(this + 0x208, &effect);              // remove from the pending list
if (*(int*)(this[0x200] + 0x80) != 0)
    FUN_1400c9fe0(DAT_1462bc210, *(u32*)(this[0x200] + 0x60));   // cancel async PSO request
```

### 4.8 Object factories — vtables 18…24

| slot | address | alloc | vtable installed | notes |
|---:|---|---|---|---|
| 18 | `0x141d59b00` | `0x48` | `0x1451f3930` | 0x20-byte wstring + 4 qwords |
| 19 | `0x141d59b60` | `0x88` | `0x1451f3970` | `+0x40 = -1`, 6 qwords at `+0x48` |
| 20 | `0x141d59be0` | `0xa8` | `0x1451f3878` | all-zero payload |
| 21 | `0x141d59c80` | `0x1b0` | `0x1451f38c0` | **`CEffectFile12`**; `FUN_141e306b0` base ctor |
| 22 | `0x141d59cc0` | `0x370` | `0x1451f3a68` | **`CEffectFilePass12`**; `FUN_141e2ab30` base ctor; arg → `+0x10` |
| 23 | `0x141d59d30` | `0x88` | `0x1451f38f0` | id arg → `+0x68` **and** `+0x6c` |
| 24 | `0x141d59dd0` | `0x1b0` | `0x1451f36f8` | `FUN_141cdde10` base ctor, two 0x48 sentinels |

`0x141d59cc0` is the exact site that produces the `CEffectFilePass12` object with vtable
`0x1451f3a68` (12 slots, 0x370 bytes) already documented in `RD3D-SHADERS.md` §4.

### 4.9 `CShaderManager` base methods (shared, decompiled for context)

| address | role |
|---|---|
| `0x141e97670` | **ctor**: 9 directory wstrings, `CShaderIncludes`/`CShaderFiles`/`CShaderDefines`, 4 maps, `DAT_1462bc728 = this` |
| `0x141e97b50` | dtor (called by the derived dtor) |
| `0x141e97d00` | **`PreCreate`**: async handle, `InitDirectories`, include dir `data/shaders/include/` + mask `*.fxh`, then 3 setup calls |
| `0x141e97e60` | **`Release`**: cancel async, destroy the `+0x1c0` vector, free every entry of the file map `+0x188` |
| `0x141e98090` | **`Update`** (vtable 10): reload scan of the file map, `+0x1f8` handling, compile pump |
| `0x141e98230` | **`GetResourceCount`** (vtable 11): `(1c8-1c0)/8 + (1b0-1a8)/8 + *(u32*)(+0x1a0)` |
| `0x141e98260` | **`InitQualityDefines`**: `RD_FX_VERSION`, `SHADER_QUALITY`, `SHADER_AA_SAMPLES`, `MSAA_ENABLED`, `DISABLE_EYE_ADAPTATION`, `SHADER_LEAN`, `ENABLE_TOOL_DEBUG_SHADERS` |
| `0x141e99740` | **`SetDefine(name, value)`** (see §4.5) |
| `0x141e9a040` | **`InitDirectories`** (named) |

### 4.10 `CShaderManager::InitDirectories` — `0x141e9a040` (named)

```
base = <application dir>;                       // FUN_14007b0c0 / FUN_14004e610
if (base + L"data/shaders/" exists)  this[0x60] = base;   // FUN_14007c610 = directory_exists
log("Effect file root dir: '{}'")               // ShaderManager.cpp line 0x38a
if (this[0x20] == 0) {                          // no override path configured
    log("Using precompiled shader path: '...'") // line 0x3a3
    this[0xc0] = this[0xe0] = this[0x100] = this[0x120] = this[0x140] = this[0x160]
               = this[0x60] + L"data/shaders/";
} else {                                        // an explicit shader root was set on the engine
    path = this[0x10] (engine path); normalise '\\' -> '/'; strip drive prefix;
    if (!absolute) path = cwd + path;
    this[0xc0..0x160] = path;                   // 6 copies
}
// append a trailing separator to each of the six directories if missing ('/' or '\')
```

The six directory slots `+0xc0, +0xe0, +0x100, +0x120, +0x140, +0x160` are the search roots for the
six shader stages/variants. `+0xe0` is the one used to build `pso_cache.xml` (§4.4).

### 4.11 `CShaderManager12::GetD3DRootSignature` — `0x141d5a0d0` (named)

Signature: `ID3D12RootSignature** GetD3DRootSignature(D3D12_ROOT_SIGNATURE_DESC* desc, u64* outHash, void** outBlob)`
(the real 4th argument is unused in the body; the decompiler shows `param_1` as `this`, but the
function **ignores it** and uses `DAT_1462d7880`).

```c
mgr = DAT_1462d7880;
h = 0x811c9dc5;                                  // FNV-1a 32
h = h * 0x1000193 ^ desc->Flags;                 // desc+0x20
*outHash = h;
for (s = desc->pStaticSamplers; s < pStaticSamplers + desc->NumStaticSamplers*13; s++)
    h = h * 0x1000193 ^ *s;                      // 13 dwords = 0x34 bytes each
*outHash = h;
for (i = 0; i < desc->NumParameters; i++) {
    p = (u32*)(desc->pParameters + i*0x20);
    if (p[0] == D3D12_ROOT_PARAMETER_TYPE_DESCRIPTOR_TABLE) {
        h = h*0x1000193 ^ p[6];                  // ShaderVisibility
        for (r = (u32*)p[4]; r < (u32*)p[4] + p[2]*5; r++)   // 5 dwords = 0x14 per range
            h = h*0x1000193 ^ *r;
    } else {
        for (k = 0; k < 8; k++) h = h*0x1000193 ^ p[k];      // whole 0x20 parameter
    }
    *outHash = h;
}
lock(mgr + 0x220);
n = tree_find(mgr + 0x238, h);                   // std::map<u64, Entry>
if (n == end || h < n->key || n == head) {       // miss
    slot = FUN_141d6d0b0(mgr + 0x238, &h);       // insert default entry
    slot->valid = 0; slot->sig = 0;
    hr = D3D12SerializeRootSignature(desc, D3D12_ROOT_SIGNATURE_VERSION_1, &blob, &err);
    if (hr != 0) {
        log("Root signature serialization failed: {}", err->GetBufferPointer());  // line 0x1cf
        err->Release(); blob->Release();
        unlock; return 0;
    }
    dev = *(ID3D12Device**)(DAT_1462bc600 + 0x1f8);
    hr = dev->vtbl[0x80/8](dev, /*nodeMask*/1, blob->GetBufferPointer(), blob->GetBufferSize(),
                           &IID_ID3D12RootSignature /* 0x1451f2e28 */, &sig);
    blob->Release();
    if (hr != 0) {
        log("Root signature creation failed!\n");     // line 0x1d9
        unlock; return 0;
    }
    slot->sig = sig;  slot->valid = 1;
}
result = FUN_141d6d0b0(mgr + 0x238, &h);         // re-find and return the entry
unlock(mgr + 0x220);
return result;
```

`0x1451f2e28` = GUID `{C54A6B66-72DF-4EE8-8BE5-A946A1429214}` = `IID_ID3D12RootSignature`
(hex dump: `66 6b 4a c5 df 72 e8 4e 8b e5 a9 46 a1 42 92 14`).

---

## 5. Load path: file → parse → cache → D3D12 object

### 5.1 The two caches

| cache | location | key | value | lifetime |
|---|---|---|---|---|
| compiled effects | `CShaderManager12+0x228` `std::map` | effect name (`std::wstring`) | `CEffectFile*` (the 0xa0 "compiled effect") | until `Release` |
| root signatures | `CShaderManager12+0x238` `std::map` | FNV-1a-32 of the `D3D12_ROOT_SIGNATURE_DESC` | `{u8 valid; ID3D12RootSignature* sig}` + a per-entry object released through `vtable+0x10` | until `Release` |
| PSOs (in memory) | `CPSOCreator12+0x08` / `+0x18` | FNV-1a-32 over the 5 shader blobs (+ the 6th blob when present) | `ID3D12PipelineState*` | aged, see §8.3 |
| PSOs (on disk) | `<shader dir>/pso_cache.xml` | same hash | serialized PSO blob passed as `D3D12_CACHED_PIPELINE_STATE` | rewritten when idle, ≥10 000 frames apart |

### 5.2 Step by step

```
1. The .fxo is a FileDB v3 record (EffectFile/Shaders/<none>/ByteCode = DXBC).
   The FileDB reader walks the record tree and calls the effect-file visitor methods.

2. CEffectFile12 node visitor (vtable 0x1451f3780):
      [4] 0x141d4a4c0   RootSignature assignment  ("RootSignature assignment must have exactly
                         one assignment value!")
      [5] 0x141d4a660   LoadEffect   <-- the main entry
      [6] 0x141d24e90
      [7] 0x141d48f10

3. CEffectFile12::LoadEffect (0x141d4a660):
      name = record->child(0)->name();                  // vtbl+0x70 / +0xb8
      lock(mgr+0x220);
      GetEffect(name, &effect, &existed);               // 0x141d59e90
      if (!existed) {
          flags = 0;
          for (child in record->children())             // vtbl+0x88 count, +0x70 index
              flags |= lookup(effect + 0x190, child->name())->u16;
                                                         // 0xffff short-circuits to "all"
                                                         // miss -> log "Invalid root-signature flag: %s"
          effect->stageMask(+0x58) = flags;
          rootDeclList = record->child(2);
          effect->rootSigElements(+0x60).reserve(count);
          for (decl in rootDeclList)                    // node kind selects the handler
              FUN_141d4adc0 / FUN_141d4abc0 / FUN_141d4afc0 (0x141d4a660 body)
      }
      unlock;

4. CShaderManager12::GetEffect (0x141d59e90):
      lock(mgr+0x220);
      if (mgr->effectMap(+0x228) has name) { *out = entry; *existed = 1; }
      else {
          e = new(0xa0);
          FUN_141d63bc0(e, name, hasOwnRootSig, 0);     // 0xa0 object initialiser
          e->rootSigElements(+0x60).reserve(6);
          insert {name -> e};
          *out = e; *existed = 0;
      }
      unlock;

5. Per-pass objects: manager vtable slot 22 (0x141d59cc0) makes the 0x370 CEffectFilePass12
   (vtable 0x1451f3a68).  Its .fxo deserializer (vtable[10] = 0x141e2b030, documented in
   RD3D-SHADERS.md §4) fills the per-stage shader blobs at +0x2f8 / +0x300 / +0x308 / +0x310 /
   +0x318 / +0x320.  Each blob is an ID3DBlob-like object:
       vtbl+0x18 = GetBufferPointer()
       vtbl+0x20 = GetBufferSize()

6. CEffectFile12::Finalize (0x141d4ef90, vtable[2] of 0x1451f38c0):
      if (effect->compiled(+0x1a8) == 0 || effect->compiled->shared(+0x5d)) {
          name = printf("%ls | %s[ | %u passes]", stage, ownName, passCount);
          e = new(0xa0);
          FUN_141d63bc0(e, name, anyPassHasRootSig, 0);
          effect->compiled(+0x1a8) = e;
          FUN_141d652e0(e, previous);                   // copy root-sig name + element list
          if (e->stageMask(+0x58) == 0xffff) {
              mask = 0x3f;
              for (p in passes) {                       // bit i+1 <=> blob i present
                  if (!p->blob[0] (+0x2f8)) mask &= ~0x02;
                  if (!p->blob[1] (+0x300)) mask &= ~0x04;
                  if (!p->blob[2] (+0x308)) mask &= ~0x08;
                  if (!p->blob[3] (+0x310)) mask &= ~0x10;
                  if (!p->blob[4] (+0x318)) mask &= ~0x20;
              }
              e->stageMask = mask;                      // bit0 always kept
          }
          for (p in passes) FUN_141d475d0(p->bindings(+0x328), e, owner, multiPass);
          FUN_141d63cc0(e);                             // build the root signature  (below)
      }
      for (p in passes) (*(*p + 0x18))(p, owner);        // per-pass init/compile

7. CEffectFile12::BuildRootSignature (0x141d63cc0):
      if (compiled->stageMask(+0x58) == 0xffff || compiled->shared(+0x5d) || compiled->own(+0x40))
          return;                                        // nothing to build
      desc.NumParameters(+0x70) = elementCount;
      resize desc.parameters vector (0x20 each);
      for (el in compiled->rootSigElements(+0x60)) {      // stride 0x28
          copy 4 dwords (el+0x08) + 2 qwords (el+0x18) into a D3D12_ROOT_PARAMETER;
          accumulate root cost into compiled->+0x5a
              (descriptor table: +1, 32-bit constants: +N, CBV/SRV/UAV: +2);
          de-duplicate descriptor ranges into a map keyed by
              (rangeType, numDescriptors, baseShaderRegister, registerSpace);
      }
      compiled->rootSig(+0x48) = GetD3DRootSignature(&desc, &compiled->hash(+0x50));
      clear the 0x30-stride binding table at +0x78; clear the list at +0x90;
      merge each pass's binding tables (0x50/0x58-stride) into the effect's
          CB / SRV / sampler tables via FUN_141d475d0 -> FUN_141d654d0(kind 1/2/3, ...);
```

### 5.3 Where the DXBC bytes are consumed

`CShaderFiles` (object at `CShaderManager+0x50`, vtable `0x1451faaf8`) is the shader-file layer:

| slot | address | role |
|---:|---|---|
| 0 | `0x141db5020` | dtor |
| 6 | `0x141db5570` | **compile/parse one shader file** |
| 10 | `0x141fbefc0` | release |
| 11 | `0x141db5860` | path split (directory / file name, both `/` and `\`) |

`0x141db5570` (slot 6) is the hand-off point:

```c
if (file && file->valid(+0x41) && file->blob(+0x38)) {
    blob  = file->blob;                       // +0x38
    bytes = blob->data;  len = blob->size;    // *blob, *(u32*)(blob+8)
    stream = new(0x70);  stream->vtbl = 0x145050ad8;
    mem_stream_init(stream, bytes, len);      // FUN_144416a90
    FUN_141e15820(this + 0x40, <out>, file->+0x58, <name>, 4, stream);
                                              // DXBC container reader: RDEF/ISGN/OSGN/STAT/SHDR
}
return 1;
```

`FUN_141e15820` is the DXBC parser: it is what turns the raw `DXBC` chunk stream into the
reflection data (input signature → `BuildInputLayout`, cbuffer/register map → name-based cbuffer
resolution).

`CShaderIncludes` (object at `+0x48`, vtable `0x1451fa800`) holds the `*.fxh` include set
configured in `PreCreate` (`data/shaders/include/`, mask `*.fxh`).

---

## 6. Stage binding — VS / HS / DS / GS / PS / CS

**There is no per-stage `ID3D12Device::CreateVertexShader` / `CreatePixelShader` call anywhere in
this layer.** The engine never materialises `ID3D12Shader*` objects: the DXBC blobs are handed
straight to the pipeline-state descriptor.

Evidence:

* the five blobs live at `CEffectFilePass12 +0x2f8, +0x300, +0x308, +0x310, +0x318` and are
  consumed by `CreateGraphicsPipelineStateObject` (`0x141d4ba70`) as
  `{GetBufferPointer(), GetBufferSize()}` pairs (`vtbl+0x18` / `vtbl+0x20`) inside the
  `D3D12_GRAPHICS_PIPELINE_STATE_DESC`;
* the sixth slot `+0x320` is only hashed for the "custom PSO" path
  (`0x141d4b620` → `FUN_141d51bc0(CPSOCreator12, …)`) and released by `Initialize`;
* the only device COM calls observed in this layer are `vtbl+0x80` (CreateRootSignature) and
  `vtbl+0x58` (CreateGraphicsPipelineState);
* `D3DCompile` / `D3DCreateBlob` are imported but their import thunks (`0x159a3b146`,
  `0x159a3b154`) have **no** `E8`/`E9` caller in the image (`CallScan`), and the IAT slots
  `0x159a44190` / `0x159a44180` are referenced only by those thunks (`RipScan`) — dead imports.

**Effect-stage → D3D12 stage mapping** (from `CEffectFilePass12` offsets, `RD3D-SHADERS.md` §4.1):

| blob slot | pass offset | D3D12 stage |
|---|---|---|
| 0 | `+0x2f8` | vertex shader |
| 1 | `+0x300` | hull shader |
| 2 | `+0x308` | domain shader |
| 3 | `+0x310` | geometry shader |
| 4 | `+0x318` | pixel shader |
| 5 | `+0x320` | extra stage (compute / custom PSO variant), not part of the graphics PSO hash |

The effect-level **stage mask** at `compiled effect +0x58` (u16) is a bitfield built in
`0x141d4ef90`: bit `i+1` is cleared when blob `i` is absent, bit 0 is always kept; the value
`0xffff` means "not yet computed / all stages".

Compute is a separate path: `execute` statements in a post sequence create compute passes
(`RD3D-SHADERS.md` §6.1) which use the same `CPSOCreator12` but `CreateComputePipelineState`.

---

## 7. Input layouts — who owns the semantic table

`CEffectFilePass12::BuildInputLayout` is `0x141d4d050` (586 bytes, in the effect-pass TU —
`EffectFilePass12.cpp`). It does **not** talk to the shader manager:

```c
FUN_141d4cdc0(this, &decl);                   // the pass's vertex-input declaration
FUN_141db6a70(&decl, &tmp);                   // expand into 0x24-byte intermediate records
out.reserve(tmp.count);
for (e in tmp) {                              // e = 9 dwords
    D3D12_INPUT_ELEMENT_DESC d;
    d.SemanticName      = (&semanticTable_1451fd4a0)[e[-2]];       // 8 static names
    d.SemanticIndex     = e[0];
    d.Format            = (&formatTable_1451f4f30)[e[-1]];         // EFormat -> DXGI_FORMAT
    d.InputSlot         = e[4];
    d.AlignedByteOffset = e[1];
    d.InputSlotClass    = (e[-3] != 0);                            // per-vertex / per-instance
    d.InstanceDataStepRate = (&slotClassTable_1451f4038)[e[-3]];
    out.push_back(d);                                             // stride 0x20
}
```

`D3D12_INPUT_ELEMENT_DESC` = `0x20`, matching the `(end-begin) >> 5` element count used by
`CreateGraphicsPipelineStateObject`.

The semantic table at **`0x1451fd4a0`** (8 entries, array of `char*`):

| index | string | address |
|---:|---|---|
| 0 | `SV_POSITION` | `0x1451ec520` |
| 1 | `NORMAL` | `0x1451ec570` |
| 2 | `TANGENT` | `0x1451ec568` |
| 3 | `BINORMAL` | `0x1451ec5c0` |
| 4 | `TEXCOORD` | `0x1451ec5b0` |
| 5 | `COLOR`-class semantic | `0x1451ec644` |
| 6 | `BLENDWEIGHT` | `0x1451ec638` |
| 7 | `BLENDINDICES` | `0x1451ec658` |

**Ownership answer:** the semantic table, the `EFormat`→`DXGI_FORMAT` table (`0x1451f4f30`) and the
input-slot-class table (`0x1451f4038`) are **static `.rdata` tables of the effect-pass translation
unit**. `CShaderManager12` does not own them and is never consulted: `RipScan` over
`DAT_1462d7880` returns exactly 12 code sites (listed in §8.1) and none of them is `0x141d4d050`
or `0x141d4d2a0`.

---

## 8. Root-signature lifetime, invalidation, and hot reload

### 8.1 Every code site that touches the shader-manager singleton

`RipScan 0x1462d7880` (raw RIP-relative scan of all executable blocks):

| site | function | role |
|---|---|---|
| `0x141d37c4b` | `0x141d378e0` | factory: writes the singleton |
| `0x141d4a54d` | `0x141d4a4c0` | root-sig assignment: looks up an effect by name |
| `0x141d4a6d2` | `0x141d4a660` | LoadEffect: locks the mutex |
| `0x141d4b73c` | `0x141d4b620` | PSO creation: `mgr+0x200` |
| `0x141d4b8bc` | `0x141d4b880` | PSO release: `mgr+0x200` |
| `0x141d4bf52` | `0x141d4ba70` | `CreateGraphicsPipelineStateObject`: `mgr+0x200` |
| `0x141d59ebd` | `0x141d59e90` | GetEffect: mutex + effect map |
| `0x141d5a101` | `0x141d5a0d0` | GetD3DRootSignature |
| `0x141d63e11`, `0x141d63ec8` | `0x141d63cc0` | BuildRootSignature |
| `0x141d660d9`, `0x141d6611a` | `0x141d65f60` | effect/technique binding helper |

Twelve sites total — the shader manager is a very closed subsystem.

### 8.2 Root-signature cache

* **Key:** FNV-1a-32 (`0x811c9dc5`, `0x1000193`) over `Flags`, all static samplers (13 dwords
  each) and every root parameter (8 dwords, or `ShaderVisibility` + 5 dwords per descriptor
  range). The hash is written back to the caller (`*outHash`, which
  `CEffectFile12::BuildRootSignature` stores at `compiled+0x50`).
* **Value:** a 16-byte record — `{u8 valid; ID3D12RootSignature* sig;}` — plus a second object
  reachable at node `+0x30` that is released through `vtable+0x10` when the map is destroyed.
* **Insert:** `FUN_141d6d0b0` (`std::map::operator[]`-style) inserts a zeroed entry *before*
  serialization, so a failed creation leaves a `{valid=0, sig=0}` node behind.
* **Eviction:** none. There is no size cap, no age field and no invalidation path other than
  `Release` (vtable slot 4, `0x141d57c60`), which walks the whole tree, releases each entry and
  frees the 0x38-byte nodes.
* **What invalidates it:** only device/shader-manager teardown. The root signature is keyed by
  the *descriptor*, not by the effect, so two effects with identical descriptor tables share one
  `ID3D12RootSignature`.
* **Failure handling:** a serialization failure logs `"Root signature serialization failed: {}"`
  with the error blob (`ShaderManager12.cpp:0x1cf`); a creation failure logs
  `"Root signature creation failed!\n"` (`0x1d9`); both release the blobs and return 0, and the
  caller (`BuildRootSignature`) leaves `compiled+0x48 == 0`.

### 8.3 PSO cache lifetime (the part the manager owns)

* `CPSOCreator12` (`+0x200`) keeps two maps: live PSOs at `+0x08` and retired PSOs at `+0x18`
  (key = the PSO pointer itself, value carries a frame stamp from `DAT_1462bc608+0x5b0`).
* `0x141d4b880` (`CEffectFilePass12::ReleasePSOs`) decrements the refcount at `PSO+0x50`; at zero
  the PSO is moved from the live map into the retired map together with the current frame stamp.
* `0x141d57d80` (manager vtable 12) ticks the creator (`0x141d51410`), then — only when
  everything is idle — marks the disk cache dirty and writes `pso_cache.xml` via
  `FUN_1400ca070(DAT_1462bc210, creator[0x64], state, 0, 0)`.
* `0x141d4b620` (`CEffectFilePass12::CreatePSOs`) builds the 8 PSOs at `+0x330..+0x368`, one per
  state block, either through `0x141d4ba70` (standard path) or through
  `FUN_141d51bc0(creator, …)` (the 6th-blob "custom PSO" path, hashed with FNV-1a over the extra
  blob at `+0x320`).

### 8.4 Hot reload

Yes, there is a hot-reload path, and it is data-driven (no compiler):

1. `CShaderManager::Update` (`0x141e98090`, vtable 10) runs every frame.
2. If `+0x1f8 != 0` it walks the shader-file map at `+0x188`; for each file it compares a
   timestamp/path token produced by `FUN_140051850(&tok, L"gui")` against the file's own name
   (`FUN_140051a30`). Files whose name does **not** contain `L"gui"` have their `+0x150`
   ("loaded") flag cleared, which forces a reload. `L"gui"` is a 3-character wide literal at
   `0x14520be78` — UI shaders are excluded from reloading.
3. The compile pump `FUN_141e9c9d0(this, *(u32*)(DAT_1462d7748+0xdc))` processes the pending
   queue; finished objects are released from the vector at `+0x1a8`.
4. Manager vtable slot 25 (`0x141d59e80`) is the explicit invalidator: `+0x218 |= 1`, which makes
   the next `Update` (vtable 12) re-scan the file list.
5. Debug: `ENABLE_TOOL_DEBUG_SHADERS` is one of the quality defines set by `0x141e98260`
   (§4.9), and `CShaderManager::PreCreate` installs the `data/shaders/include/` + `*.fxh`
   include search path (`0x141e97d00`). The `"// Referencing precompiled binary file \""` literal
   at `0x1451ec538` shows the file layer synthesises a stub source that only references the
   precompiled blob — i.e. even in "source" mode the DXBC comes from the `.fxo`, never from
   `D3DCompile`.

---

## 9. NOT FOUND

### 9.1 The `CRenderEngine` fill loop for the manager table

No code writes `CreateManager(i)` into `CRenderEngine + 0xf0 + i*8`. `ByteFind` over the ten most
likely `mov [base + index*8 + 0xf0], rax` encodings
(`488984dff0000000`, `…def0…`, `…f3f0…`, `…f7f0…`, `…f1f0…`, `…eff0…`, `…fbf0…`, `…fef0…`,
`…f5f0…`, `…fdf0…`) returned **zero** hits, and the corresponding load forms
(`488b84??f0000000`) returned zero as well. `Callers`/`CallScan` on `0x141d378e0` also return no
caller, which is consistent with a virtual dispatch through `0x1451f3fb8+0x38` — but the call site
was not located.

**Consequence:** manager id **4** is verified (factory `switch`); the slot `+0x110` is arithmetic,
not observed. `..\..\archive\testings\CRENDERENGINE.md` §3 additionally labels `+0x230` as the manager table, which the
evidence in `0x141c42170` contradicts (see §1). Both files should be reconciled by whoever owns
`CRenderEngine`.

### 9.2 A separate `CShaderManager12` constructor

There is none. Construction is the `case 4:` block of `0x141d378e0`; the base ctor is
`0x141e97670`. Any symbol table that expects `CShaderManager12::CShaderManager12` will not find it.

### 9.3 `ID3D12Device::Create*Shader`

Not present (see §6). The only device COM calls reachable from the shader layer are
`vtbl+0x80` (CreateRootSignature) and `vtbl+0x58` (CreateGraphicsPipelineState). The imports
`D3DCompile` (`0x159a44190`) and `D3DCreateBlob` (`0x159a44180`) exist but their thunks
`0x159a3b146` / `0x159a3b154` are unreferenced.

### 9.4 Per-method `__FUNCTION__` names for the other 27 vtable slots

`ShaderManager12.cpp` contains exactly one log site. All other slot names in §3 are structural
inferences from the slot order and body; only `GetD3DRootSignature` and `InitDirectories` are
literal-backed.

### 9.5 The `.fxo` deserializer itself

`0x141e2b030` (`CEffectFilePass12` vtable[10]) is owned by the shader/effect-file dossier
(`RD3D-SHADERS.md` §4) and was not re-derived here. What this document adds is the *manager-side*
hand-off: the pass factory (vtable slot 22), the blob offsets, and the effect-level
`RootSignatureName` / root-sig element list construction.

### 9.6 `CShaderDefines` (vtable `0x1451fabf8`) internals

Only its use is recovered (`SetDefine` → `FUN_141db46f0`, notify via `vtable+0x10`, 0x40-byte
`{wstring name; wstring value}` entries). Its own methods were not decompiled.

### 9.7 `pso_cache.xml` on-disk schema

The writer is `FUN_1400ca070` (a generic "save this state object" call into the FileDB layer); the
serialized XML schema was not decoded. `CPSOCreator12+0x50` is the state object whose `+0x08` byte
is the dirty flag and `+0x10` the file name.

---

## 10. Cross-reference index (address → role)

| address | role |
|---|---|
| `0x140068c00` | `return 0` stub used in several slots |
| `0x141c376e0` | `CRenderEngine::CRenderEngine` (0x410, zeroes `+0xf0..+0x2f8`) |
| `0x141c42170` | engine pass loop; indexes the **renderer** table at `+0x230` |
| `0x141d378e0` | `CRenderEngine12::CreateManager(int)` — case 4 = shader manager |
| `0x141d4a4c0` | effect-node visitor: `RootSignature = <name>` assignment |
| `0x141d4a660` | `CEffectFile12::LoadEffect` — `.fxo` record → effect cache |
| `0x141d4b620` | `CEffectFilePass12::CreatePSOs` (8 state blocks) |
| `0x141d4b880` | `CEffectFilePass12::ReleasePSOs` (refcount → retired map) |
| `0x141d4d050` | `CEffectFilePass12::BuildInputLayout` |
| `0x141d4d2a0` | `CEffectFilePass12::DebugCheckRenderTargetFormat` (file-attributed) |
| `0x141d4ef90` | `CEffectFile12::Finalize` (stage mask, pass merge, root sig) |
| `0x141d4f340` | `CEffectFile12::Deserialize` (`RootSignatureName` lookup) |
| `0x141d59e90` | `CShaderManager12::GetEffect` (effect cache) |
| `0x141d5a0d0` | `CShaderManager12::GetD3DRootSignature` (named) |
| `0x141d5a6b0` | `CShaderManager12::CollectStaticSamplers` |
| `0x141d5a820` | `CShaderManager12::UnloadEffect` |
| `0x141d63bc0` | compiled-effect (0xa0) initialiser |
| `0x141d63cc0` | `CEffectFile12::BuildRootSignature` |
| `0x141d652e0` | `CEffectFile12::CopyRootSignatureDecl` |
| `0x141d475d0` | `CEffectFile12::AddPass` (merges pass binding tables) |
| `0x141db5570` | `CShaderFiles` slot 6 — DXBC blob → reflection parser |
| `0x141e97670` | `CShaderManager::CShaderManager` |
| `0x141e97d00` | `CShaderManager::PreCreate` (`data/shaders/include/`, `*.fxh`) |
| `0x141e97e60` | `CShaderManager::Release` |
| `0x141e98090` | `CShaderManager::Update` (hot reload) |
| `0x141e98260` | `CShaderManager::InitQualityDefines` |
| `0x141e99740` | `CShaderManager::SetDefine` |
| `0x141e9a040` | `CShaderManager::InitDirectories` (named) |
