# RD3D render map — `CRenderEngine`, render passes, renderers, managers

Game: 1800        Topic: reference
Status: current
Last verified: 2026-11-02 (doc)
Supersedes: -        Superseded by: -

Date: 2026-11-02
Binary: `Anno1800.exe` (engine `AnnoEngine`, game project `Anno7`), PE x86-64, image base `0x140000000`
Ghidra 12.2, project `ghproj/Anno1800` (272,473 functions), all work done with `-readOnly`.
Raw verbatim decompilations for every function below: `RD3D-DECOMPILED.txt`.
Vtable slot dumps: `RD3D-VTABLES.md`.

Evidence rule used throughout: a function is only *named* when the binary itself proves it
(the engine writes `"rd3d::Class::Method"` + `__FILE__` + line into its log object at the
top of the function, e.g. `"rd3d::CRenderEngine::Create"` /
`"D:\Projects\Anno7\Source\Components\RenderEngine\Common\RenderEngine.cpp"`).
Everything else is labelled `FUN_xxxxxxxx` plus a role inferred from the code, and the
inference is stated. There is no usable MSVC RTTI in this image (the `.?AV…` strings are
3–4 character IDs such as `.?AVBAB`), so no class name can be recovered from RTTI.

---

## 0. Corrections to the earlier notes (evidence-backed)

| earlier claim | corrected | evidence |
|---|---|---|
| `CRenderEngine` vtable = `0x1451f1968` | `0x1451f1968` is **`CEngineSettings`**. `CRenderEngine` is `0x1451f5638` (device type 0) / `0x1451f3fb8` (device type 1) | `CRenderEngine::Create` allocates 0x1b8 and calls `0x141c34cd0`, which writes the literal `"CEngineSettings"` into the object; the real engine is 0x410 bytes, ctor `0x141c376e0`, vptr overwritten in `0x141c43a10` |
| managers at `+0x230..+0x300` (26), renderers at `+0xf0..+0x230` (40) | **swapped**: `+0xf0..+0x230` = **40 managers**, `+0x230..+0x300` = **26 renderers** | `Create` fills `+0xf0` with 40 objects from vtable `+0x38` = `CreateManager` (factory has 40 cases 0..0x27); `+0x230` with 26 objects from vtable `+0x30` = `CreateRenderer` (factory has 26 cases 0..0x19) |
| `BeginFrame` is the only frame driver | `BeginFrame` `0x141c40ce0` **and** `EndFrame` `0x141c412f0` | `EndFrame` walks the same tables and is called from `0x141c54de8` (`FUN_141c54c40`) |

---

## 1. Method inventory

`slot` = vtable slot of the object the method belongs to (`CRenderEngine` = `0x1451f5638`).
`called-from` was produced with `Callers.java`.

| address | class::method | slot | called-from | notes |
|---|---|---|---|---|
| `0x141c34cd0` | `CEngineSettings::CEngineSettings` | — | `0x141c3f810` (`Create`) | 0x1b8 bytes; writes `"CEngineSettings"`; vptr `0x1451f1968`; quality defaults |
| `0x141c35110` | `CEngineSettings::~CEngineSettings` | 0 | — | clears `DAT_1462bc5e8`, frees 0x1b8 |
| `0x141c35170` | `CEngineSettings::LoadDefaultXml` | — | `0x141c3f86x` (`Create`) | loads `data/config/engine/enginesettings/default.xml`, or `extended.xml` when `*(this+0xe5) & 2` |
| `0x141c352e0` | `CEngineSettings::ReadXml` | — | `0x141c356d0`→`0x141c35560` | parses `EngineSettings`/`ViewDistance`/`QualityLevel%d`; writes `+0x4c..+0x7c` |
| `0x141c35560` | `CEngineSettings::LoadFromXmlDocument` | 6 | (virtual) | validates the XML doc, opens `EngineSettings`, calls `ReadXml` |
| `0x141c356d0` | `CEngineSettings::Apply` | 11 | (virtual) | calls own vtable `+0x30`, then `FUN_141c42600(engine, this+8, -3)` |
| `0x141c35770` | `CEngineSettings::SetQualityBlock` | — | `0x141c42600` | clamps 13 quality ints, sets dirty bits in `+0x1b0` |
| `0x141c376e0` | `CRenderEngine::CRenderEngine` | — | `0x141c43a56`, `0x141c43a87` | 0x410 bytes, vptr `0x1451f18c0`, zeroes all 40+26 slots, creates `CTempAllocatorInternal` |
| `0x141c37ab0` | `CRenderEngine::~CRenderEngine` (body) | — | `0x141c37a7f`, `0x141d1d047`, `0x141d37707` | frees vectors at `+0x318`, `+0x330`, `+0x348`, `+0x360` |
| `0x141c37a70` | `CRenderEngine` deleting destructor | — | — | calls dtor body, frees 0x410 |
| `0x141c43a10` | `CRenderInterface::CreateEngine` | — | `0x1400e2518` (`FUN_1400e2320`) | allocates 0x410, chooses backend vtable from `*param_3`, calls `Create`; then builds render-target containers |
| `0x141c43ba0` | `CRenderInterface::ReleaseEngine` | — | `0x141c43a10` | releases the interface's 8 vectors + engine |
| `0x141c3f7b0` | `CRenderEngine::Create` | — | `0x141c43ac2` | full init sequence (below) |
| `0x141c402e0` | `CRenderEngine::CopySettings` | — | `Create` | copies the 0x58-byte settings block from `param_2` |
| `0x141c40500` | `CRenderEngine::ReleaseAll` | — | `Create`, dtor | releases managers/renderers/sessions |
| `0x141c40930` | `CRenderEngine::TestDevice` | — | `0x141c40d17` (`BeginFrame`) | device test, retry loop with `Sleep(1000)` |
| `0x141c40b60` | `CRenderEngine::EssentialsLoaded` | — | `TestDevice` | polls 26 renderers `+0x28`, 40 managers `+0x30`, sessions `+0x18`/`+0x20` |
| `0x141c40ce0` | `CRenderEngine::BeginFrame` | — | `0x141c5c9e3` (`FUN_141c5c930`), `0x141c618de` (`FUN_141c612b0`) | frame start |
| `0x141c412f0` | `CRenderEngine::EndFrame` | — | `0x141c54de8` (`FUN_141c54c40`) | frame end, GPU timing, deferred markers |
| `0x141c3db80` | `CRenderEngine::DefineRenderPassIO` | — | `0x141c398e0` (~150 call sites) | appends a 0x40-byte I/O record to a pass renderer |
| `0x141c3d9f0` | `CRenderEngine::RegisterPass` | — | `0x141c389b0` (70 call sites; 73 xrefs incl. 3 data) | binds (pass id, renderer idx, callback, name) |
| `0x141c3dcd0` | `CRenderEngine::ApplyRenderScale` | — | `FUN_141c398e0` | scales two ints by the dynamic-resolution factor |
| `0x141c3dd70` | `CRenderEngine::CreateManager` (generic) | — | `0x141d1d416`, `0x141d37db7` | 40-case switch |
| `0x141d1d0b0` | `CRenderEngine::CreateManager` (variant 0) | 7 | (virtual) | 7 overrides, falls back to `0x141c3dd70` |
| `0x141d378e0` | `CRenderEngine::CreateManager` (variant 1) | 7 | (virtual) | same overrides, falls back to `0x141c3dd70` |
| `0x141c3e920` | `CRenderEngine::CreateRenderer` | 6 | `0x141d1d0a0` (thunk) | 26-case switch |
| `0x141c37c30` | `CRenderEngine::CreatePassRenderers` | — | `0x141c3fe71` (`Create`) | pass id → pass-renderer object |
| `0x141c389b0` | `CRenderEngine::RegisterPasses` | — | `0x141c3fe79` (`Create`) | the whole pass graph, 70 registrations |
| `0x141c398e0` | `CRenderEngine::DefineAllRenderPassIO` | — | `0x141c3fed7` (`Create`) | ~150 `DefineRenderPassIO` calls |
| `0x141c41ad0` | `CRenderEngine::CreatePassRendererEx` | — | `0x141c37c30` | creates pass renderers 1 and 3 |
| `0x141c38930` | `CRenderEngine::BindRenderTargets` | — | `0x141c37c30` | links pass renderer `+0x18[i]` to another pass renderer's `+0x18[j]`, appends to `+0x188` |
| `0x141c41f80` | `CRenderEngine::BeginShadowFrame` | — | `0x141c41520` (`EndFrame`) | 4 cascade scopes + executes ready passes |
| `0x141c42170` | `CRenderEngine::ExecutePassList` | 2 | (virtual) | iterates a pass object's 0x20-byte records |
| `0x141c423d0` | `CRenderEngine::ExecutePass` | — | `0x141c420e3` | same for one pass |
| `0x141c42600` | `CRenderEngine::ApplySettings` | — | `0x141c3f9f7`, `0x141c3fa0b`, `0x141c35749`, `0x1400e87ae` | settings → device + manager notification |
| `0x141c42b00` | `CRenderEngine::ResetPassTargets` (decompiled: clears `pass+0x90=pass+0x88`, `pass+0xc8=pass+0xc0`, then builds resource-dependency descriptors for the ids in `+0x360`) | — | `0x141c412f0` | **not** a "pass-less path" |
| `0x141c42960` | `CRenderEngine::EndFrameGpuMarkers` | — | `0x141c412f0` | Aftermath/GPU marker flush |
| `0x141c39500` | pass callback (Terrain Reflection) | — | `RegisterPasses` | `FUN_141de4c10(r,3,7); FUN_141de4c10(r,4,8)` |
| `0x141c39550` | pass callback (Terrain, opaque) | — | `RegisterPasses` | `FUN_141de4c10(r,2,2); (r,0,0); (r,1,1)` |
| `0x141c39400` | pass callback (Terrain Shadow) | — | `RegisterPasses` | `FUN_141de4c10` variants |
| `0x141c395c0` | pass callback (renderer 0x0f) | — | `RegisterPasses` | — |
| `0x141c39640` | pass callback (Opaque Ghost Effects) | — | `RegisterPasses` | — |
| `0x141c396b0` | pass callback (Opaque Arrows) | — | `RegisterPasses` | — |
| `0x141c397d0` | pass callback (Transparent Debug) | — | `RegisterPasses` | — |
| `0x141c39830` | pass callback (CloudLayer/Rain/Snow) | — | `RegisterPasses` | — |
| `0x141c39480` | pass callback (Ghost Shadows) | — | `RegisterPasses` | — |
| `0x141c38930` | see above | — | — | — |

---

## 2. `CRenderEngine` object layout (0x410 bytes)

Derived from `0x141c376e0` (ctor), `0x141c37ab0` (dtor), `0x141c3f7b0` (Create),
`0x141c40b60` (EssentialsLoaded), `0x141c40ce0`/`0x141c412f0` (frame drivers).
`DAT_1462d7748` holds the singleton.

| offset | type | contents |
|---:|---|---|
| `+0x000` | vptr | `0x1451f18c0` in the base ctor, replaced by `0x1451f5638`/`0x1451f3fb8` |
| `+0x008` | `std::string` | engine/allocator name (ctor `FUN_1400dce70`) |
| `+0x0f0 .. +0x22f` | `void*[40]` | **managers**, index = manager id 0..0x27 (`CreateManager`) |
| `+0x230 .. +0x2ff` | `void*[26]` | **renderers**, index = renderer id 0..0x19 (`CreateRenderer`) |
| `+0x300` | `u8` | flag bit0 = "essentials loaded" latch (BeginFrame) |
| `+0x304` | `u64` | 0 |
| `+0x310` | `u64` | 0 |
| `+0x318/0x320/0x328` | `std::vector<void*>` | per-pass record lists, index = pass id (each entry → `std::vector<PassRecord>`, stride 0x20) |
| `+0x330/0x338/0x340` | `std::vector<void*>` | 6 **sessions** (`Create` slot `+0x40` called 6 times) |
| `+0x348/0x350/0x358` | `std::vector<void*>` | **pass renderers**, index = pass id 0..0x12 |
| `+0x360/0x368/0x370` | `std::vector<int>` | ids of pass renderers that were created |
| `+0x388` | `void*` | `BeginFrame`'s `param_2` — "explicit pass" override; 0 = normal frame |
| `+0x390` | `bool` | deferred GPU marker pending |
| `+0x398` | `std::wstring` | deferred marker name |
| `+0x3b0/0x3b8/0x3bc` | | marker name size / x / y |
| `+0x3c0` | `void*` | Aftermath / GPU-crash report handle |
| `+0x3c8`, `+0x3cc` | `float` | render-scale X/Y = scaled / base resolution |
| `+0x3ec` | `int` | frame counter |
| `+0x3f0` | `u64` | last frame time (µs) |
| `+0x3f8` | `int` | GPU timing query index, `-1` = none |
| `+0x408` | `bool` | frame in progress |

`PassRecord` (0x20 bytes, `+0x318[passId]` elements):

```c
struct PassRecord {          // 0x20
    u8    rendererIdx;       // +0x00  index into the 26-renderer table at +0x230
    u8    pad[7];
    void* callback;          // +0x08  executed by ExecutePassList
    void* target;            // +0x10  renderer[rendererIdx]->vtable[0x10]() result
    const char* name;        // +0x18  logged pass name
};
```

---

## 3. `CRenderEngine::Create` — `0x141c3f7b0`

Log tags (verbatim): `"rd3d::CRenderEngine::Create"`,
`"D:\Projects\Anno7\Source\Components\RenderEngine\Common\RenderEngine.cpp"`, line `0x4c0`.

```c
int FUN_141c3f7b0(longlong *param_1,undefined8 param_2,undefined8 param_3,undefined8 param_4)
{
  FUN_141c40500();                                   // release previous state
  *(undefined1 *)(param_1 + 0x81) = 0;
  FUN_141c402e0(param_1 + 1,param_2);                // copy settings block
  uStackX_8 = FUN_1443d5968(0x1b8);
  lVar8 = FUN_141c34cd0(uStackX_8);                  // CEngineSettings ctor
  if (lVar8 == 0) return 1;
  bVar1 = *(byte *)((longlong)param_1 + 0xe5);
  *(byte *)((longlong)param_1 + 0xe5) = bVar1;
  pwVar14 = L"data/config/engine/enginesettings/default.xml";
  if ((bVar1 & 2) != 0) pwVar14 = L"data/config/engine/enginesettings/extended.xml";
  uVar19 = FUN_140051850(&uStack_48,pwVar14);
  FUN_141c35170(uVar19,&uStack_48);                  // settings->LoadDefaultXml
  FUN_14004ee50(&uStack_48);
  (**(code **)(*param_1 + 0x28))(param_1);           // slot 5: create device
  if (DAT_1462bc5e0 == (longlong *)0x0) return 1;
  iVar6 = (**(code **)(*DAT_1462bc5e0 + 8))(DAT_1462bc5e0,param_3);  // device->Create(type)
  ...  /* on failure: log "rd3d::CRenderEngine::Create" line 0x4c0 and return iVar6 */
  FUN_141c42600(param_1,param_4,0);                  // ApplySettings(.., 0)
  FUN_141c42600(param_1,param_4,2);                  // ApplySettings(.., 2)

  uVar15 = 0;
  plVar18 = param_1 + 0x1e;                          // +0x0f0
  plVar17 = plVar18;
  do {
    lVar8 = (**(code **)(*param_1 + 0x38))(param_1,uVar15 & 0xff);   // slot 7 CreateManager(id)
    *plVar17 = lVar8;
    uVar15 = uVar15 + 1;
    plVar17 = plVar17 + 1;
  } while ((int)uVar15 < 0x28);                      // 40 managers

  uVar15 = 0;
  do {                                               // each manager: vtable+0x10 == ready?
    if ((param_1[uVar15 + 0x1e] != 0) &&
        (cVar5 = (**(code **)(*(longlong *)param_1[uVar15 + 0x1e] + 0x10))(), cVar5 == '\0')) {
       ... log line 0x4d9 ... return 0x44e;
    }
    uVar15 = uVar15 + 1;
  } while ((int)uVar15 < 0x28);

  /* 6 sessions, vector at +0x330 */
  ...
  do {
    plVar10 = (longlong *)(**(code **)(*param_1 + 0x40))(param_1);    // slot 8 CreateSession
    if (plVar10 == 0) return 1;
    cVar5 = (**(code **)(*plVar10 + 8))(plVar10,uVar15);
    if (cVar5 == '\0') return 0x451;
    *(longlong **)(lVar8 + *plVar17) = plVar10;
    uVar15 = uVar15 + 1; lVar8 = lVar8 + 8;
  } while (uVar15 < 6);

  /* pass-renderer vector at +0x348 resized to 0x13 entries, pass 0 renderer created */
  ...
  (**(code **)(*DAT_1462bc5e0 + 0x88))();            // device->SetupSwapChain-ish
  (**(code **)(*DAT_1462bc5e0 + 0x98))();

  uVar15 = 0;
  plVar10 = param_1 + 0x46;                          // +0x230
  do {
    lVar8 = (**(code **)(*param_1 + 0x30))(param_1,uVar15 & 0xff);   // slot 6 CreateRenderer(id)
    *plVar10 = lVar8;
    uVar15 = uVar15 + 1; plVar10 = plVar10 + 1;
  } while ((int)uVar15 < 0x1a);                      // 26 renderers

  FUN_141c37c30(param_1);                            // CreatePassRenderers
  FUN_141c389b0(param_1);                            // RegisterPasses

  lVar8 = 0x28;
  do { if (*plVar18 != 0) (**(code **)(*(longlong *)*plVar18 + 0x78))();  // manager Init
       plVar18++; lVar8--; } while (lVar8 != 0);

  uVar15 = 0;
  do {                                               // manager ready check #2 (vtable+0x18)
    if (param_1[uVar15 + 0x1e] != 0 &&
        (cVar5 = (**(code **)(*(longlong *)param_1[uVar15 + 0x1e] + 0x18))(), cVar5 == '\0'))
       { ... log line 0x525 ... return 0x44f; }
    uVar15++;
  } while ((int)uVar15 < 0x28);

  FUN_141c398e0(param_1);                            // DefineAllRenderPassIO

  /* generate_mips.fx loaded into every pass renderer's +0xf0 object */
  for (plVar17 = *plVar17; plVar17 != plVar18; plVar17 = plVar17 + 1) {
    if (*plVar17 != 0) {
      lVar8 = *(longlong *)(*plVar17 + 0xf0);
      FUN_140051850(&uStack_48,L"data/shaders/fx/generate_mips.fx");
      uVar9 = FUN_141e9b9b0(DAT_1462bc728,lVar8 + 8,&uStack_48,0,&DAT_14504cb43,1,lVar8,0);
      *(undefined8 *)(lVar8 + 8) = uVar9;
      FUN_14004ee50(&uStack_48);
    }
  }

  /* 4 GPU timing indices for the cascades when device type is 1 or 2 */
  if (((int)param_1[1] - 1U < 2) && ((*(byte *)((longlong)param_1 + 0xe4) & 0x40) == 0)) {
    uVar12 = 1; plVar17 = param_1 + 0x6f; lVar8 = 4;
    do { uVar19 = FUN_1400c9920(DAT_1462bc210,7,uVar12); *(undefined4 *)plVar17 = uVar19;
         uVar12 = uVar12 << 1; plVar17 = (longlong *)((longlong)plVar17 + 4); lVar8--; } while (lVar8 != 0);
  }

  uVar15 = 0;
  do {                                               // renderer ready check (vtable+0x10)
    if (param_1[uVar15 + 0x46] != 0 &&
        (cVar5 = (**(code **)(*(longlong *)param_1[uVar15 + 0x46] + 0x10))(), cVar5 == '\0'))
       { ... log line 0x54d ... return 0x450; }
    uVar15++;
  } while ((int)uVar15 < 0x1a);
  return 0;
}
```

Error codes returned: `0x44e` manager-not-ready (line 0x4d9), `0x44f` manager-not-ready
(line 0x525), `0x450` renderer-not-ready (line 0x54d), `0x451` session init failed.

---

## 4. `CRenderEngine::TestDevice` — `0x141c40930`

```c
void FUN_141c40930(longlong param_1)
{
  ...
  iVar6 = (**(code **)(*DAT_1462bc5e0 + 0x18))(DAT_1462bc5e0,param_2,param_3,param_4,0);
  if (iVar6 == 2) {
    do {
      (*_DAT_144ec9460)(1000);            // Sleep(1000)
      FUN_141d0e0c0(_DAT_1462d7758);
      cVar4 = FUN_141c40b60(param_1);     // EssentialsLoaded
    } while (cVar4 == '\0');
  }
  else if (iVar6 == 3) { ... }
}
```
Log tag: `"rd3d::CRenderEngine::TestDevice"` (`RenderEngine.cpp`).

## 5. `CRenderEngine::EssentialsLoaded` — `0x141c40b60`

```c
if (DAT_1462bc5e0 != 0) {
  (**(code **)(*DAT_1462bc820 + 0xb0))(DAT_1462bc820,1,1);       // statistics/profiler scope
  for (plVar2 = (longlong *)(param_1 + 0x230); plVar2 != (longlong *)(param_1 + 0x300); plVar2++)
    if (*plVar2) (**(code **)(*(longlong *)*plVar2 + 0x28))();   // 26 renderers -> EssentialsLoaded
  for (plVar3 = (longlong *)(param_1 + 0xf0); plVar3 != (longlong *)(param_1 + 0x230); plVar3++)
    if (*plVar3) (**(code **)(*(longlong *)*plVar3 + 0x30))();   // 40 managers  -> EssentialsLoaded
  for (plVar4 = *(longlong **)(param_1 + 0x330); plVar4 != *(longlong **)(param_1 + 0x338); plVar4++)
    if (*plVar4) (**(code **)(*(longlong *)*plVar4 + 0x18))();   // sessions
  cVar1 = (**(code **)(*DAT_1462bc5e0 + 0x20))();
  if (cVar1 != '\0') {
    ... sessions +0x20 ...
    ... renderers +0x38, managers +0x30 (second pass) ...
    return 1;
  }
}
return 0;
```

## 6. `CRenderEngine::BeginFrame` — `0x141c40ce0`

```c
void FUN_141c40ce0(longlong param_1,longlong param_2)
{
  lVar7 = DAT_1462d7748;                       // engine singleton
  cVar3 = FUN_141c40930(DAT_1462d7748);        // TestDevice
  if (cVar3 == '\0') { ...log "rd3d::CRenderEngine::BeginFrame" line 0x682...; abort; }

  if ((*(byte *)(lVar7 + 0x300) & 1) == 0) {   // one-shot "essentials" gate
    for (plVar11 = (longlong *)(lVar7 + 0xf0); plVar11 != (longlong *)(lVar7 + 0x230); plVar11++)
      if (!*plVar11 || !(**(code **)(*(longlong *)*plVar11 + 0x28))()) goto LAB_141c40f02;
    for (plVar11 = (longlong *)(lVar7 + 0x230); plVar11 != (longlong *)(lVar7 + 0x300); plVar11++)
      if (!*plVar11 || !(**(code **)(*(longlong *)*plVar11 + 0x20))()) goto LAB_141c40f02;
    ... log line 0x68b: "All managers and renderers finished loading their most essential resources" ...
    *(byte *)(lVar7 + 0x300) |= 1;
  }
LAB_141c40f02:
  if (*(int *)(lVar7 + 0x3f8) >= 0) *(int *)(DAT_1462bc5e8 + 0x84) = *(int *)(lVar7 + 0x3f8);
  *(int *)(lVar7 + 0x3ec) = *(int *)(lVar7 + 0x3ec) + 1;      // frame counter
  *(longlong *)(lVar7 + 0x388) = param_2;                      // explicit-pass override

  if (param_2 == 0) {
    (**(code **)(*DAT_1462bc5e0 + 0x28))();                     // device->BeginFrame
    *(undefined1 *)(lVar7 + 0x408) = 1;
    for (plVar9 = *(longlong **)(DAT_1462bc750 + 0x3c0); plVar9 != *(longlong **)(DAT_1462bc750 + 0x3c8); plVar9++)
      if (*plVar9) (**(code **)(*(longlong *)*plVar9 + 0x90))();
    for (plVar9 = *(longlong **)(DAT_1462bc820 + 8); plVar9 != *(longlong **)(DAT_1462bc820 + 0x10); plVar9++)
      if (*plVar9) FUN_141c8b680();
  } else { ... FUN_141db3080(engine+0x388, 0) per session ... }

  for (puVar10 = *(undefined8 **)(lVar7 + 0x330); puVar10 != *(undefined8 **)(lVar7 + 0x338); puVar10++)
    (**(code **)(*(longlong *)*puVar10 + 0x28))();               // session->BeginFrame

  for (plVar11 = (longlong *)(lVar7 + 0xf0); ...)                 // 40 managers
    if (*plVar11 && (**(code **)(*(longlong *)*plVar11 + 8))())
      (**(code **)(*(longlong *)*plVar11 + 0x48))();             // manager->BeginFrame
  for (plVar11 = (longlong *)(lVar7 + 0x230); ...)                // 26 renderers
    if (*plVar11 && (**(code **)(*(longlong *)*plVar11 + 8))())
      (**(code **)(*(longlong *)*plVar11 + 0x38))();             // renderer->BeginFrame

  /* dynamic resolution: compare the back buffer with the configured base size */
  lVar14 = *(longlong *)(DAT_1462bc780 + 0x48);
  ... uVar15 = width, uVar13 = height ...
  if (param_2 == 0) (**(code **)(*DAT_1462bc5e0 + 0x58))(DAT_1462bc5e0,&uStackX_8,auStackX_18);
  else { ...take size from the explicit pass object... }
  switch (*(undefined4 *)(DAT_1462bc5e8 + 0x7c)) {      // quality level 1..4
    case 1: fVar16 = DAT_14550d8c8; break;  case 2: fVar16 = DAT_14550d908; break;
    case 3: fVar16 = DAT_14550d970; break;  case 4: fVar16 = DAT_14550da48; break;
  }
  uVar12 = (uint)(longlong)(float)FUN_14499c1dc((float)uVar12 / fVar16);
  ... same for height ...
  *(float *)(lVar7 + 0x3c8) = (float)uVar12 / (float)uVar15;    // render scale X
  *(float *)(lVar7 + 0x3cc) = (float)uVar8  / (float)uVar13;    // render scale Y
  FUN_141db83c0(*(undefined8 *)(DAT_1462bc820 + 0x88));
  FUN_141db83c0(*(undefined8 *)(DAT_1462bc820 + 0x80));
}
```

## 7. `CRenderEngine::EndFrame` — `0x141c412f0`

Structure (full body in `RD3D-DECOMPILED.txt`):

1. If no explicit pass (`+0x388 == 0`): every manager `vtable+0x50`.
2. Managers `+0x40`, renderers `+0x40` (per-manager/renderer EndFrame stage 1).
3. Renderers `+0x48`, `+0x50` (stage 2/3).
4. `DAT_1462bc5e0 +0x48` (device flush).
5. If `+0x3c0` (Aftermath) and no explicit pass → `FUN_141d0c390()`.
6. Managers `+0x60`, renderers `+0x58`.
7. For each created pass id in `+0x360`: `passRenderer->vtable+0x18(passRenderer)` when its
   manager (`+0xf0 + *(u8*)(passRenderer+0xc)*8`) is ready — `+0xc` of a pass renderer is its
   **manager id**.
8. If `(+0x300 & 1) == 0` → `(**…(TLS+0x1560)+0x30)+0x38)()` (UI/Phoenix flush), else
   `FUN_141c42b00` + two `FUN_141db83c0` + `FUN_141c41f80` (shadow frame).
9. Managers `+0x68`, renderers `+0x60`, sessions `+0x30`.
10. Renderers `+0x68`, managers `+0x70` (final).
11. `DAT_1462bc820 +0xb0(..,0,0,explicit==0)` (statistics).
12. Deferred GPU marker (`+0x390`) → `passRenderer->vtable+0xe8(name, x, y)`.
13. If Aftermath and `FUN_141d0bf80()` → `FUN_141c42960`.
14. `DAT_1462bc5e0 +0x50` (device end).
15. If no explicit pass: `+1000` (0x3e8) counter++, `+0x408 = 0`, device `+0x30`,
    frame-time bookkeeping (`+0x3f0`, statistics at `DAT_1462bc818 + 0x36510/0x6e208`).
16. Reset every pass renderer's `+0xd` flag and its `+0x18..0x38` sub-objects' bit0.
17. If explicit pass: pop the per-pass "nested" counters.

---

## 8. Render-pass I/O and registration

### `CRenderEngine::DefineRenderPassIO` — `0x141c3db80`

```c
void FUN_141c3db80(longlong engine,int passId,int *io,undefined4 a,undefined4 b,
                   undefined4 c,undefined8 d,undefined8 e,undefined4 f)
{
  if (passId < (engine+0x350 - engine+0x348)>>3) {
    lVar2 = *(longlong *)(*(longlong *)(engine + 0x348) + passId*8);   // pass renderer
    if (lVar2 != 0) {
      iStack_48 = io[0]; iStack_44 = io[1];
      iStack_40 = (int)*(longlong *)(io + 2); iStack_3c = io[3];
      /* de-dup: scan the 0x40-stride vector at lVar2+0xd8 for (io[0], io[2..3]) */
      for (piVar5 = *(int **)(lVar2 + 0xd8); piVar5 != *(int **)(lVar2 + 0xe0); piVar5 += 0x10) { ... }
      /* append a 0x40-byte record */
      piVar3[0] = io[0]; piVar3[1] = io[1]; piVar3[2] = lo64(io+2); piVar3[3] = io[3];
      *(u64*)(piVar3+4) = a | (u64)b<<32;      // two 32-bit RT ids
      *(u64*)(piVar3+6) = c | (u64)...<<32;    // two more
      *(u64*)(piVar3+8) = d;                   // extra data
      *(char**)(piVar3+10) = "rd3d::CRenderEngine::DefineRenderPassIO";
      *(u64*)(piVar3+12) = f;                  // flags
      piVar3[14] = 3; piVar3[15] = 3;          // "unset" sentinels
      *(longlong *)(lVar2 + 0xe0) += 0x40;
    }
  }
}
```

The 0x40-byte record lives in `passRenderer->{+0xd8 begin, +0xe0 end, +0xe8 cap}` and is
the *render-target I/O declaration* of one pass: `{u32 id, u32 sub, u64 key, u32 rt0,
u32 rt1, u32 rt2, u32 rt3, u64 data, const char* debugName, u32 flags, u32, u32 3, u32 3}`.
The debug name is always the literal `"rd3d::CRenderEngine::DefineRenderPassIO"`, so the
individual pass names are **not** in the binary (see NOT FOUND).

### `CRenderEngine::RegisterPass` — `0x141c3d9f0`

```c
void FUN_141c3d9f0(longlong engine,int passId,byte rendererIdx,undefined8 callback,undefined8 name)
{
  if ((engine+0x350 - engine+0x348)>>3 <= passId) return;
  /* grow the per-pass record-list vector at +0x318 to passId+1 */
  ...
  if (*(longlong *)(*(longlong *)(engine+0x318) + passId*8) == 0) {
    puVar4 = FUN_1443d5968(0x18); *puVar4 = 0; puVar4[1] = 0; puVar4[2] = 0;
    *(undefined8 **)(*(longlong *)(engine+0x318) + passId*8) = puVar4;
  }
  lVar3 = *(longlong *)(*(longlong *)(engine + 0x348) + passId*8);       // pass renderer
  if (lVar3 != 0 &&
      (lStack_28 = (**(code **)(**(longlong **)(engine + 0x230 + rendererIdx*8) + 0x80))(),  // renderer->vtable[0x10]
       lStack_28 != 0)) {
    *(longlong *)(lStack_28 + 8) = lVar3;              // bind pass renderer into the renderer
    /* append PassRecord{rendererIdx, callback, lStack_28, name} to +0x318[passId] */
  }
}
```

### `CRenderEngine::RegisterPasses` — `0x141c389b0` (the pass graph)

Verbatim registration list (`passId, rendererIdx, callback, name`):

```c
FUN_141c3d9f0(p,0x0e,0x02,0x14004ee00,"Dynamic vegetation generation");
FUN_141c3d9f0(p,0x0b,0x01,LAB_141c39320,"Terrain (Z Pre-Pass)");
FUN_141c3d9f0(p,0x0b,0x03,LAB_141c39330,"Streets (Z Pre-Pass)");
FUN_141c3d9f0(p,0x0b,0x04,LAB_141c39340,"Decals (Z Pre-Pass)");
FUN_141c3d9f0(p,0x0b,0x00,LAB_141c39350,"CutOut (Z Pre-Pass)");
FUN_141c3d9f0(p,0x0b,0x00,LAB_141c39360,"Model (Z Pre-Pass)");
FUN_141c3d9f0(p,0x0b,0x02,LAB_141c39370,"Props (Z Pre-Pass)");
FUN_141c3d9f0(p,0x0d,0x18,LAB_141c39380,"SDSM Screen-Space Analysis");
FUN_141c3d9f0(p,0x09,0x0a,LAB_141c39390,"Wave Particles");
FUN_141c3d9f0(p,0x0a,0x00,LAB_141c393a0,"Model SSR (Z Pre-Pass)");
FUN_141c3d9f0(p,0x0a,0x00,LAB_141c393b0,"Model SSR");
FUN_141c3d9f0(p,0x0a,0x09,LAB_141c393c0,"Inland Water SSR");
FUN_141c3d9f0(p,0x12,0x08,LAB_141c393d0,"Water FFT simulation");
FUN_141c3d9f0(p,0x12,0x08,LAB_141c393e0,"Physical waves simulation");
FUN_141c3d9f0(p,0x12,0x07,LAB_141c393f0,DAT_1451e3ee8);          /* "SSAO" */
/* shadow cascades: pass ids 4,5,6,7 */
FUN_141c3d9f0(p,i,0x01,FUN_141c39400,"Terrain Shadow");
FUN_141c3d9f0(p,i,0x00,LAB_141c39450,"CutOut Shadow");
FUN_141c3d9f0(p,i,0x05,LAB_141c39460,"Cloth Shadow");
FUN_141c3d9f0(p,i,0x12,LAB_141c39470,"Physics Shadow");
FUN_141c3d9f0(p,i,0x10,FUN_141c39480,"Ghost Shadows");
FUN_141c3d9f0(p,i,0x00,LAB_141c394c0,"Model Shadow");
FUN_141c3d9f0(p,i,0x02,LAB_141c394d0,"Props Shadow");
/* pass 8 - reflections */
FUN_141c3d9f0(p,0x08,0x00,LAB_141c394e0,"Model Reflection");
FUN_141c3d9f0(p,0x08,0x02,LAB_141c394f0,"Prop Reflection");
FUN_141c3d9f0(p,0x08,0x01,FUN_141c39500,"Terrain Reflection");
FUN_141c3d9f0(p,0x08,0x05,LAB_141c39530,"Cloth Reflection");
FUN_141c3d9f0(p,0x08,0x0a,LAB_141c39540,"Particle Reflection");
/* pass 2 - opaque */
FUN_141c3d9f0(p,0x02,0x01,FUN_141c39550,DAT_145075338);          /* "Terrain" */
FUN_141c3d9f0(p,0x02,0x04,LAB_141c39590,"Decals before Streets");
FUN_141c3d9f0(p,0x02,0x03,LAB_141c395a0,"Streets");
FUN_141c3d9f0(p,0x02,0x04,LAB_141c395b0,"Decals after Streets");
FUN_141c3d9f0(p,0x02,0x0f,FUN_141c395c0,DAT_145059280);          /* "Debug" */
FUN_141c3d9f0(p,0x02,0x00,LAB_141c395e0,"Models");
FUN_141c3d9f0(p,0x02,0x02,LAB_141c395f0,"Props");
FUN_141c3d9f0(p,0x02,0x05,LAB_141c39600,"Cloth");
FUN_141c3d9f0(p,0x02,0x19,LAB_141c39610,"Distance Cluster");
FUN_141c3d9f0(p,0x02,0x16,LAB_141c39620,DAT_1451e3ff8);          /* "Underwater" */
FUN_141c3d9f0(p,0x02,0x12,LAB_141c39630,"Physics");
FUN_141c3d9f0(p,0x02,0x10,FUN_141c39640,"Opaque Ghost Effects");
FUN_141c3d9f0(p,0x02,0x0b,LAB_141c39680,"Sky (after opaque)");
FUN_141c3d9f0(p,0x02,0x00,LAB_141c39690,"Transparent Models before Water");
FUN_141c3d9f0(p,0x02,0x0a,LAB_141c396a0,"Early Particles");
FUN_141c3d9f0(p,0x02,0x14,FUN_141c396b0,"Opaque Arrows (e.g. under-water)");
FUN_141c3d9f0(p,0x02,0x0c,LAB_141c396e0,"Copy Default");
/* pass 0x10 - ocean */
FUN_141c3d9f0(p,0x10,0x08,LAB_141c396f0,"Ocean water rendering");
/* pass 3 - transparent */
FUN_141c3d9f0(p,0x03,0x09,LAB_141c39700,"Render Inland Waters");
FUN_141c3d9f0(p,0x03,0x00,LAB_141c39710,"Transparent Models");
FUN_141c3d9f0(p,0x03,0x02,LAB_141c39720,"Transparent Props");
FUN_141c3d9f0(p,0x03,0x05,LAB_141c39730,"Transparent Cloth");
FUN_141c3d9f0(p,0x03,0x12,LAB_141c39740,"Transparent Physics");
FUN_141c3d9f0(p,0x03,0x0e,LAB_141c39750,"Transparent Light Volumes");
FUN_141c3d9f0(p,0x03,0x0c,LAB_141c39760,"Bind ReadOnly Depth");
FUN_141c3d9f0(p,0x03,0x08,LAB_141c39770,"Render Water Effects");
FUN_141c3d9f0(p,0x03,0x15,LAB_141c39780,"Transparent Environment");
FUN_141c3d9f0(p,0x03,0x0a,LAB_141c39790,"Particles After Transparent");
FUN_141c3d9f0(p,0x03,0x0c,LAB_141c397a0,"Unbind ReadOnly Depth");
FUN_141c3d9f0(p,0x03,0x10,LAB_141c397b0,"Ghost Transparent");
FUN_141c3d9f0(p,0x03,0x14,LAB_141c397c0,"Misc (Arrows etc.)");
FUN_141c3d9f0(p,0x03,0x0f,FUN_141c397d0,"Transparent Debug");
FUN_141c3d9f0(p,0x03,0x13,LAB_141c39800,"BorderLine");
FUN_141c3d9f0(p,0x03,0x17,LAB_141c39810,"Undiscovered");
FUN_141c3d9f0(p,0x03,0x0e,LAB_141c39820,"Light Lens-Flares");
FUN_141c3d9f0(p,0x03,0x15,FUN_141c39830,"CloudLayer, Rain & Snow etc.");
/* pass 1 - post */
FUN_141c3d9f0(p,0x01,0x0c,LAB_141c39880,"Post Effects");
FUN_141c3d9f0(p,0x01,0x11,LAB_141c39890,"Phoenix");
FUN_141c3d9f0(p,0x01,0x0d,LAB_141c398a0,DAT_14507b7ac);          /* "ImGui" */
FUN_141c3d9f0(p,0x01,0x0d,0x14004ee00,"ImGui");
FUN_141c3d9f0(p,0x01,0x0c,LAB_141c398b0,"Post-GUI Post Effects");
FUN_141c3d9f0(p,0x01,0x18,LAB_141c398c0,"Copy Depth After Transparent");
FUN_141c3d9f0(p,0x01,0x0e,LAB_141c398d0,"Copy SSR Source Targets");
```

Pass-id assignment (derived from the loop variable: shadows run 4,5,6,7, then
`iVar3 = (int)uVar2 = 1`):

| pass id | role | sub-passes |
|---:|---|---|
| 0 | (created empty by `Create`, pass renderer vtable `0x1451fb550`) | — |
| 1 | post / UI (`Post Effects`, `Phoenix`, `ImGui`, `Post-GUI Post Effects`, `Copy Depth After Transparent`, `Copy SSR Source Targets`) | 7 |
| 2 | opaque (`Terrain`, decals, streets, models, props, cloth, distance cluster, underwater, physics, ghosts, sky, early particles, arrows, copy default) | 21 |
| 3 | transparent (inland waters, models, props, cloth, physics, light volumes, read-only depth bind/unbind, water effects, environment, particles, ghost, misc, debug, borderline, undiscovered, lens-flares, cloud/rain/snow) | 19 |
| 4..7 | shadow cascades × 4 (`Terrain/CutOut/Cloth/Physics/Ghost/Model/Props Shadow`) | 7 each |
| 8 | reflections (`Model/Prop/Terrain/Cloth/Particle Reflection`) | 5 |
| 9 | `Wave Particles` | 1 |
| 0x0a | SSR (`Model SSR (Z Pre-Pass)`, `Model SSR`, `Inland Water SSR`) | 3 |
| 0x0b | Z pre-pass (`Terrain/Streets/Decals/CutOut/Model/Props`) | 6 |
| 0x0d | `SDSM Screen-Space Analysis` | 1 |
| 0x0e | `Dynamic vegetation generation` | 1 |
| 0x10 | `Ocean water rendering` | 1 |
| 0x12 | compute (`Water FFT simulation`, `Physical waves simulation`, `SSAO`) | 3 |

Unused pass ids in this table: `0x0c`, `0x0f`, `0x11`, `0x13`.

---

## 9. Renderer table — the 26 renderers at `+0x230`

> **CORRECTION (from `RD3D-RENDERERS.md`, verified by vtable content).** Two entries in the table
> below are wrong:
>
> * **`CClothRenderer` is renderer 0x05, not 0x0f.** `rd3d::CClothRenderer::UpdateClothSimVertexSB`
>   is referenced from `0x141d87840`, reached only from vtable `1451fd108` slot 9 — that is renderer
>   0x05. Renderer 0x0f loads `constants_debug.fxh` and only handles the Debug passes, so it is the
>   **debug renderer**.
> * **`CPhoenixRenderer` is renderer 0x11 with vtable `0x1451fc4f0`**, proven by content: slot 2
>   loads `constants_phoenix_gui.fxh` (`MAX_NUM_PHOENIX_SPRITE_CONSTANTS = 0x80`,
>   `MAX_SIMULTANEOUS_PHOENIX_SOFTMASKS = 8`), slot 13 writes
>   `./Logs/PhoenixRendererDumps/PHOENIXDUMP`, and its dtor is `operator delete(this, 0x440)`,
>   matching renderer 0x11's 0x440-byte size.
>
> Also: `RegisterPass` stores `renderer->vtable[0x80]()` as the pass target, and that slot is
> `AddChild` (`0x141da1a60`) — so pass callbacks run on a per-pass **child** object, not on the
> renderer itself. The "bound passes" column below is still correct; the execution object is a child.

Created by `CRenderEngine::CreateRenderer` (`0x141c3e920`), one case per id 0..0x19.
All derive from the base vtable `0x1451fbff8` (`rd3d::CRendererBase`), which is set first and
then replaced by the derived vtable.

| id | size | vtable | ctor | class | bound passes (from `RegisterPasses`) |
|---:|---:|---|---|---|---|
| 0x00 | 0x8e8 | `0x1451fcbe0` | `0x141d93480` | **CMiscRenderer** | Z pre-pass (Model/CutOut), shadows (CutOut/Model), `Decals before/after Streets`, `Models`, `Transparent Models before Water`, `Transparent Models`, `Model Reflection` |
| 0x01 | 0x1e0 | `0x1451fc358` | `0x141da4cb0` | terrain renderer | `Terrain (Z Pre-Pass)`, `Terrain Shadow`, `Terrain Reflection`, `Terrain` |
| 0x02 | 0xe8 | `0x1451fc0f0` | inline | props renderer | `Props (Z Pre-Pass)`, `Props Shadow`, `Prop Reflection`, `Props`, `Transparent Props`, `Dynamic vegetation generation` |
| 0x03 | 0x68 | `0x1451fc400` | inline | street renderer | `Streets (Z Pre-Pass)`, `Streets` |
| 0x04 | 0xa8 | `0x1451fcc90` | inline | decal renderer | `Decals (Z Pre-Pass)` |
| 0x05 | 0xe0 | `0x1451fd108` | inline | cloth renderer | `Cloth Shadow`, `Cloth Reflection`, `Cloth`, `Transparent Cloth` |
| 0x06 | 0x20 | `0x1451fd2a0` | inline | (empty/sentinel) | — |
| 0x07 | 0x38 | `0x1451fbd88` | inline | SSAO | `SSAO` |
| 0x08 | 0xe8 | `0x1451fb800` | inline | water compute | `Water FFT simulation`, `Physical waves simulation`, `Ocean water rendering`, `Render Water Effects` |
| 0x09 | 0x38 | `0x1451fc978` | inline | inland water | `Inland Water SSR`, `Render Inland Waters` |
| 0x0a | 0x1a88 | `0x1451fcae8` | `0x141d95f80` | **CParticleRenderer** | `Wave Particles`, `Early Particles`, `Particles After Transparent`, `Particle Reflection` |
| 0x0b | 0x140 | `0x1451fbe50` | inline | sky | `Sky (after opaque)` |
| 0x0c | 0x138 | `0x1451fc600` | inline | copy / depth-bind | `Copy Default`, `Bind ReadOnly Depth`, `Unbind ReadOnly Depth` |
| 0x0d | 0x30 | `0x1451fca20` | inline | ImGui | `ImGui` |
| 0x0e | 0x178 | `0x1451fc890` | inline | light volumes / lens flare | `Transparent Light Volumes`, `Light Lens-Flares`, `Copy SSR Source Targets` |
| 0x0f | 0x150 | `0x1451fcd60` | `0x141d887f0` | **CClothRenderer** | `Debug`, `Transparent Debug` |
| 0x10 | 0x1c0 | `0x1451fce28` | inline | ghost | `Ghost Shadows`, `Opaque Ghost Effects`, `Ghost Transparent` |
| 0x11 | 0x440 | `0x1451fc4f0` | `0x141d99810` | Phoenix / UI | `Phoenix` |
| 0x12 | 0x80 | `0x1451fc6d8` | inline | physics | `Physics Shadow`, `Physics`, `Transparent Physics` |
| 0x13 | 0xf8 | `0x1451fd1d8` | inline | borderline | `BorderLine` |
| 0x14 | 0x200 | `0x1451fc7c8` | `0x141d90530` | arrows / misc | `Opaque Arrows (e.g. under-water)`, `Misc (Arrows etc.)` |
| 0x15 | 0xa0 | `0x1451fd010` | inline | environment / cloud | `Transparent Environment`, `CloudLayer, Rain & Snow etc.` |
| 0x16 | 0xe8 | `0x1451fc290` | inline | underwater | `Underwater` |
| 0x17 | 0x40b0 | `0x1451fc1a0` | inline | undiscovered | `Undiscovered` |
| 0x18 | 0xc0 | `0x1451fbf50` | inline | SDSM | `SDSM Screen-Space Analysis`, `Copy Depth After Transparent` |
| 0x19 | 0x50 | `0x1451fcef0` | inline | distance cluster | `Distance Cluster` |

Class-name evidence: `CMiscRenderer` — the only logged `rd3d::CMiscRenderer::UpdateDecalOutlines`
reference (`0x141d92cd5`) lies inside `FUN_141d92a40`, which belongs to the class whose ctor is
`0x141d93480` (renderer 0). `CClothRenderer` — `rd3d::CClothRenderer::UpdateClothSimVertexSB`
refs `0x141d8790d`/`0x141d87a90` lie in `FUN_141d87840`, class ctor `0x141d887f0` (renderer 0x0f).
`CParticleRenderer` — refs `0x141d98a71`/`0x141d9926f`/`0x141d99568` lie in `FUN_141d985a0`,
class ctor `0x141d95f80` (renderer 0x0a). The remaining names are *inferred from the pass they
are bound to*, not from a logged class string (see NOT FOUND).

## 10. Pass-renderer table — the objects at `+0x348` (indexed by pass id)

Created by `CRenderEngine::CreatePassRenderers` (`0x141c37c30`), `Create` (pass 0) and
`0x141c41ad0` (passes 1 and 3). Each is constructed with `(passId, managerId)`.

| pass id | size | vtable | ctor args | notes |
|---:|---:|---|---|---|
| 0x00 | 0xf8 | `0x1451fb550` | (0,0) | created directly in `Create` |
| 0x01 | 0x168 | ctor `0x141dad220` | (1,0x25) | via `0x141c41ad0` |
| 0x02 | 0xf8 | `0x1451fb5f0` | (2,0x25) | |
| 0x03 | 0x168 | ctor `0x141dad220` | (3,0x25) | via `0x141c41ad0` |
| 0x04 | 0x168 | ctor `0x141dad220` | (4,0x14) | shadow cascade 0 |
| 0x05 | 0x168 | ctor `0x141dad220` | (5,0x14) | shadow cascade 1 |
| 0x06 | 0x168 | ctor `0x141dad220` | (6,0x14) | shadow cascade 2 |
| 0x07 | 0x168 | ctor `0x141dad220` | (7,0x14) | shadow cascade 3 |
| 0x08 | 0x4f8 | `0x1451fb690` | (8,0x1b) | reflections |
| 0x09 | 0xf8 | `0x1451fbaa8` | (9,0x1b) | |
| 0x0a | 0xf8 | `0x1451fbcc8` | (10,8) | SSR |
| 0x0b | 0xf8 | `0x1451fb730` | (11,0x25) | Z pre-pass |
| 0x0d | 0xf8 | `0x1451fbd18` | (13,0x14) | SDSM analysis |
| 0x0e | 0xf8 | `0x1451fb6e0` | (14,14) | vegetation |
| 0x10 | 0xf8 | `0x1451fbc28` | (16,0x1b) | ocean |
| 0x12 | 0xf8 | `0x1451fb780` | (18,0x25) | compute |

The pass renderer's `+0x0c` byte holds its **manager id** (used by `EndFrame` step 7), and
`+0x0d` is its "has work this frame" flag.

`0x141c38930(engine, passA, idxA, _, idxB)` links `passRenderer[passA]->+0x18[idxA]` to
`passRenderer[0x12]->+0x18[idxB]` by pushing the pointer into `passRenderer[passA]->+0x188`
(vector `+0x188/+0x190`). Called twice from `CreatePassRenderers`:
`(0x12, 2)` and `(8)`.

---

## 11. Manager table — the 40 managers at `+0xf0`

Created by `CRenderEngine::CreateManager` = slot 7. The backend override
(`0x141d1d0b0` variant 0 / `0x141d378e0` variant 1) handles ids 0,2,3,4,5,6,0x26 and falls
back to the generic `0x141c3dd70` for the rest. Base vtable `0x145207908`.

| id | size | ctor / vtable | notes |
|---:|---:|---|---|
| 0x00 | 0xb8 | `0x141e52e50`, vtable `0x1451f4990` | variant-0/1 override |
| 0x01 | 0x6e2d8 | `0x141eb06c0` | largest manager |
| 0x02 | 0xf8 | `0x141d2c000` | override |
| 0x03 | 0x4d0 | `0x141ebaf30`, vtable `0x1451f4ca8` | override |
| 0x04 | 0x290 | `0x141e97670`, vtable `0x1451f4648` | override |
| 0x05 | 0xc0 | `0x141e7a360`, vtable `0x1451f4730` | override |
| 0x06 | 0x360 | `0x141e663e0`, vtable `0x1451f48e8` | override |
| 0x07 | 0x30 | vtable `0x145207358` | |
| 0x08 | 0x2f0 | `0x141e77c20` | |
| 0x09 | 0x4e38 | `0x141e957a0` | |
| 0x0a | 0xae0 | vtable `0x145208698` | |
| 0x0b | 0x60 | vtable `0x1452076a0` | |
| 0x0c | 0x118 | `0x141e7f150` | |
| 0x0d | 0x120 | `0x141e7d1f0` | |
| 0x0e | 0x83c0 | `0x141e8e870` | |
| 0x0f | 0x148 | `0x141e504a0` | |
| 0x10 | 0x1e8 | `0x141e52010` | |
| 0x11 | 0x210 | `0x141e69390` | |
| 0x12 | 0x78 | vtable `0x1452080b8` | |
| 0x13 | 0x4600 | `0x141e53930` | |
| 0x14 | 0x8c8 | `0x141e9da70` | |
| 0x15 | 0x80 | vtable `0x145208750` | |
| 0x16 | 0x38 | vtable `0x145206ea8` | |
| 0x17 | 0x400 | `0x141e873e0` | |
| 0x18 | 0x68 | vtable `0x145206f40` | |
| 0x19 | 0x248 | `0x141eb7040` | |
| 0x1a | 0x10 | vtable `0x145206c48` | |
| 0x1b | 0x4688 | `0x141ec2320` | |
| 0x1c | 0xe8 | vtable `0x145207eb0` | |
| 0x1d | 0xb8 | vtable `0x145206d78` | |
| 0x1e | 0xd0 | `0x141e4cef0` | |
| 0x1f | 0x48 | vtable `0x145207738` | |
| 0x20 | 0x210 | `0x141e73650` | |
| 0x21 | 0x1e8 | vtable `0x145206678` | |
| 0x22 | 0x48 | vtable `0x145206730` | |
| 0x23 | 0x228 | `0x141e70160` | |
| 0x24 | 0x88 | vtable `0x1452081e8` | |
| 0x25 | 0x360 | `0x141e83f50` | |
| 0x26 | 0x188 | `0x141e75b40`, vtable `0x1451f4830` | override |
| 0x27 | 0x228 | `0x141e76ab0` | |

Manager virtual interface used by the engine (slot = byte offset / 8):

| offset | meaning |
|---|---|
| `+0x08` | `IsReady()` (BeginFrame/EndFrame gate) |
| `+0x10` | `EssentialsLoaded()` (Create check) |
| `+0x18` | `PostInitReady()` (Create check #2) |
| `+0x28` | `EssentialsLoaded()` (polled by `EssentialsLoaded`) |
| `+0x30` | same, second stage |
| `+0x38` | `Init()` (called once after creation) |
| `+0x40` / `+0x48` | `BeginFrame` stage 1 / stage 2 |
| `+0x50` | `EndFrame` pre-pass |
| `+0x60` | `EndFrame` mid |
| `+0x68` | `EndFrame` stage |
| `+0x70` | `EndFrame` final |
| `+0x78` / `+0x80` | change-notification flags consumed by `ApplySettings` |

## 12. Render targets referenced

`DefineRenderPassIO` stores render-target **indices**, not names, so the names are not
recoverable from this function. The engine's target-name strings (from the earlier string
sweep) are the only evidence of the target set:

```
RTT_DEFAULT RTT_BACKBUFFER RTT_NORMALS RTT_DEFAULT_WITHOUT_DEPTH RTT_REFLECTION
RTT_SHADOW RTT_OVERDRAW RTT_SSR RTT_POST_INTERMEDIATE RTT_DEFAULT_DEPTH_COPY
RTT_SKY_CUBEMAP RTT_SSR_BLUR RTT_PHYSICAL_WAVES_COLOR_0 RTT_PHYSICAL_WAVES_COLOR_1
RTT_WATER_PARTICLES RTT_WATER_REFLECTION RTT_TERRAIN_BAKE RTT_FOAM_PARTICLES
RTT_TERRAIN_BAKE_COMPRESS RTT_TERRAIN_GRIT_BAKE RTT_PROP_DENSITY_MAP
RTT_PROP_VISIBILITY_MAP_BLURRED RTT_SCATTERING_VOLUMES RTT_PROP_DENSITY_MAP_BLURRED
RTT_UNDERWATER_BUILDER RTT_SCATTERING_VOLUMES_DEPTH RTT_GI_SAMPLE RTT_EQUIRECTANGULAR_COLOR
RTT_UNKNOWN
```

The per-pass target assignment (which index is which name) is **NOT FOUND** — see below.

---

## 13. NOT FOUND

| item | why it could not be resolved |
|---|---|
| `rd3d::CPhoenixRenderer` code | All 33 `rd3d::CPhoenixRenderer::*` strings at `0x1451fe5ad..0x1451ffe85` have **no RIP-relative reference** in executable memory (`AsciiFind` reports `(no direct ref)`); the class is therefore either dead-stripped or reached only through a vtable built from data. Renderer 0x11 is the best candidate (`Phoenix` pass binds renderer 0x11) but the vtable `0x1451fc4f0` cannot be tied to the name. |
| renderer/managers class names beyond `CMiscRenderer`, `CClothRenderer`, `CParticleRenderer` | No logged `rd3d::` name exists for them. Only 128 `rd3d::` literals exist in the whole image (full list in §14) and none of them names the other 23 renderer classes. Names in §9/§11 are *roles inferred from the pass binding*, not proven class names. |
| manager id → `MT_*` material type | The `MT_*` strings exist, but no code path writes them into a manager or indexes a manager by them. The `MT_*` order in the string table is not proof of enum values. Mapping manager id → `MT_*` is therefore **unproven**. |
| which `CRenderEngine` vtable is DX12 vs DX11 | `0x141c43a10` selects by device-type 0/1, and variant 0 builds a 0x300-byte device (`0x141d1fa40`, vtable `0x1451f5210`) while variant 1 builds a 0x330-byte one (`0x141d37730`, vtable `0x1451f3b70`). The shipped config/log prove a DX12 device is created, but no logged string identifies which variant that is. |
| per-pass render-target names/formats | `DefineRenderPassIO` receives numeric indices; the `RTT_*` name→index table lives in the render-target manager (owned by the device agent) and was not recovered here. |
| pass debug names for ~150 `DefineRenderPassIO` calls | The name field is hard-coded to the literal `"rd3d::CRenderEngine::DefineRenderPassIO"` in every record. |
| `+0x300..+0x318` gap | The ctor only zeroes `+0x304` and `+0x310` there; no code reads `+0x308`/`+0x30c` in the recovered functions. |
| `CRenderEngine` vtable slot 3 and 4 semantics | Slot 3 is a CFG placeholder, slot 4 is a shared trivial stub (`AK::WriteBytesCount::Bytes`); no caller was found for either. |
| `0x141c398e0` (~150 `DefineRenderPassIO` call sites) | Body recovered and stored verbatim (12,129 bytes of code); the individual `(passId, io[4], flags)` tuples were **not** transcribed one by one — the function is a flat sequence of 150 calls and the call list is visible in `RD3D-DECOMPILED.txt`. |

---

## 14. Complete list of `rd3d::` log literals in the image (128)

This is the full set of self-identifying names; anything not in this list cannot be named
from a logged string.

```
rd3d::CMessageQueue::Resize                    rd3d::CPostSequenceCompiler::GetGlobalTexture
rd3d::CRenderEngine::DefineRenderPassIO        rd3d::CPostSequenceCompiler::MarkError
rd3d::CRenderEngine::Create                    rd3d::CPostSequenceCompiler::ParseDefinesString
rd3d::CRenderEngine::TestDevice                rd3d::CPostSequenceLexer::MarkError
rd3d::CRenderEngine::BeginFrame                rd3d::CPostSequenceParser::MarkError
rd3d::CRenderInterface::DumpUGLUTLeaks         rd3d::CClothRenderer::UpdateClothSimVertexSB
rd3d::CRenderInterface::ProcessSessionCreate   rd3d::CClothRenderer::ResizeClothSimVertexSB
rd3d::CRenderInterface::ProcessSessionDelete   rd3d::CMiscRenderer::UpdateDecalOutlines
rd3d::CRenderInterface::ProcessSessionCreateTerrain   rd3d::CParticleRenderer::GetParticlePerConfigDataBuffer
rd3d::CRenderInterface::ProcessSessionDeleteTerrain   rd3d::CParticleRenderer::GetParticlePerDrawCallBuffer
rd3d::CRenderInterface::ProcessSessionCreateEmptyIsland  rd3d::CParticleRenderer::GetParticlePerConfigBuffer
rd3d::CAftermath::CreateCrashReport            rd3d::CParticleRenderer::FillParticleStructuredBuffers
rd3d::CBinkMovie::Suspend / Wakeup             rd3d::CPhoenixRenderer::* (33 names, no xref)
rd3d::CClothEdgeTessellator::TessellateEdges   rd3d::CSession::ProcessResource
rd3d::CConfigMaterialTransformData::ValidateMaterialNames  rd3d::CSession::DoFinalizeLoading
rd3d::CDevice3D::Reset / OnPresentFailed       rd3d::CSession::LoadIsland
rd3d::CLowPolyData::Add                        rd3d::CTerrainIsland::SerializeBinary
rd3d::CGPUInfo::DetermineFastestAdapter        rd3d::CSessionTerrain::CreateVegetateMask
rd3d::COutputWindow::Create                    rd3d::CStreamedTexture::UpdateBaseTextureData
rd3d::CDevice3D11::Create/Reset/SetupSwapChain/GetAdapter  rd3d::CAmdGpuServices::InitLibrary
rd3d::CDevice3D12::Create/Reset/CreateFrameBuffers/SetupSwapChain/CreateDevice
rd3d::CCPUDescriptorPool12::AllocateCPUDescriptor/Create
rd3d::CPermanentGPUDescriptorPool12::AllocateGPUDescriptors
rd3d::CTransientGPUDescriptorPool12::AllocateGPUDescriptor(s)
rd3d::CByteAddressBuffer11::Create  rd3d::CFrameBuffer11::Create  rd3d::CStructuredBuffer11::Create
rd3d::CIndexBuffer11::Create  rd3d::CVertexBuffer11::Create  rd3d::CFence12::Create
rd3d::CBreadcrumbBuffer12::Report  rd3d::CCommandAllocatorPool12::GetNewCommandAllocator
rd3d::CCommandContext12::CreateBuffer/CreateTexture  rd3d::CCommandList12::Create
rd3d::CCommandQueue12::Create  rd3d::CommandQueueFenceHandle12::CommandQueueFenceHandle12
rd3d::CEffectFilePass12::CreateGraphicsPipelineStateObject/DebugCheckRenderTargetFormat
rd3d::CDescriptorHeap12::Create  rd3d::CDynamicResourcePool12::Create/Allocate
rd3d::CFrameBuffer12::Create  rd3d::BufferResource12::Map
rd3d::CCommandManager12::PreCreate/Create  rd3d::CShaderManager12::GetD3DRootSignature
rd3d::CConstantBuffer12::CreateStaticConstantBuffer  rd3d::CStaticResourcePool12::Create/Allocate
rd3d::CTexture12::CreateViews  rd3d::CGUIFontWin::Create/Release
rd3d::IsRedundantTransformer  rd3d::OptimizeProps  rd3d::IntegrateOrientationTransformer
rd3d::OptimizeTransformers  rd3d::OptimizePropContainers  rd3d::OptimizeFileConfig  rd3d::OptimizeCfg
rd3d::CGhostObject::Init  rd3d::CShaderManager::InitDirectories
rd3d::CSessionManager::CreateSession/ReleaseSession  rd3d::CStatisticsManager::BenchmarkStopped
rd3d::CUndiscoveredManager::Create
```

---

## Appendix A - verbatim bodies for the remaining recovered functions

Ghidra output, unmodified except for stripping the log prefix. Local variable declarations are kept.

### ```141c34cd0```

```c
name=FUN_141c34cd0 body=141c34cd0..141c35108 size=1081  
STR: CEngineSettings  

undefined8 * FUN_141c34cd0(undefined8 *param_1)

{
  undefined8 *puVar1;
  short sVar2;
  int iVar3;
  int iVar4;
  ulonglong uVar5;
  longlong lVar6;
  undefined8 *puVar7;
  longlong *plVar8;
  bool bVar9;
  
  *param_1 = &PTR_FUN_1452a4d98;
  puVar1 = param_1 + 1;
  param_1[3] = 0;
  param_1[4] = 0xf;
  *(undefined1 *)puVar1 = 0;
  param_1[5] = 0;
  param_1[6] = 0;
  lVar6 = FUN_1443d5968(0x48);
  *(longlong *)lVar6 = lVar6;
  *(longlong *)(lVar6 + 8) = lVar6;
  *(longlong *)(lVar6 + 0x10) = lVar6;
  *(undefined2 *)(lVar6 + 0x18) = 0x101;
  param_1[5] = lVar6;
  puVar7 = puVar1;
  if (0xf < (ulonglong)param_1[4]) {
    puVar7 = (undefined8 *)*puVar1;
  }
  param_1[3] = 0;
  *(undefined1 *)puVar7 = 0;
  FUN_14004f460(puVar1,"CEngineSettings",0xf);
  *(undefined4 *)(param_1 + 7) = 0;
  *param_1 = &PTR_FUN_1451f1968;
  param_1[8] = 0;
  *(undefined4 *)(param_1 + 9) = 0;
  *(undefined4 *)((longlong)param_1 + 0x4c) = 0x7fffffff;
  *(undefined4 *)(param_1 + 10) = 0x7fffffff;
  *(undefined4 *)((longlong)param_1 + 0x54) = 0x7fffffff;
  *(undefined4 *)(param_1 + 0xb) = 0x7fffffff;
  *(undefined4 *)((longlong)param_1 + 0x5c) = 0x7fffffff;
  *(undefined4 *)(param_1 + 0xc) = 0x7fffffff;
  *(undefined4 *)((longlong)param_1 + 100) = 0x7fffffff;
  *(undefined4 *)(param_1 + 0xd) = 0x7fffffff;
  *(undefined4 *)((longlong)param_1 + 0x6c) = 0x7fffffff;
  *(undefined4 *)(param_1 + 0xe) = 0x7fffffff;
  *(undefined4 *)((longlong)param_1 + 0x74) = 0x7fffffff;
  *(undefined4 *)(param_1 + 0xf) = 0x7fffffff;
  *(undefined8 *)((longlong)param_1 + 0x7c) = 0x7fffffff;
  *(undefined4 *)((longlong)param_1 + 0x84) = 0xffffffff;
  *(undefined4 *)(param_1 + 0x11) = 100;
  *(undefined4 *)((longlong)param_1 + 0x8c) = 0x3f800000;
  FUN_141c720f0(param_1 + 0x12);
  *(undefined2 *)(param_1 + 0x1d) = 0;
  *(undefined1 *)((longlong)param_1 + 0xea) = 0;
  *(undefined2 *)((longlong)param_1 + 0xec) = 0x101;
  *(undefined4 *)(param_1 + 0x1e) = 0x3f800000;
  *(undefined2 *)((longlong)param_1 + 0xf4) = 0x101;
  *(undefined4 *)(param_1 + 0x1f) = 0x800;
  *(undefined4 *)((longlong)param_1 + 0xfc) = 0x100;
  *(undefined4 *)(param_1 + 0x20) = 0x42000000;
  *(undefined2 *)((longlong)param_1 + 0x104) = 1;
  *(undefined4 *)(param_1 + 0x21) = 0x600;
  *(undefined4 *)((longlong)param_1 + 0x10c) = 0x600;
  param_1[0x22] = 6;
  *(undefined2 *)(param_1 + 0x23) = 0x101;
  *(undefined4 *)((longlong)param_1 + 0x11c) = 0x3e4ccccd;
  *(undefined4 *)(param_1 + 0x24) = 4;
  *(undefined1 *)((longlong)param_1 + 0x124) = 1;
  *(undefined4 *)(param_1 + 0x25) = 0x40000000;
  *(undefined4 *)((longlong)param_1 + 300) = 0x3e4ccccd;
  *(undefined4 *)(param_1 + 0x26) = 0x40000000;
  *(undefined4 *)((longlong)param_1 + 0x134) = 0x40400000;
  param_1[0x27] = 0x41200000;
  *(undefined4 *)(param_1 + 0x28) = 0x3e4ccccd;
  *(undefined4 *)((longlong)param_1 + 0x144) = 0x3f800000;
  *(undefined4 *)(param_1 + 0x29) = 0x3f800000;
  *(undefined4 *)((longlong)param_1 + 0x14c) = 0x3d4ccccd;
  *(undefined4 *)(param_1 + 0x2a) = 0x3eb33333;
  *(undefined4 *)((longlong)param_1 + 0x154) = 8;
  *(undefined4 *)(param_1 + 0x2b) = 4;
  *(undefined4 *)((longlong)param_1 + 0x15c) = 4;
  *(undefined1 *)(param_1 + 0x2c) = 1;
  *(undefined4 *)((longlong)param_1 + 0x164) = 0x13600000;
  *(undefined4 *)(param_1 + 0x2d) = 0x1e00000;
  *(undefined4 *)((longlong)param_1 + 0x16c) = 0xbe99999a;
  *(undefined4 *)(param_1 + 0x2e) = 5;
  *(undefined4 *)((longlong)param_1 + 0x174) = 0x1010101;
  *(undefined2 *)(param_1 + 0x2f) = 0x101;
  *(undefined8 *)((longlong)param_1 + 0x17c) = 2;
  *(undefined4 *)((longlong)param_1 + 0x184) = 0x1010101;
  *(undefined2 *)(param_1 + 0x31) = 0x101;
  *(undefined4 *)((longlong)param_1 + 0x18c) = 7;
  *(undefined4 *)(param_1 + 0x32) = 160000;
  *(undefined2 *)((longlong)param_1 + 0x194) = 0x101;
  plVar8 = param_1 + 0x33;
  *plVar8 = 0;
  param_1[0x34] = 0;
  param_1[0x35] = 0;
  lVar6 = *plVar8;
  uVar5 = (param_1[0x34] - lVar6) / 0x58;
  DAT_1462bc5e8 = param_1;
  if (uVar5 < 6) {
    if (4 < uVar5) goto LAB_141c35024;
    if ((ulonglong)((param_1[0x35] - lVar6) / 0x58) < 5) {
      FUN_141cfd7d0(plVar8,5);
      goto LAB_141c35024;
    }
    lVar6 = thunk_FUN_14f92d040(uVar5,param_1[0x34],5 - uVar5);
  }
  else {
    lVar6 = lVar6 + 0x1b8;
  }
  plVar8[1] = lVar6;
LAB_141c35024:
  thunk_FUN_14f8da980(param_1);
  thunk_FUN_14f8db090();
  thunk_FUN_14f8db900(param_1);
  thunk_FUN_14f8dc270(param_1);
  thunk_FUN_14f8dcd00();
  thunk_FUN_14f8dd560(param_1);
  iVar3 = *(int *)(param_1 + 0x30);
  iVar4 = *(int *)((longlong)param_1 + 0x5c);
  if (iVar4 == 0) {
    *(undefined4 *)(param_1 + 0x30) = 2;
  }
  else if (iVar4 == 1) {
    *(undefined4 *)(param_1 + 0x30) = 1;
  }
  else if (iVar4 == 2) {
    *(undefined4 *)(param_1 + 0x30) = 0;
  }
  if (*(int *)(param_1 + 0x30) != iVar3) {
    *(uint *)(param_1 + 0x36) = *(uint *)(param_1 + 0x36) | 0x40;
  }
  iVar3 = *(int *)((longlong)param_1 + 0x184);
  sVar2 = *(short *)(param_1 + 0x31);
  bVar9 = *(int *)((longlong)param_1 + 0x6c) != 0;
  *(bool *)((longlong)param_1 + 0x184) = bVar9;
  *(bool *)((longlong)param_1 + 0x186) = bVar9;
  *(bool *)((longlong)param_1 + 0x185) = bVar9;
  *(bool *)((longlong)param_1 + 0x187) = bVar9;
  *(bool *)(param_1 + 0x31) = bVar9;
  *(bool *)((longlong)param_1 + 0x189) = bVar9;
  if ((*(int *)((longlong)param_1 + 0x184) != iVar3) || (*(short *)(param_1 + 0x31) != sVar2)) {
    *(uint *)(param_1 + 0x36) = *(uint *)(param_1 + 0x36) | 0x200;
  }
  *(undefined4 *)(param_1 + 0x36) = 0;
  *(undefined1 *)((longlong)param_1 + 0x1b4) = 0;
  return param_1;
}

  


```

### ```141c352e0```

```c
name=FUN_141c352e0 body=141c352e0..141c35555 size=630  
STR: EngineSettings  
STR: ViewDistance  
STR: QualityLevel%d  

undefined8 FUN_141c352e0(longlong param_1,longlong param_2)

{
  char cVar1;
  longlong lVar2;
  longlong lVar3;
  char cVar4;
  undefined8 *puVar5;
  char *pcVar6;
  int iVar7;
  longlong lVar8;
  int iVar9;
  longlong lVar10;
  longlong lVar11;
  undefined1 auStack_80 [32];
  undefined **ppuStack_60;
  undefined8 *puStack_58;
  undefined8 uStack_50;
  undefined4 uStack_48;
  undefined8 uStack_40;
  undefined8 uStack_38;
  undefined8 uStack_30;
  
  cVar4 = FUN_14008c250(param_2,"EngineSettings",0);
  if (cVar4 != '\0') {
    cVar4 = FUN_14008c250(param_2,PTR_s_ViewDistance_145f046f8,0);
    if (cVar4 != '\0') {
      iVar7 = (int)((*(longlong *)(param_1 + 0x1a0) - *(longlong *)(param_1 + 0x198)) / 0x58);
      iVar9 = 5;
      if (iVar7 < 6) {
        iVar9 = iVar7;
      }
      iVar7 = 0;
      if (0 < iVar9) {
        lVar10 = 0;
        do {
          lVar11 = *(longlong *)(param_1 + 0x198) + lVar10;
          puVar5 = (undefined8 *)FUN_1400514d0(auStack_80,"QualityLevel%d",iVar7);
          if (0xf < (ulonglong)puVar5[3]) {
            puVar5 = (undefined8 *)*puVar5;
          }
          if (*(char *)(param_2 + 0x91) == '\0') {
            FUN_14008b120(param_2,puVar5);
            ppuStack_60 = &PTR_FUN_145050908;
            uStack_50 = 0;
            uStack_48 = 0xffffffff;
            uStack_40 = 0;
            uStack_38 = 0;
            uStack_30 = 0;
            puStack_58 = puVar5;
            if ((*(char *)(param_2 + 0x91) == '\0') || (*(longlong *)(param_2 + 0x20) != 0)) {
              FUN_141c72190(lVar11,param_2);
            }
            FUN_14008b280(param_2,puVar5);
            ppuStack_60 = &PTR_FUN_145050908;
            uStack_40 = 0;
            uStack_30 = 0;
            uStack_38 = 0;
          }
          else {
            lVar2 = *(longlong *)(param_2 + 0x20);
            if (lVar2 != 0) {
              for (lVar3 = *(longlong *)(lVar2 + 0x20); lVar3 != 0;
                  lVar3 = *(longlong *)(lVar3 + 0x28)) {
                pcVar6 = *(char **)(lVar3 + 8);
                lVar8 = (longlong)puVar5 - (longlong)pcVar6;
                do {
                  cVar4 = *pcVar6;
                  cVar1 = pcVar6[lVar8];
                  if (cVar4 != cVar1) break;
                  pcVar6 = pcVar6 + 1;
                } while (cVar1 != '\0');
                if (cVar4 == cVar1) {
                  *(longlong *)(param_2 + 0x20) = lVar3;
                  FUN_141cf6a00(param_2,0,lVar11);
                  *(longlong *)(param_2 + 0x20) = lVar2;
                  break;
                }
              }
            }
          }
          FUN_14004f180(auStack_80);
          iVar7 = iVar7 + 1;
          lVar10 = lVar10 + 0x58;
        } while (iVar7 < iVar9);
      }
      if (*(char *)(param_2 + 0x91) == '\0') {
        FUN_14008b280(param_2,PTR_s_ViewDistance_145f046f8);
      }
      else {
        lVar10 = *(longlong *)(param_2 + 0x10);
        if (*(longlong *)(param_2 + 8) != lVar10) {
          *(undefined8 *)(param_2 + 0x20) = *(undefined8 *)(lVar10 + -8);
          *(longlong *)(param_2 + 0x10) = lVar10 + -8;
        }
      }
    }
    if (*(char *)(param_2 + 0x91) == '\0') {
      FUN_14008b280(param_2,"EngineSettings");
    }
    else {
      lVar10 = *(longlong *)(param_2 + 0x10);
      if (*(longlong *)(param_2 + 8) != lVar10) {
        *(undefined8 *)(param_2 + 0x20) = *(undefined8 *)(lVar10 + -8);
        *(longlong *)(param_2 + 0x10) = lVar10 + -8;
      }
    }
  }
  return 1;
}

  


```

### ```141c35560```

```c
name=FUN_141c35560 body=141c35560..141c356cc size=365  

undefined8 FUN_141c35560(undefined8 param_1,longlong param_2)

{
  longlong *plVar1;
  char cVar2;
  undefined **ppuStack_1e8;
  undefined1 auStack_1e0 [32];
  undefined1 auStack_1c0 [32];
  undefined8 uStack_1a0;
  longlong lStack_188;
  ulonglong uStack_180;
  undefined8 uStack_178;
  undefined1 auStack_148 [32];
  undefined8 uStack_128;
  char cStack_100;
  undefined4 uStack_c8;
  undefined1 uStack_c0;
  undefined4 uStack_bc;
  undefined1 uStack_b7;
  undefined8 uStack_b0;
  undefined1 uStack_9c;
  undefined8 uStack_78;
  undefined1 auStack_70 [96];
  undefined ***pppuStack_10;
  
  if ((((param_2 != 0) && (*(char *)(param_2 + 0x41) != '\0')) &&
      (plVar1 = *(longlong **)(param_2 + 0x38), plVar1 != (longlong *)0x0)) &&
     ((*plVar1 != 0 && ((int)plVar1[1] != 0)))) {
    FUN_140074790(&ppuStack_1e8);
    uStack_180 = (ulonglong)*(uint *)(plVar1 + 1);
    lStack_188 = *plVar1;
    uStack_178 = 0;
    if (uStack_180 != 0) {
      FUN_14008a4e0(auStack_148);
      uStack_b7 = 1;
      pppuStack_10 = &ppuStack_1e8;
      uStack_9c = 0;
      uStack_c8 = 1;
      cStack_100 = '\0';
      uStack_c0 = 1;
      FUN_14008f460(auStack_70,&ppuStack_1e8);
      uStack_128 = FUN_140090500(uStack_78);
      uStack_b0 = uStack_128;
      if (cStack_100 == '\0') {
        cVar2 = FUN_14008c860();
      }
      else {
        uStack_bc = 0;
        cVar2 = FUN_14008c420(auStack_148,uStack_128);
      }
      if (cVar2 != '\0') {
        FUN_141c352e0(param_1,auStack_148);
      }
      FUN_14008a6d0(auStack_148);
    }
    ppuStack_1e8 = &PTR_FUN_145050238;
    FUN_14007f3e0();
    uStack_1a0 = 0;
    FUN_14004ee50(auStack_1c0);
    FUN_14004ee50(auStack_1e0);
  }
  return 1;
}

  


```

### ```141c356d0```

```c
name=FUN_141c356d0 body=141c356d0..141c35763 size=148  

void FUN_141c356d0(longlong *param_1,longlong param_2)

{
  longlong *plVar1;
  undefined1 auStack_28 [32];
  
  if ((((param_2 != 0) && (*(char *)(param_2 + 0x41) != '\0')) &&
      (plVar1 = *(longlong **)(param_2 + 0x38), plVar1 != (longlong *)0x0)) &&
     ((*plVar1 != 0 && ((int)plVar1[1] != 0)))) {
    FUN_14004e7f0(auStack_28,param_2 + 0x10);
    *(undefined4 *)(param_2 + 0x50) = 0;
    *(undefined1 **)(param_2 + 0x58) = auStack_28;
    (**(code **)(*param_1 + 0x30))(param_1,param_2);
    *(undefined1 *)((longlong)param_1 + 0x1b4) = 0;
    FUN_141c42600(DAT_1462d7748,param_1 + 8,&DAT_fffffffd);
    FUN_14004ee50(auStack_28);
  }
  return;
}

  


```

### ```141c35770```

```c
name=FUN_141c35770 body=141c35770..141c35a74 size=773  

void FUN_141c35770(undefined8 param_1,undefined8 *param_2)

{
  longlong lVar1;
  short sVar2;
  longlong lVar3;
  int iVar4;
  undefined4 uVar5;
  int iVar6;
  int iVar7;
  int iVar8;
  longlong lVar9;
  int iVar10;
  bool bVar11;
  
  lVar3 = DAT_1462bc5e8;
  lVar1 = DAT_1462bc5e8 + 0x40;
  *(undefined4 *)(DAT_1462bc5e8 + 0x1b0) = 0;
  iVar4 = FUN_1443d8d00(lVar1);
  lVar1 = DAT_1462bc5e0;
  if ((iVar4 != 0) || (*(char *)(lVar3 + 0x1b4) == '\0')) {
    uVar5 = *(undefined4 *)(param_2 + 1);
    lVar9 = 0;
    *(undefined8 *)(lVar3 + 0x40) = *param_2;
    *(undefined4 *)(lVar3 + 0x48) = uVar5;
    do {
      iVar4 = *(int *)((longlong)param_2 + lVar9 * 4 + 0xc);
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
      lVar9 = lVar9 + 1;
    } while (lVar9 < 0xd);
    uVar5 = 2;
    if (*(int *)((longlong)param_2 + 0xc) < 3) {
      uVar5 = *(undefined4 *)((longlong)param_2 + 0xc);
    }
    *(undefined4 *)((longlong)param_2 + 0xc) = uVar5;
    uVar5 = 3;
    if (*(int *)(param_2 + 2) < 4) {
      uVar5 = *(undefined4 *)(param_2 + 2);
    }
    *(undefined4 *)(param_2 + 2) = uVar5;
    uVar5 = 4;
    if (*(int *)((longlong)param_2 + 0x14) < 5) {
      uVar5 = *(undefined4 *)((longlong)param_2 + 0x14);
    }
    *(undefined4 *)((longlong)param_2 + 0x14) = uVar5;
    uVar5 = 2;
    if (*(int *)(param_2 + 3) < 3) {
      uVar5 = *(undefined4 *)(param_2 + 3);
    }
    *(undefined4 *)(param_2 + 3) = uVar5;
    uVar5 = 2;
    if (*(int *)((longlong)param_2 + 0x1c) < 3) {
      uVar5 = *(undefined4 *)((longlong)param_2 + 0x1c);
    }
    *(undefined4 *)((longlong)param_2 + 0x1c) = uVar5;
    iVar4 = 3;
    if (*(int *)(param_2 + 4) < 4) {
      iVar4 = *(int *)(param_2 + 4);
    }
    *(int *)(param_2 + 4) = iVar4;
    uVar5 = 1;
    if (*(int *)((longlong)param_2 + 0x24) < 2) {
      uVar5 = *(undefined4 *)((longlong)param_2 + 0x24);
    }
    *(undefined4 *)((longlong)param_2 + 0x24) = uVar5;
    iVar7 = 2;
    if (*(int *)(param_2 + 5) < 3) {
      iVar7 = *(int *)(param_2 + 5);
    }
    *(int *)(param_2 + 5) = iVar7;
    uVar5 = 1;
    if (*(int *)((longlong)param_2 + 0x2c) < 2) {
      uVar5 = *(undefined4 *)((longlong)param_2 + 0x2c);
    }
    *(undefined4 *)((longlong)param_2 + 0x2c) = uVar5;
    iVar6 = 1;
    if (*(int *)(param_2 + 6) < 2) {
      iVar6 = *(int *)(param_2 + 6);
    }
    *(int *)(param_2 + 6) = iVar6;
    iVar10 = 4;
    if (*(int *)((longlong)param_2 + 0x34) < 5) {
      iVar10 = *(int *)((longlong)param_2 + 0x34);
    }
    *(int *)((longlong)param_2 + 0x34) = iVar10;
    uVar5 = 4;
    if (*(int *)(param_2 + 7) < 5) {
      uVar5 = *(undefined4 *)(param_2 + 7);
    }
    *(undefined4 *)(param_2 + 7) = uVar5;
    iVar8 = 5;
    if (*(int *)((longlong)param_2 + 0x3c) < 6) {
      iVar8 = *(int *)((longlong)param_2 + 0x3c);
    }
    *(int *)((longlong)param_2 + 0x3c) = iVar8;
    if (*(int *)(lVar3 + 0x60) != iVar4) {
      *(undefined4 *)(lVar3 + 0x1b0) = 0x80;
    }
    if (*(int *)(lVar3 + 0x68) != iVar7) {
      *(uint *)(lVar3 + 0x1b0) = *(uint *)(lVar3 + 0x1b0) | 0x100;
    }
    if ((*(int *)(lVar3 + 0x70) != iVar6) || (*(char *)(lVar3 + 0x1b4) == '\0')) {
      *(uint *)(lVar3 + 0x1b0) = *(uint *)(lVar3 + 0x1b0) | 0x400;
    }
    if (*(int *)(lVar3 + 0x74) != iVar10) {
      *(uint *)(lVar3 + 0x1b0) = *(uint *)(lVar3 + 0x1b0) | 0x800;
    }
    if (*(int *)(lVar3 + 0x7c) != iVar8) {
      *(uint *)(lVar3 + 0x1b0) = *(uint *)(lVar3 + 0x1b0) | 0x8000;
    }
    *(undefined4 *)(lVar3 + 0x4c) = *(undefined4 *)((longlong)param_2 + 0xc);
    *(undefined4 *)(lVar3 + 0x50) = *(undefined4 *)(param_2 + 2);
    *(undefined4 *)(lVar3 + 0x54) = *(undefined4 *)((longlong)param_2 + 0x14);
    *(undefined4 *)(lVar3 + 0x58) = *(undefined4 *)(param_2 + 3);
    *(undefined4 *)(lVar3 + 0x5c) = *(undefined4 *)((longlong)param_2 + 0x1c);
    uVar5 = *(undefined4 *)((longlong)param_2 + 0x24);
    *(int *)(lVar3 + 0x60) = iVar4;
    *(undefined4 *)(lVar3 + 100) = uVar5;
    uVar5 = *(undefined4 *)((longlong)param_2 + 0x2c);
    *(int *)(lVar3 + 0x68) = iVar7;
    *(undefined4 *)(lVar3 + 0x6c) = uVar5;
    uVar5 = *(undefined4 *)(param_2 + 7);
    *(int *)(lVar3 + 0x70) = iVar6;
    *(int *)(lVar3 + 0x74) = iVar10;
    *(undefined4 *)(lVar3 + 0x78) = uVar5;
    *(int *)(lVar3 + 0x7c) = iVar8;
    thunk_FUN_14f8da980(lVar3);
    thunk_FUN_14f8db090();
    thunk_FUN_14f8db900(lVar3);
    thunk_FUN_14f8dc270(lVar3);
    thunk_FUN_14f8dcd00();
    thunk_FUN_14f8dd560(lVar3);
    iVar4 = *(int *)(lVar3 + 0x5c);
    iVar7 = *(int *)(lVar3 + 0x180);
    if (iVar4 == 0) {
      *(undefined4 *)(lVar3 + 0x180) = 2;
    }
    else if (iVar4 == 1) {
      *(undefined4 *)(lVar3 + 0x180) = 1;
    }
    else if (iVar4 == 2) {
      *(undefined4 *)(lVar3 + 0x180) = 0;
    }
    if (*(int *)(lVar3 + 0x180) != iVar7) {
      *(uint *)(lVar3 + 0x1b0) = *(uint *)(lVar3 + 0x1b0) | 0x40;
    }
    bVar11 = *(int *)(lVar3 + 0x6c) != 0;
    iVar4 = *(int *)(lVar3 + 0x184);
    sVar2 = *(short *)(lVar3 + 0x188);
    *(bool *)(lVar3 + 0x184) = bVar11;
    *(bool *)(lVar3 + 0x186) = bVar11;
    *(bool *)(lVar3 + 0x185) = bVar11;
    *(bool *)(lVar3 + 0x187) = bVar11;
    *(bool *)(lVar3 + 0x188) = bVar11;
    *(bool *)(lVar3 + 0x189) = bVar11;
    if ((*(int *)(lVar3 + 0x184) != iVar4) || (*(short *)(lVar3 + 0x188) != sVar2)) {
      *(uint *)(lVar3 + 0x1b0) = *(uint *)(lVar3 + 0x1b0) | 0x200;
    }
    *(undefined1 *)(lVar3 + 0x1b4) = 1;
  }
  return;
}

  


```

### ```141c37c30```

```c
name=FUN_141c37c30 body=141c37c30..141c38920 size=3313  

void FUN_141c37c30(longlong param_1)

{
  undefined4 *puVar1;
  longlong lVar2;
  undefined8 *puVar3;
  int *piVar4;
  longlong *plVar5;
  longlong *plVar6;
  undefined4 uVar7;
  undefined8 uStackX_8;
  longlong *plStackX_10;
  
  uStackX_8._0_4_ = 0xe;
  if (0xe < (ulonglong)(*(longlong *)(param_1 + 0x350) - *(longlong *)(param_1 + 0x348) >> 3)) {
    for (piVar4 = *(int **)(param_1 + 0x360); piVar4 != *(int **)(param_1 + 0x368);
        piVar4 = piVar4 + 1) {
      if (*piVar4 == 0xe) goto LAB_141c37ced;
    }
    plVar5 = (longlong *)FUN_1443d5968(0xf8);
    plVar6 = plVar5;
    plStackX_10 = plVar5;
    FUN_141dace10();
    *plVar6 = (longlong)&PTR_FUN_1451fb6e0;
    (**(code **)(*plVar6 + 8))(plVar5,0xe,0xe);
    *(longlong **)(*(longlong *)(param_1 + 0x348) + 0x70) = plVar5;
    puVar1 = *(undefined4 **)(param_1 + 0x368);
    if (puVar1 == *(undefined4 **)(param_1 + 0x370)) {
      FUN_140090df0((undefined8 *)(param_1 + 0x360),puVar1,&uStackX_8);
    }
    else {
      *puVar1 = 0xe;
      *(longlong *)(param_1 + 0x368) = *(longlong *)(param_1 + 0x368) + 4;
    }
  }
LAB_141c37ced:
  uStackX_8._0_4_ = 0xb;
  if (0xb < (ulonglong)(*(longlong *)(param_1 + 0x350) - *(longlong *)(param_1 + 0x348) >> 3)) {
    for (piVar4 = *(int **)(param_1 + 0x360); piVar4 != *(int **)(param_1 + 0x368);
        piVar4 = piVar4 + 1) {
      if (*piVar4 == 0xb) goto LAB_141c37d98;
    }
    plVar5 = (longlong *)FUN_1443d5968(0xf8);
    plVar6 = plVar5;
    plStackX_10 = plVar5;
    FUN_141dace10();
    *plVar6 = (longlong)&PTR_FUN_1451fb730;
    (**(code **)(*plVar6 + 8))(plVar5,0xb,0x25);
    *(longlong **)(*(longlong *)(param_1 + 0x348) + 0x58) = plVar5;
    puVar1 = *(undefined4 **)(param_1 + 0x368);
    if (puVar1 == *(undefined4 **)(param_1 + 0x370)) {
      FUN_140090df0((undefined8 *)(param_1 + 0x360),puVar1,&uStackX_8);
    }
    else {
      *puVar1 = 0xb;
      *(longlong *)(param_1 + 0x368) = *(longlong *)(param_1 + 0x368) + 4;
    }
  }
LAB_141c37d98:
  uStackX_8._0_4_ = 0xd;
  if (0xd < (ulonglong)(*(longlong *)(param_1 + 0x350) - *(longlong *)(param_1 + 0x348) >> 3)) {
    for (piVar4 = *(int **)(param_1 + 0x360); piVar4 != *(int **)(param_1 + 0x368);
        piVar4 = piVar4 + 1) {
      if (*piVar4 == 0xd) goto LAB_141c37e45;
    }
    plVar5 = (longlong *)FUN_1443d5968(0xf8);
    plVar6 = plVar5;
    plStackX_10 = plVar5;
    FUN_141dace10();
    *plVar6 = (longlong)&PTR_FUN_1451fbd18;
    (**(code **)(*plVar6 + 8))(plVar5,0xd,0x14);
    *(longlong **)(*(longlong *)(param_1 + 0x348) + 0x68) = plVar5;
    puVar1 = *(undefined4 **)(param_1 + 0x368);
    if (puVar1 == *(undefined4 **)(param_1 + 0x370)) {
      FUN_140090df0((undefined8 *)(param_1 + 0x360),puVar1,&uStackX_8);
    }
    else {
      *puVar1 = 0xd;
      *(longlong *)(param_1 + 0x368) = *(longlong *)(param_1 + 0x368) + 4;
    }
  }
LAB_141c37e45:
  uStackX_8._0_4_ = 9;
  if (9 < (ulonglong)(*(longlong *)(param_1 + 0x350) - *(longlong *)(param_1 + 0x348) >> 3)) {
    for (piVar4 = *(int **)(param_1 + 0x360); piVar4 != *(int **)(param_1 + 0x368);
        piVar4 = piVar4 + 1) {
      if (*piVar4 == 9) goto LAB_141c37ef5;
    }
    plVar5 = (longlong *)FUN_1443d5968(0xf8);
    plVar6 = plVar5;
    plStackX_10 = plVar5;
    FUN_141dace10();
    *plVar6 = (longlong)&PTR_FUN_1451fbaa8;
    (**(code **)(*plVar6 + 8))(plVar5,9,0x1b);
    *(longlong **)(*(longlong *)(param_1 + 0x348) + 0x48) = plVar5;
    puVar1 = *(undefined4 **)(param_1 + 0x368);
    if (puVar1 == *(undefined4 **)(param_1 + 0x370)) {
      FUN_140090df0((undefined8 *)(param_1 + 0x360),puVar1,&uStackX_8);
    }
    else {
      *puVar1 = 9;
      *(longlong *)(param_1 + 0x368) = *(longlong *)(param_1 + 0x368) + 4;
    }
  }
LAB_141c37ef5:
  uStackX_8._0_4_ = 10;
  if (10 < (ulonglong)(*(longlong *)(param_1 + 0x350) - *(longlong *)(param_1 + 0x348) >> 3)) {
    for (piVar4 = *(int **)(param_1 + 0x360); piVar4 != *(int **)(param_1 + 0x368);
        piVar4 = piVar4 + 1) {
      if (*piVar4 == 10) goto LAB_141c37fa5;
    }
    plVar5 = (longlong *)FUN_1443d5968(0xf8);
    plVar6 = plVar5;
    plStackX_10 = plVar5;
    FUN_141dace10();
    *plVar6 = (longlong)&PTR_FUN_1451fbcc8;
    (**(code **)(*plVar6 + 8))(plVar5,10,8);
    *(longlong **)(*(longlong *)(param_1 + 0x348) + 0x50) = plVar5;
    puVar1 = *(undefined4 **)(param_1 + 0x368);
    if (puVar1 == *(undefined4 **)(param_1 + 0x370)) {
      FUN_140090df0((undefined8 *)(param_1 + 0x360),puVar1,&uStackX_8);
    }
    else {
      *puVar1 = 10;
      *(longlong *)(param_1 + 0x368) = *(longlong *)(param_1 + 0x368) + 4;
    }
  }
LAB_141c37fa5:
  uStackX_8._0_4_ = 0x12;
  if (0x12 < (ulonglong)(*(longlong *)(param_1 + 0x350) - *(longlong *)(param_1 + 0x348) >> 3)) {
    for (piVar4 = *(int **)(param_1 + 0x360); piVar4 != *(int **)(param_1 + 0x368);
        piVar4 = piVar4 + 1) {
      if (*piVar4 == 0x12) goto LAB_141c38058;
    }
    plVar5 = (longlong *)FUN_1443d5968(0xf8);
    plVar6 = plVar5;
    plStackX_10 = plVar5;
    FUN_141dace10();
    *plVar6 = (longlong)&PTR_FUN_1451fb780;
    (**(code **)(*plVar6 + 8))(plVar5,0x12,0x25);
    *(longlong **)(*(longlong *)(param_1 + 0x348) + 0x90) = plVar5;
    puVar1 = *(undefined4 **)(param_1 + 0x368);
    if (puVar1 == *(undefined4 **)(param_1 + 0x370)) {
      FUN_140090df0((undefined8 *)(param_1 + 0x360),puVar1,&uStackX_8);
    }
    else {
      *puVar1 = 0x12;
      *(longlong *)(param_1 + 0x368) = *(longlong *)(param_1 + 0x368) + 4;
    }
  }
LAB_141c38058:
  uStackX_8._0_4_ = 4;
  if (4 < (ulonglong)(*(longlong *)(param_1 + 0x350) - *(longlong *)(param_1 + 0x348) >> 3)) {
    for (piVar4 = *(int **)(param_1 + 0x360); piVar4 != *(int **)(param_1 + 0x368);
        piVar4 = piVar4 + 1) {
      if (*piVar4 == 4) goto LAB_141c380ff;
    }
    plStackX_10 = (longlong *)FUN_1443d5968(0x168);
    plVar6 = (longlong *)FUN_141dad220(plStackX_10);
    if (plVar6 != (longlong *)0x0) {
      (**(code **)(*plVar6 + 8))(plVar6,4,0x14);
    }
    *(longlong **)(*(longlong *)(param_1 + 0x348) + 0x20) = plVar6;
    puVar1 = *(undefined4 **)(param_1 + 0x368);
    if (puVar1 == *(undefined4 **)(param_1 + 0x370)) {
      FUN_140090df0((undefined8 *)(param_1 + 0x360),puVar1,&uStackX_8);
    }
    else {
      *puVar1 = 4;
      *(longlong *)(param_1 + 0x368) = *(longlong *)(param_1 + 0x368) + 4;
    }
  }
LAB_141c380ff:
  uStackX_8._0_4_ = 5;
  if (5 < (ulonglong)(*(longlong *)(param_1 + 0x350) - *(longlong *)(param_1 + 0x348) >> 3)) {
    for (piVar4 = *(int **)(param_1 + 0x360); piVar4 != *(int **)(param_1 + 0x368);
        piVar4 = piVar4 + 1) {
      if (*piVar4 == 5) goto LAB_141c381a4;
    }
    plStackX_10 = (longlong *)FUN_1443d5968(0x168);
    plVar6 = (longlong *)FUN_141dad220(plStackX_10);
    if (plVar6 != (longlong *)0x0) {
      (**(code **)(*plVar6 + 8))(plVar6,5,0x14);
    }
    *(longlong **)(*(longlong *)(param_1 + 0x348) + 0x28) = plVar6;
    puVar1 = *(undefined4 **)(param_1 + 0x368);
    if (puVar1 == *(undefined4 **)(param_1 + 0x370)) {
      FUN_140090df0((undefined8 *)(param_1 + 0x360),puVar1,&uStackX_8);
    }
    else {
      *puVar1 = 5;
      *(longlong *)(param_1 + 0x368) = *(longlong *)(param_1 + 0x368) + 4;
    }
  }
LAB_141c381a4:
  uStackX_8._0_4_ = 6;
  if (6 < (ulonglong)(*(longlong *)(param_1 + 0x350) - *(longlong *)(param_1 + 0x348) >> 3)) {
    for (piVar4 = *(int **)(param_1 + 0x360); piVar4 != *(int **)(param_1 + 0x368);
        piVar4 = piVar4 + 1) {
      if (*piVar4 == 6) goto LAB_141c3824f;
    }
    plStackX_10 = (longlong *)FUN_1443d5968(0x168);
    plVar6 = (longlong *)FUN_141dad220(plStackX_10);
    if (plVar6 != (longlong *)0x0) {
      (**(code **)(*plVar6 + 8))(plVar6,6,0x14);
    }
    *(longlong **)(*(longlong *)(param_1 + 0x348) + 0x30) = plVar6;
    puVar1 = *(undefined4 **)(param_1 + 0x368);
    if (puVar1 == *(undefined4 **)(param_1 + 0x370)) {
      FUN_140090df0((undefined8 *)(param_1 + 0x360),puVar1,&uStackX_8);
    }
    else {
      *puVar1 = 6;
      *(longlong *)(param_1 + 0x368) = *(longlong *)(param_1 + 0x368) + 4;
    }
  }
LAB_141c3824f:
  uStackX_8._0_4_ = 7;
  if (7 < (ulonglong)(*(longlong *)(param_1 + 0x350) - *(longlong *)(param_1 + 0x348) >> 3)) {
    for (piVar4 = *(int **)(param_1 + 0x360); piVar4 != *(int **)(param_1 + 0x368);
        piVar4 = piVar4 + 1) {
      if (*piVar4 == 7) goto LAB_141c382f4;
    }
    plStackX_10 = (longlong *)FUN_1443d5968(0x168);
    plVar6 = (longlong *)FUN_141dad220(plStackX_10);
    if (plVar6 != (longlong *)0x0) {
      (**(code **)(*plVar6 + 8))(plVar6,7,0x14);
    }
    *(longlong **)(*(longlong *)(param_1 + 0x348) + 0x38) = plVar6;
    puVar1 = *(undefined4 **)(param_1 + 0x368);
    if (puVar1 == *(undefined4 **)(param_1 + 0x370)) {
      FUN_140090df0((undefined8 *)(param_1 + 0x360),puVar1,&uStackX_8);
    }
    else {
      *puVar1 = 7;
      *(longlong *)(param_1 + 0x368) = *(longlong *)(param_1 + 0x368) + 4;
    }
  }
LAB_141c382f4:
  uStackX_8._0_4_ = 8;
  if (8 < (ulonglong)(*(longlong *)(param_1 + 0x350) - *(longlong *)(param_1 + 0x348) >> 3)) {
    for (piVar4 = *(int **)(param_1 + 0x360); piVar4 != *(int **)(param_1 + 0x368);
        piVar4 = piVar4 + 1) {
      if (*piVar4 == 8) goto LAB_141c383e7;
    }
    plVar5 = (longlong *)FUN_1443d5968(0x4f8);
    plVar6 = plVar5;
    plStackX_10 = plVar5;
    FUN_141dace10();
    *plVar6 = (longlong)&PTR_FUN_1451fb690;
    *(undefined1 *)(plVar6 + 0x1f) = 0;
    plVar6[0x20] = 0;
    FUN_1443d8b60(plVar6 + 0x1f,0,0x3e0);
    *(undefined1 *)(plVar5 + 0x9b) = 0;
    plVar5[0x9c] = 0;
    plVar5[0x9b] = 0;
    plVar5[0x9c] = 0;
    plVar5[0x9d] = 0;
    plVar5[0x9e] = 0;
    (**(code **)(*plVar5 + 8))(plVar5,8,0x1b);
    *(longlong **)(*(longlong *)(param_1 + 0x348) + 0x40) = plVar5;
    puVar1 = *(undefined4 **)(param_1 + 0x368);
    if (puVar1 == *(undefined4 **)(param_1 + 0x370)) {
      FUN_140090df0((undefined8 *)(param_1 + 0x360),puVar1,&uStackX_8);
    }
    else {
      *puVar1 = 8;
      *(longlong *)(param_1 + 0x368) = *(longlong *)(param_1 + 0x368) + 4;
    }
  }
LAB_141c383e7:
  uStackX_8._0_4_ = 2;
  if (2 < (ulonglong)(*(longlong *)(param_1 + 0x350) - *(longlong *)(param_1 + 0x348) >> 3)) {
    for (piVar4 = *(int **)(param_1 + 0x360); piVar4 != *(int **)(param_1 + 0x368);
        piVar4 = piVar4 + 1) {
      if (*piVar4 == 2) goto LAB_141c38495;
    }
    plVar5 = (longlong *)FUN_1443d5968(0xf8);
    plVar6 = plVar5;
    plStackX_10 = plVar5;
    FUN_141dace10();
    *plVar6 = (longlong)&PTR_FUN_1451fb5f0;
    (**(code **)(*plVar6 + 8))(plVar5,2,0x25);
    *(longlong **)(*(longlong *)(param_1 + 0x348) + 0x10) = plVar5;
    puVar1 = *(undefined4 **)(param_1 + 0x368);
    if (puVar1 == *(undefined4 **)(param_1 + 0x370)) {
      FUN_140090df0((undefined8 *)(param_1 + 0x360),puVar1,&uStackX_8);
    }
    else {
      *puVar1 = 2;
      *(longlong *)(param_1 + 0x368) = *(longlong *)(param_1 + 0x368) + 4;
    }
  }
LAB_141c38495:
  uStackX_8 = CONCAT44(uStackX_8._4_4_,0x10);
  if (0x10 < (ulonglong)(*(longlong *)(param_1 + 0x350) - *(longlong *)(param_1 + 0x348) >> 3)) {
    for (piVar4 = *(int **)(param_1 + 0x360); piVar4 != *(int **)(param_1 + 0x368);
        piVar4 = piVar4 + 1) {
      if (*piVar4 == 0x10) goto LAB_141c38542;
    }
    plVar5 = (longlong *)FUN_1443d5968(0xf8);
    plVar6 = plVar5;
    plStackX_10 = plVar5;
    uVar7 = FUN_141dace10();
    *plVar6 = (longlong)&PTR_FUN_1451fbc28;
    (**(code **)(*plVar6 + 8))(uVar7,0x10,0x1b);
    *(longlong **)(*(longlong *)(param_1 + 0x348) + 0x80) = plVar5;
    puVar1 = *(undefined4 **)(param_1 + 0x368);
    if (puVar1 == *(undefined4 **)(param_1 + 0x370)) {
      FUN_140090df0((undefined8 *)(param_1 + 0x360),puVar1,&uStackX_8);
    }
    else {
      *puVar1 = 0x10;
      *(longlong *)(param_1 + 0x368) = *(longlong *)(param_1 + 0x368) + 4;
    }
  }
LAB_141c38542:
  FUN_141c41ad0(param_1,3,0x25);
  FUN_141c41ad0(param_1,1,0x25);
  FUN_141c38930(param_1,0x12,2);
  FUN_141c38930(param_1,8);
  uStackX_8 = *(undefined8 *)(*(longlong *)(param_1 + 0x348) + 0x50);
  lVar2 = **(longlong **)(param_1 + 0x330);
  puVar3 = *(undefined8 **)(lVar2 + 0x18);
  if (puVar3 == *(undefined8 **)(lVar2 + 0x20)) {
    FUN_1400831e0(lVar2 + 0x10,puVar3,&uStackX_8);
  }
  else {
    *puVar3 = uStackX_8;
    *(longlong *)(lVar2 + 0x18) = *(longlong *)(lVar2 + 0x18) + 8;
  }
  uStackX_8 = *(undefined8 *)(*(longlong *)(param_1 + 0x348) + 0x40);
  lVar2 = **(longlong **)(param_1 + 0x330);
  puVar3 = *(undefined8 **)(lVar2 + 0x18);
  if (puVar3 == *(undefined8 **)(lVar2 + 0x20)) {
    FUN_1400831e0(lVar2 + 0x10,puVar3,&uStackX_8);
  }
  else {
    *puVar3 = uStackX_8;
    *(longlong *)(lVar2 + 0x18) = *(longlong *)(lVar2 + 0x18) + 8;
  }
  uStackX_8 = *(undefined8 *)(*(longlong *)(param_1 + 0x348) + 0x48);
  lVar2 = **(longlong **)(param_1 + 0x330);
  puVar3 = *(undefined8 **)(lVar2 + 0x18);
  if (puVar3 == *(undefined8 **)(lVar2 + 0x20)) {
    FUN_1400831e0(lVar2 + 0x10,puVar3,&uStackX_8);
  }
  else {
    *puVar3 = uStackX_8;
    *(longlong *)(lVar2 + 0x18) = *(longlong *)(lVar2 + 0x18) + 8;
  }
  uStackX_8 = *(undefined8 *)(*(longlong *)(param_1 + 0x348) + 8);
  lVar2 = **(longlong **)(param_1 + 0x330);
  puVar3 = *(undefined8 **)(lVar2 + 0x18);
  if (puVar3 == *(undefined8 **)(lVar2 + 0x20)) {
    FUN_1400831e0(lVar2 + 0x10,puVar3,&uStackX_8);
  }
  else {
    *puVar3 = uStackX_8;
    *(longlong *)(lVar2 + 0x18) = *(longlong *)(lVar2 + 0x18) + 8;
  }
  uStackX_8 = *(undefined8 *)(*(longlong *)(param_1 + 0x348) + 0x10);
  lVar2 = *(longlong *)(*(longlong *)(param_1 + 0x330) + 0x10);
  puVar3 = *(undefined8 **)(lVar2 + 0x18);
  if (puVar3 == *(undefined8 **)(lVar2 + 0x20)) {
    FUN_1400831e0(lVar2 + 0x10,puVar3,&uStackX_8);
  }
  else {
    *puVar3 = uStackX_8;
    *(longlong *)(lVar2 + 0x18) = *(longlong *)(lVar2 + 0x18) + 8;
  }
  uStackX_8 = *(undefined8 *)(*(longlong *)(param_1 + 0x348) + 0x70);
  lVar2 = *(longlong *)(*(longlong *)(param_1 + 0x330) + 0x18);
  puVar3 = *(undefined8 **)(lVar2 + 0x18);
  if (puVar3 == *(undefined8 **)(lVar2 + 0x20)) {
    FUN_1400831e0(lVar2 + 0x10,puVar3,&uStackX_8);
  }
  else {
    *puVar3 = uStackX_8;
    *(longlong *)(lVar2 + 0x18) = *(longlong *)(lVar2 + 0x18) + 8;
  }
  uStackX_8 = *(undefined8 *)(*(longlong *)(param_1 + 0x348) + 0x90);
  lVar2 = *(longlong *)(*(longlong *)(param_1 + 0x330) + 0x18);
  puVar3 = *(undefined8 **)(lVar2 + 0x18);
  if (puVar3 == *(undefined8 **)(lVar2 + 0x20)) {
    FUN_1400831e0(lVar2 + 0x10,puVar3,&uStackX_8);
  }
  else {
    *puVar3 = uStackX_8;
    *(longlong *)(lVar2 + 0x18) = *(longlong *)(lVar2 + 0x18) + 8;
  }
  uStackX_8 = *(undefined8 *)(*(longlong *)(param_1 + 0x348) + 0x80);
  lVar2 = *(longlong *)(*(longlong *)(param_1 + 0x330) + 0x18);
  puVar3 = *(undefined8 **)(lVar2 + 0x18);
  if (puVar3 == *(undefined8 **)(lVar2 + 0x20)) {
    FUN_1400831e0(lVar2 + 0x10,puVar3,&uStackX_8);
  }
  else {
    *puVar3 = uStackX_8;
    *(longlong *)(lVar2 + 0x18) = *(longlong *)(lVar2 + 0x18) + 8;
  }
  uStackX_8 = *(undefined8 *)(*(longlong *)(param_1 + 0x348) + 0x18);
  lVar2 = *(longlong *)(*(longlong *)(param_1 + 0x330) + 0x18);
  puVar3 = *(undefined8 **)(lVar2 + 0x18);
  if (puVar3 == *(undefined8 **)(lVar2 + 0x20)) {
    FUN_1400831e0(lVar2 + 0x10,puVar3,&uStackX_8);
  }
  else {
    *puVar3 = uStackX_8;
    *(longlong *)(lVar2 + 0x18) = *(longlong *)(lVar2 + 0x18) + 8;
  }
  uStackX_8 = *(undefined8 *)(*(longlong *)(param_1 + 0x348) + 0x68);
  lVar2 = *(longlong *)(*(longlong *)(param_1 + 0x330) + 0x20);
  puVar3 = *(undefined8 **)(lVar2 + 0x18);
  if (puVar3 == *(undefined8 **)(lVar2 + 0x20)) {
    FUN_1400831e0(lVar2 + 0x10,puVar3,&uStackX_8);
  }
  else {
    *puVar3 = uStackX_8;
    *(longlong *)(lVar2 + 0x18) = *(longlong *)(lVar2 + 0x18) + 8;
  }
  uStackX_8 = *(undefined8 *)(*(longlong *)(param_1 + 0x348) + 0x58);
  lVar2 = *(longlong *)(*(longlong *)(param_1 + 0x330) + 0x20);
  puVar3 = *(undefined8 **)(lVar2 + 0x18);
  if (puVar3 == *(undefined8 **)(lVar2 + 0x20)) {
    FUN_1400831e0(lVar2 + 0x10,puVar3,&uStackX_8);
  }
  else {
    *puVar3 = uStackX_8;
    *(longlong *)(lVar2 + 0x18) = *(longlong *)(lVar2 + 0x18) + 8;
  }
  uStackX_8 = *(undefined8 *)(*(longlong *)(param_1 + 0x348) + 0x20);
  lVar2 = *(longlong *)(*(longlong *)(param_1 + 0x330) + 0x28);
  puVar3 = *(undefined8 **)(lVar2 + 0x18);
  if (puVar3 == *(undefined8 **)(lVar2 + 0x20)) {
    FUN_1400831e0(lVar2 + 0x10,puVar3,&uStackX_8);
  }
  else {
    *puVar3 = uStackX_8;
    *(longlong *)(lVar2 + 0x18) = *(longlong *)(lVar2 + 0x18) + 8;
  }
  uStackX_8 = *(undefined8 *)(*(longlong *)(param_1 + 0x348) + 0x28);
  lVar2 = *(longlong *)(*(longlong *)(param_1 + 0x330) + 0x28);
  puVar3 = *(undefined8 **)(lVar2 + 0x18);
  if (puVar3 == *(undefined8 **)(lVar2 + 0x20)) {
    FUN_1400831e0(lVar2 + 0x10,puVar3,&uStackX_8);
  }
  else {
    *puVar3 = uStackX_8;
    *(longlong *)(lVar2 + 0x18) = *(longlong *)(lVar2 + 0x18) + 8;
  }
  uStackX_8 = *(undefined8 *)(*(longlong *)(param_1 + 0x348) + 0x30);
  lVar2 = *(longlong *)(*(longlong *)(param_1 + 0x330) + 0x28);
  puVar3 = *(undefined8 **)(lVar2 + 0x18);
  if (puVar3 == *(undefined8 **)(lVar2 + 0x20)) {
    FUN_1400831e0(lVar2 + 0x10,puVar3,&uStackX_8);
  }
  else {
    *puVar3 = uStackX_8;
    *(longlong *)(lVar2 + 0x18) = *(longlong *)(lVar2 + 0x18) + 8;
  }
  uStackX_8 = *(undefined8 *)(*(longlong *)(param_1 + 0x348) + 0x38);
  lVar2 = *(longlong *)(*(longlong *)(param_1 + 0x330) + 0x28);
  puVar3 = *(undefined8 **)(lVar2 + 0x18);
  if (puVar3 == *(undefined8 **)(lVar2 + 0x20)) {
    FUN_1400831e0(lVar2 + 0x10,puVar3,&uStackX_8);
    return;
  }
  *puVar3 = uStackX_8;
  *(longlong *)(lVar2 + 0x18) = *(longlong *)(lVar2 + 0x18) + 8;
  return;
}

  


```

### ```141c3dd70```

```c
name=FUN_141c3dd70 body=141c3dd70..141c3e871 size=2818  

/* WARNING: Globals starting with '_' overlap smaller symbols at the same address */

undefined8 * FUN_141c3dd70(undefined8 param_1,undefined1 param_2)

{
  longlong *plVar1;
  longlong lVar2;
  undefined8 *puVar3;
  undefined8 *puVar4;
  undefined8 uVar5;
  undefined8 *puVar6;
  
  puVar6 = (undefined8 *)0x0;
  switch(param_2) {
  case 1:
    uVar5 = FUN_1443d5968(0x6e2d8);
    puVar6 = (undefined8 *)FUN_141eb06c0(uVar5);
    break;
  case 7:
    puVar6 = (undefined8 *)FUN_1443d5968(0x30);
    *puVar6 = &PTR_FUN_145207908;
    *puVar6 = &PTR_FUN_145207358;
    puVar6[3] = 0;
    puVar6[4] = 0;
    puVar6[5] = 0;
    DAT_1462bc740 = puVar6;
    puVar6[1] = 0;
    puVar6[2] = 0;
    break;
  case 8:
    uVar5 = FUN_1443d5968(0x2f0);
    puVar6 = (undefined8 *)FUN_141e77c20(uVar5);
    break;
  case 9:
    uVar5 = FUN_1443d5968(0x4e38);
    puVar6 = (undefined8 *)FUN_141e957a0(uVar5);
    break;
  case 10:
    puVar6 = (undefined8 *)FUN_1443d5968(0xae0);
    *puVar6 = &PTR_FUN_145207908;
    *puVar6 = &PTR_FUN_145208698;
    FUN_141c78f00(puVar6 + 1);
    *(undefined1 *)(puVar6 + 0xe0) = 0;
    puVar6[0xe1] = 0;
    FUN_1443d8b60(puVar6 + 0xe0,0,0x3e0);
    DAT_1462bc808 = puVar6;
    break;
  case 0xb:
    puVar6 = (undefined8 *)FUN_1443d5968(0x60);
    *puVar6 = &PTR_FUN_145207908;
    *puVar6 = &PTR_FUN_1452076a0;
    puVar4 = (undefined8 *)FUN_1443d5968(0x20);
    *puVar4 = 0;
    puVar4[1] = 0;
    puVar4[2] = 0;
    puVar4[3] = 0;
    *puVar4 = &PTR_FUN_1452030c8;
    puVar4[1] = 0;
    puVar4[2] = 0;
    puVar4[3] = 0;
    puVar6[2] = puVar4;
    puVar6[3] = 0;
    puVar6[4] = 0;
    puVar6[5] = 0;
    puVar6[6] = 0;
    puVar6[7] = 0;
    lVar2 = FUN_1443d5968(0x28);
    *(longlong *)lVar2 = lVar2;
    *(longlong *)(lVar2 + 8) = lVar2;
    *(longlong *)(lVar2 + 0x10) = lVar2;
    *(undefined2 *)(lVar2 + 0x18) = 0x101;
    puVar6[6] = lVar2;
    puVar6[8] = 0;
    puVar6[9] = 0;
    lVar2 = FUN_1443d5968(0x28);
    *(longlong *)lVar2 = lVar2;
    *(longlong *)(lVar2 + 8) = lVar2;
    *(longlong *)(lVar2 + 0x10) = lVar2;
    *(undefined2 *)(lVar2 + 0x18) = 0x101;
    puVar6[8] = lVar2;
    puVar6[10] = 0;
    puVar6[0xb] = 0;
    lVar2 = FUN_1443d5968(0x28);
    *(longlong *)lVar2 = lVar2;
    *(longlong *)(lVar2 + 8) = lVar2;
    *(longlong *)(lVar2 + 0x10) = lVar2;
    *(undefined2 *)(lVar2 + 0x18) = 0x101;
    puVar6[10] = lVar2;
    DAT_1462bc770 = puVar6;
    *(undefined4 *)(puVar6 + 1) = 0;
    break;
  case 0xc:
    uVar5 = FUN_1443d5968(0x118);
    puVar6 = (undefined8 *)FUN_141e7f150(uVar5);
    break;
  case 0xd:
    uVar5 = FUN_1443d5968(0x120);
    puVar6 = (undefined8 *)FUN_141e7d1f0(uVar5);
    break;
  case 0xe:
    uVar5 = FUN_1443d5968(0x83c0);
    puVar6 = (undefined8 *)FUN_141e8e870(uVar5);
    break;
  case 0xf:
    uVar5 = FUN_1443d5968(0x148);
    puVar6 = (undefined8 *)FUN_141e504a0(uVar5);
    break;
  case 0x10:
    uVar5 = FUN_1443d5968(0x1e8);
    puVar6 = (undefined8 *)FUN_141e52010(uVar5);
    break;
  case 0x11:
    uVar5 = FUN_1443d5968(0x210);
    puVar6 = (undefined8 *)FUN_141e69390(uVar5);
    break;
  case 0x12:
    puVar6 = (undefined8 *)FUN_1443d5968(0x78);
    *puVar6 = &PTR_FUN_145207908;
    *puVar6 = &PTR_FUN_1452080b8;
    puVar6[1] = 0;
    puVar6[2] = 0;
    lVar2 = FUN_1443d5968(0x40);
    *(longlong *)lVar2 = lVar2;
    *(longlong *)(lVar2 + 8) = lVar2;
    *(longlong *)(lVar2 + 0x10) = lVar2;
    *(undefined2 *)(lVar2 + 0x18) = 0x101;
    puVar6[1] = lVar2;
    puVar6[4] = &PTR_FUN_145203e80;
    puVar6[5] = 0;
    puVar6[6] = 0;
    puVar6[7] = 0;
    puVar6[8] = 0;
    puVar6[9] = 0;
    puVar6[10] = 0;
    puVar6[0xb] = 0;
    puVar6[0xc] = 0;
    lVar2 = FUN_1443d5968(0x38);
    *(longlong *)lVar2 = lVar2;
    *(longlong *)(lVar2 + 8) = lVar2;
    *(longlong *)(lVar2 + 0x10) = lVar2;
    *(undefined2 *)(lVar2 + 0x18) = 0x101;
    puVar6[0xb] = lVar2;
    puVar6[0xd] = 0;
    puVar6[0xe] = 0;
    lVar2 = FUN_1443d5968(0x38);
    *(longlong *)lVar2 = lVar2;
    *(longlong *)(lVar2 + 8) = lVar2;
    *(longlong *)(lVar2 + 0x10) = lVar2;
    *(undefined2 *)(lVar2 + 0x18) = 0x101;
    puVar6[0xd] = lVar2;
    DAT_1462bc7b8 = puVar6;
    *(undefined4 *)(puVar6 + 3) = 0;
    break;
  case 0x13:
    uVar5 = FUN_1443d5968(0x4600);
    puVar6 = (undefined8 *)FUN_141e53930(uVar5);
    break;
  case 0x14:
    uVar5 = FUN_1443d5968(0x8c8);
    puVar6 = (undefined8 *)FUN_141e9da70(uVar5);
    break;
  case 0x15:
    puVar6 = (undefined8 *)FUN_1443d5968(0x80);
    *puVar6 = &PTR_FUN_145207908;
    puVar6[1] = &PTR_FUN_1451fd280;
    *puVar6 = &PTR_FUN_145208750;
    puVar6[1] = &PTR__guard_check_icall_1452087e8;
    puVar6[2] = 0;
    puVar6[3] = 0;
    puVar6[4] = 0;
    puVar6[5] = 0;
    puVar6[6] = 0;
    lVar2 = FUN_1443d5968(0x48);
    *(longlong *)lVar2 = lVar2;
    *(longlong *)(lVar2 + 8) = lVar2;
    *(longlong *)(lVar2 + 0x10) = lVar2;
    *(undefined2 *)(lVar2 + 0x18) = 0x101;
    puVar6[5] = lVar2;
    DAT_1462bc828 = puVar6;
    puVar6[7] = 0;
    puVar6[8] = 0;
    *(undefined2 *)(puVar6 + 9) = 0;
    puVar6[10] = 0;
    puVar6[0xb] = 0;
    puVar6[0xc] = 0;
    puVar6[0xd] = 0;
    puVar6[0xe] = 0;
    puVar6[0xf] = 0;
    if ((ulonglong)((longlong)(puVar6[4] - puVar6[2]) / 0x1104) < 0xf) {
      FUN_141f107c0(puVar6 + 2);
    }
    break;
  case 0x16:
    puVar6 = (undefined8 *)FUN_1443d5968(0x38);
    *puVar6 = &PTR_FUN_145207908;
    *puVar6 = &PTR_FUN_145206ea8;
    DAT_1462bc730 = puVar6;
    puVar6[1] = 0;
    puVar6[2] = 0;
    puVar6[3] = 0;
    puVar6[4] = 0;
    puVar6[5] = 0;
    puVar6[6] = 0;
    break;
  case 0x17:
    uVar5 = FUN_1443d5968(0x400);
    puVar6 = (undefined8 *)FUN_141e873e0(uVar5);
    break;
  case 0x18:
    puVar6 = (undefined8 *)FUN_1443d5968(0x68);
    *puVar6 = &PTR_FUN_145207908;
    *puVar6 = &PTR_FUN_145206f40;
    DAT_1462bc720 = puVar6;
    puVar6[1] = 0;
    puVar6[2] = 0;
    puVar6[3] = 0;
    *(undefined4 *)(puVar6 + 4) = 0;
    puVar6[5] = 0;
    puVar6[6] = 0;
    puVar6[8] = 0;
    puVar6[7] = 0;
    puVar6[9] = 0;
    puVar6[10] = 0;
    puVar6[0xb] = 0;
    puVar6[0xc] = 0;
    break;
  case 0x19:
    uVar5 = FUN_1443d5968(0x248);
    puVar6 = (undefined8 *)FUN_141eb7040(uVar5);
    break;
  case 0x1a:
    puVar6 = (undefined8 *)FUN_1443d5968(0x10);
    *puVar6 = &PTR_FUN_145207908;
    *puVar6 = &DAT_145206c48;
    DAT_1462bc760 = puVar6;
    *(undefined4 *)(puVar6 + 1) = 0xf;
    break;
  case 0x1b:
    uVar5 = FUN_1443d5968(0x4688);
    puVar6 = (undefined8 *)FUN_141ec2320(uVar5);
    break;
  case 0x1c:
    puVar6 = (undefined8 *)FUN_1443d5968(0xe8);
    *puVar6 = &PTR_FUN_145207908;
    puVar6[1] = &PTR_FUN_1451fd280;
    *puVar6 = &PTR_FUN_145207eb0;
    puVar6[1] = &PTR_LAB_145207f48;
    puVar4 = (undefined8 *)FUN_1443d5968(0x20);
    *puVar4 = 0;
    puVar4[1] = 0;
    puVar4[2] = 0;
    puVar4[3] = 0;
    *puVar4 = &PTR_FUN_145203a10;
    puVar4[1] = 0;
    puVar4[2] = 0;
    puVar4[3] = 0;
    puVar6[2] = puVar4;
    puVar6[3] = 0;
    puVar6[4] = 0;
    puVar6[5] = 0;
    FUN_1443d612c(puVar6 + 6,0x18,3,FUN_140053fc0,thunk_FUN_140082590);
    *(undefined1 *)(puVar6 + 0x10) = 0;
    puVar6[0x10] = 0;
    puVar6[0x11] = 0;
    puVar6[0x12] = 0;
    puVar6[0x13] = 0;
    puVar6[0x14] = 0;
    puVar6[0x15] = 0;
    puVar6[0x16] = 0;
    puVar6[0x17] = 0;
    puVar6[0x18] = 0;
    puVar6[0x19] = 0;
    DAT_1462bc7b0 = puVar6;
    puVar6[0xf] = 0;
    puVar6[0x1a] = 0;
    puVar6[0x1b] = 0;
    *(undefined1 *)(puVar6 + 0x1c) = 0;
    break;
  case 0x1d:
    puVar6 = (undefined8 *)FUN_1443d5968(0xb8);
    *puVar6 = &PTR_FUN_145207908;
    *puVar6 = &PTR_FUN_145206d78;
    puVar6[7] = 0;
    puVar6[8] = 7;
    *(undefined2 *)(puVar6 + 5) = 0;
    puVar6[0xc] = 0;
    puVar6[0xd] = 7;
    *(undefined2 *)(puVar6 + 10) = 0;
    puVar6[0x11] = 0;
    puVar6[0x12] = 7;
    *(undefined2 *)(puVar6 + 0xf) = 0;
    plVar1 = puVar6 + 0x14;
    *plVar1 = 0;
    puVar6[0x15] = 0;
    lVar2 = FUN_1443d5968(0x48);
    *(longlong *)lVar2 = lVar2;
    *(longlong *)(lVar2 + 8) = lVar2;
    *(longlong *)(lVar2 + 0x10) = lVar2;
    *(undefined2 *)(lVar2 + 0x18) = 0x101;
    *plVar1 = lVar2;
    DAT_1462bc710 = puVar6;
    puVar6[1] = 0;
    puVar6[2] = 0;
    puVar6[3] = 0;
    puVar6[4] = 0;
    puVar6[9] = 0;
    puVar6[0xe] = 0;
    puVar6[0x16] = 0;
    puVar6[0x13] = 0;
    lVar2 = *plVar1;
    FUN_1400a10f0(plVar1,plVar1,*(undefined8 *)(lVar2 + 8));
    *(longlong *)(lVar2 + 8) = lVar2;
    *(longlong *)lVar2 = lVar2;
    *(longlong *)(lVar2 + 0x10) = lVar2;
    puVar6[0x15] = 0;
    break;
  case 0x1e:
    uVar5 = FUN_1443d5968(0xd0);
    puVar6 = (undefined8 *)FUN_141e4cef0(uVar5);
    break;
  case 0x1f:
    puVar6 = (undefined8 *)FUN_1443d5968(0x48);
    *puVar6 = &PTR_FUN_145207908;
    *puVar6 = &PTR_FUN_145207738;
    puVar6[1] = &PTR_LAB_1452077d0;
    DAT_1462bc7a0 = puVar6;
    puVar6[2] = 0;
    puVar6[3] = 0;
    puVar6[4] = 0;
    puVar6[5] = 0;
    puVar6[6] = 0;
    puVar6[7] = 0;
    *(undefined4 *)(puVar6 + 8) = 0;
    break;
  case 0x20:
    uVar5 = FUN_1443d5968(0x210);
    puVar6 = (undefined8 *)FUN_141e73650(uVar5);
    break;
  case 0x21:
    puVar6 = (undefined8 *)FUN_1443d5968(0x1e8);
    *puVar6 = &PTR_FUN_145207908;
    *puVar6 = &PTR_FUN_145206678;
    puVar6[1] = &PTR_LAB_1451fa278;
    *(undefined1 *)(puVar6 + 3) = 0;
    puVar6[3] = 0;
    puVar6[4] = 0;
    puVar6[5] = 0;
    puVar6[6] = 0;
    puVar6[7] = 0;
    puVar6[8] = 0;
    puVar6[9] = 0;
    puVar6[10] = 0;
    puVar6[0xb] = 0;
    puVar6[0xc] = 0;
    puVar6[0xd] = 0;
    puVar6[0xe] = 0;
    puVar6[0xf] = 0;
    puVar6[0x10] = 0;
    puVar6[0x11] = 0;
    puVar6[0x12] = 0;
    puVar6[0x13] = 0;
    puVar6[0x14] = 0;
    puVar6[0x1b] = 0;
    puVar6[0x1c] = 0;
    puVar6[0x1d] = 0;
    FUN_1443d612c(puVar6 + 0x1e,0x18,2,FUN_140053fc0,FUN_1400825f0);
    FUN_1443d612c(puVar6 + 0x24,0x20,6,FUN_14004dd70,FUN_14004dd90);
    puVar6[2] = 0;
    puVar6[0x17] = 0;
    puVar6[0x18] = 0;
    puVar6[0x19] = 0;
    puVar6[0x1a] = 0;
    puVar6[0x15] = 0;
    puVar6[0x16] = 0;
    _DAT_1462bc700 = puVar6;
    *(byte *)(puVar6 + 0x3c) = *(byte *)(puVar6 + 0x3c) & 0xfe;
    break;
  case 0x22:
    puVar6 = (undefined8 *)FUN_1443d5968(0x48);
    *puVar6 = &PTR_FUN_145207908;
    *puVar6 = &PTR_FUN_145206730;
    puVar6[1] = 0;
    puVar6[2] = 0;
    puVar4 = puVar6 + 3;
    *puVar4 = 0;
    puVar6[4] = 0;
    puVar6[5] = 0;
    puVar6[6] = 0;
    puVar6[7] = 0;
    puVar3 = (undefined8 *)FUN_1443d5968(0x10);
    puVar3[1] = 0;
    *puVar4 = puVar3;
    *puVar3 = puVar4;
    DAT_1462bc6f8 = puVar6;
    puVar6[8] = 0;
    break;
  case 0x23:
    uVar5 = FUN_1443d5968(0x228);
    puVar6 = (undefined8 *)FUN_141e70160(uVar5);
    break;
  case 0x24:
    puVar6 = (undefined8 *)FUN_1443d5968(0x88);
    *puVar6 = &PTR_FUN_145207908;
    *puVar6 = &PTR_FUN_1452081e8;
    puVar6[2] = 0;
    puVar6[3] = 0;
    puVar6[4] = 0;
    puVar6[5] = 0;
    puVar6[6] = 0;
    puVar6[7] = 0;
    puVar4 = (undefined8 *)FUN_1443d5968(0x20);
    *puVar4 = 0;
    puVar4[1] = 0;
    puVar4[2] = 0;
    puVar4[3] = 0;
    *puVar4 = &PTR_FUN_145203c70;
    puVar4[1] = 0;
    puVar4[2] = 0;
    puVar4[3] = 0;
    puVar6[1] = puVar4;
    FUN_1400d2d80(puVar6 + 8);
    DAT_1462bc7d8 = puVar6;
    break;
  case 0x25:
    uVar5 = FUN_1443d5968(0x360);
    puVar6 = (undefined8 *)FUN_141e83f50(uVar5);
    break;
  case 0x27:
    uVar5 = FUN_1443d5968(0x228);
    puVar6 = (undefined8 *)FUN_141e76ab0(uVar5);
  }
  return puVar6;
}

  

```

### ```141c3d9f0```

```c
name=FUN_141c3d9f0 body=141c3d9f0..141c3db76 size=391  

void FUN_141c3d9f0(longlong param_1,int param_2,byte param_3,undefined8 param_4,undefined8 param_5)

{
  longlong *plVar1;
  longlong lVar2;
  longlong lVar3;
  undefined8 *puVar4;
  ulonglong uVar5;
  ulonglong uVar6;
  ulonglong uVar7;
  byte bStack_38;
  undefined7 uStack_37;
  undefined8 uStack_30;
  longlong lStack_28;
  undefined8 uStack_20;
  
  uVar7 = (ulonglong)param_2;
  if ((ulonglong)(*(longlong *)(param_1 + 0x350) - *(longlong *)(param_1 + 0x348) >> 3) <= uVar7) {
    return;
  }
  plVar1 = (longlong *)(param_1 + 0x318);
  lVar2 = *(longlong *)(param_1 + 800);
  lVar3 = *plVar1;
  if (uVar7 < (ulonglong)(lVar2 - lVar3 >> 3)) goto LAB_141c3dab7;
  uVar6 = (ulonglong)(param_2 + 1);
  uVar5 = lVar2 - lVar3 >> 3;
  if (uVar6 < uVar5) {
    lVar3 = lVar3 + uVar6 * 8;
  }
  else {
    if (uVar6 <= uVar5) goto LAB_141c3dab7;
    if ((ulonglong)(*(longlong *)(param_1 + 0x328) - lVar3 >> 3) < uVar6) {
      FUN_140f1e8c0(plVar1,uVar6);
      goto LAB_141c3dab7;
    }
    lVar3 = (uVar6 - uVar5) * 8;
    FUN_1443d8b60(lVar2,0,lVar3);
    lVar3 = lVar3 + lVar2;
  }
  *(longlong *)(param_1 + 800) = lVar3;
LAB_141c3dab7:
  if (*(longlong *)(*plVar1 + uVar7 * 8) == 0) {
    puVar4 = (undefined8 *)FUN_1443d5968();
    *puVar4 = 0;
    puVar4[1] = 0;
    puVar4[2] = 0;
    *(undefined8 **)(*plVar1 + uVar7 * 8) = puVar4;
  }
  lVar3 = *(longlong *)(*(longlong *)(param_1 + 0x348) + uVar7 * 8);
  if ((lVar3 != 0) &&
     (lStack_28 = (**(code **)(**(longlong **)(param_1 + 0x230 + (ulonglong)param_3 * 8) + 0x80))(),
     lStack_28 != 0)) {
    *(longlong *)(lStack_28 + 8) = lVar3;
    uStack_20 = param_5;
    lVar3 = *(longlong *)(*plVar1 + uVar7 * 8);
    puVar4 = *(undefined8 **)(lVar3 + 8);
    if (puVar4 == *(undefined8 **)(lVar3 + 0x10)) {
      bStack_38 = param_3;
      uStack_30 = param_4;
      FUN_141cf4d80(lVar3,puVar4,&bStack_38);
    }
    else {
      *puVar4 = CONCAT71(uStack_37,param_3);
      puVar4[1] = param_4;
      puVar4[2] = lStack_28;
      puVar4[3] = param_5;
      *(longlong *)(lVar3 + 8) = *(longlong *)(lVar3 + 8) + 0x20;
    }
  }
  return;
}

  


```

### ```141c3e920```

```c
name=FUN_141c3e920 body=141c3e920..141c3f746 size=3623  

/* WARNING: Globals starting with '_' overlap smaller symbols at the same address */

undefined8 * FUN_141c3e920(undefined8 param_1,undefined1 param_2)

{
  undefined8 uVar1;
  undefined8 uVar2;
  undefined8 *puVar3;
  
  puVar3 = (undefined8 *)0x0;
  switch(param_2) {
  case 0:
    uVar2 = FUN_1443d5968(0x8e8);
    puVar3 = (undefined8 *)FUN_141d93480(uVar2);
    return puVar3;
  case 1:
    uVar2 = FUN_1443d5968(0x1e0);
    puVar3 = (undefined8 *)FUN_141da4cb0(uVar2);
    return puVar3;
  case 2:
    puVar3 = (undefined8 *)FUN_1443d5968(0xe8);
    *puVar3 = &PTR_FUN_1451fbff8;
    puVar3[1] = 0;
    puVar3[2] = 0;
    puVar3[3] = 0;
    puVar3[4] = &PTR_FUN_145053578;
    *puVar3 = &PTR_FUN_1451f9c90;
    puVar3[4] = &PTR_LAB_1451f9c60;
    puVar3[6] = 0;
    puVar3[7] = 0;
    puVar3[8] = 0;
    puVar3[9] = 0;
    puVar3[10] = 0;
    puVar3[0xb] = 0;
    *(undefined4 *)(puVar3 + 5) = 0;
    *(undefined4 *)(puVar3 + 0xc) = 0xffffffff;
    *(undefined1 *)((longlong)puVar3 + 100) = 0;
    *puVar3 = &PTR_FUN_1451fc0f0;
    puVar3[4] = &PTR_LAB_1451fc0c0;
    puVar3[0xd] = &PTR_FUN_1451fc0a0;
    puVar3[0xf] = 0;
    puVar3[0x10] = 0;
    puVar3[0x11] = 0;
    puVar3[0x12] = 0;
    puVar3[0x13] = 0;
    puVar3[0x14] = 0;
    DAT_1462bc688 = puVar3;
    puVar3[0xe] = 0;
    *(undefined1 *)(puVar3 + 0x15) = 1;
    *(undefined8 *)((longlong)puVar3 + 0xac) = 0;
    puVar3[0x17] = 0;
    puVar3[0x18] = 0;
    puVar3[0x19] = 0;
    puVar3[0x1a] = 0;
    puVar3[0x1b] = 0;
    puVar3[0x1c] = 0;
    break;
  case 3:
    puVar3 = (undefined8 *)FUN_1443d5968(0x68);
    *puVar3 = &PTR_FUN_1451fbff8;
    puVar3[1] = 0;
    puVar3[2] = 0;
    puVar3[3] = 0;
    *puVar3 = &PTR_FUN_1451fc400;
    puVar3[4] = &PTR_LAB_1451fc4d0;
    puVar3[6] = 0;
    puVar3[7] = 0;
    puVar3[8] = 0;
    puVar3[9] = 0;
    puVar3[10] = 0;
    puVar3[0xb] = 0;
    DAT_1462bc660 = puVar3;
    puVar3[5] = 0;
    *(undefined1 *)(puVar3 + 0xc) = 0;
    break;
  case 4:
    puVar3 = (undefined8 *)FUN_1443d5968(0xa8);
    *puVar3 = &PTR_FUN_1451fbff8;
    puVar3[1] = 0;
    puVar3[2] = 0;
    puVar3[3] = 0;
    puVar3[4] = &PTR_FUN_145053578;
    *puVar3 = &PTR_FUN_1451f9bb0;
    puVar3[4] = &PTR_LAB_1451f9b80;
    puVar3[6] = 0;
    puVar3[7] = 0;
    puVar3[8] = 0;
    puVar3[9] = 0;
    puVar3[10] = 0;
    puVar3[0xb] = 0;
    *(undefined4 *)(puVar3 + 5) = 0;
    *(undefined4 *)(puVar3 + 0xc) = 0xffffffff;
    *(undefined1 *)((longlong)puVar3 + 100) = 0;
    *puVar3 = &PTR_FUN_1451fcc90;
    puVar3[4] = &PTR_LAB_1451fcfb8;
    puVar3[0xd] = &PTR_LAB_1451fcf98;
    puVar3[0xf] = 0;
    puVar3[0x10] = 0;
    puVar3[0x11] = 0;
    puVar3[0x12] = 0;
    puVar3[0x13] = 0;
    puVar3[0x14] = 0;
    DAT_1462bc6e0 = puVar3;
    puVar3[0xe] = 0;
    break;
  case 5:
    puVar3 = (undefined8 *)FUN_1443d5968(0xe0);
    *puVar3 = &PTR_FUN_1451fbff8;
    puVar3[1] = 0;
    puVar3[2] = 0;
    puVar3[3] = 0;
    puVar3[4] = &PTR_FUN_145053578;
    *puVar3 = &PTR_FUN_1451f9d70;
    puVar3[4] = &PTR_LAB_1451f9d40;
    puVar3[6] = 0;
    puVar3[7] = 0;
    puVar3[8] = 0;
    puVar3[9] = 0;
    puVar3[10] = 0;
    puVar3[0xb] = 0;
    *(undefined4 *)(puVar3 + 5) = 0;
    *(undefined4 *)(puVar3 + 0xc) = 0xffffffff;
    *(undefined1 *)((longlong)puVar3 + 100) = 0;
    *puVar3 = &PTR_FUN_1451fd108;
    puVar3[4] = &PTR_LAB_1451fd0d8;
    puVar3[0xd] = &PTR_FUN_1451fd0b8;
    puVar3[0xf] = 0;
    puVar3[0x10] = 0;
    puVar3[0x11] = 0;
    puVar3[0x12] = 0;
    puVar3[0x13] = 0;
    puVar3[0x14] = 0;
    puVar3[0x15] = 0;
    puVar3[0x16] = 0;
    puVar3[0x17] = 0;
    DAT_1462bc6c8 = puVar3;
    puVar3[0xe] = 0;
    *(undefined4 *)(puVar3 + 0x18) = 0;
    *(undefined4 *)((longlong)puVar3 + 0xc4) = 0xffffffff;
    *(undefined4 *)(puVar3 + 0x19) = 0;
    puVar3[0x1a] = 0;
    *(undefined4 *)(puVar3 + 0x1b) = 0;
    break;
  case 6:
    puVar3 = (undefined8 *)FUN_1443d5968(0x20);
    *puVar3 = &PTR_FUN_1451fbff8;
    puVar3[1] = 0;
    puVar3[2] = 0;
    puVar3[3] = 0;
    *puVar3 = &PTR_FUN_1451fd2a0;
    break;
  case 7:
    puVar3 = (undefined8 *)FUN_1443d5968(0x38);
    *puVar3 = &PTR_FUN_1451fbff8;
    puVar3[1] = 0;
    puVar3[2] = 0;
    puVar3[3] = 0;
    *puVar3 = &PTR_FUN_1451fbd88;
    puVar3[4] = &PTR_FUN_1451fbd68;
    DAT_1462bc630 = puVar3;
    puVar3[5] = 0;
    puVar3[6] = 0;
    break;
  case 8:
    puVar3 = (undefined8 *)FUN_1443d5968(0xe8);
    *puVar3 = &PTR_FUN_1451fbff8;
    puVar3[1] = 0;
    puVar3[2] = 0;
    puVar3[3] = 0;
    *puVar3 = &PTR_FUN_1451fb800;
    puVar3[4] = &PTR_FUN_1451fb7e0;
    *(undefined1 *)(puVar3 + 9) = 0;
    puVar3[9] = 0;
    puVar3[10] = 0;
    puVar3[0xb] = 0;
    puVar3[0xc] = 0;
    puVar3[0xd] = 0;
    puVar3[0xe] = 0;
    puVar3[0xf] = 0;
    puVar3[0x10] = 0;
    puVar3[0x11] = 0;
    puVar3[0x12] = 0;
    puVar3[0x13] = 0;
    puVar3[0x14] = 0;
    puVar3[0x15] = 0;
    puVar3[0x16] = 0;
    puVar3[0x17] = 0;
    puVar3[0x18] = 0;
    puVar3[0x19] = 0;
    puVar3[0x1a] = 0;
    puVar3[0x1b] = 0;
    puVar3[0x1c] = 0;
    DAT_1462bc658 = puVar3;
    puVar3[5] = 0;
    puVar3[6] = 0;
    puVar3[7] = 0;
    *(undefined4 *)(puVar3 + 8) = 0x40a00000;
    *(undefined4 *)((longlong)puVar3 + 0x44) = 0xbf800000;
    break;
  case 9:
    puVar3 = (undefined8 *)FUN_1443d5968(0x38);
    *puVar3 = &PTR_FUN_1451fbff8;
    puVar3[1] = 0;
    puVar3[2] = 0;
    puVar3[3] = 0;
    *puVar3 = &PTR_FUN_1451fc978;
    puVar3[4] = &PTR_LAB_1451fc958;
    DAT_1462bc650 = puVar3;
    puVar3[5] = 0;
    puVar3[6] = 0;
    break;
  case 10:
    uVar2 = FUN_1443d5968(0x1a88);
    puVar3 = (undefined8 *)FUN_141d95f80(uVar2);
    return puVar3;
  case 0xb:
    puVar3 = (undefined8 *)FUN_1443d5968(0x140);
    *puVar3 = &PTR_FUN_1451fbff8;
    puVar3[1] = 0;
    puVar3[2] = 0;
    puVar3[3] = 0;
    *puVar3 = &PTR_FUN_1451fbe50;
    puVar3[4] = &PTR_LAB_1451fbe30;
    *(undefined1 *)(puVar3 + 7) = 0;
    puVar3[7] = 0;
    puVar3[8] = 0;
    puVar3[9] = 0;
    puVar3[10] = 0;
    puVar3[0xb] = 0;
    puVar3[0xc] = 0;
    puVar3[0xd] = 0;
    puVar3[0xe] = 0;
    puVar3[0xf] = 0;
    puVar3[0x10] = 0;
    puVar3[0x11] = 0;
    puVar3[0x12] = 0;
    puVar3[0x13] = 0;
    puVar3[0x14] = 0;
    puVar3[0x15] = 0;
    puVar3[0x16] = 0;
    puVar3[0x17] = 0;
    puVar3[0x18] = 0;
    puVar3[0x19] = 0;
    puVar3[0x1a] = 0;
    puVar3[0x1b] = 0;
    puVar3[0x1c] = 0;
    puVar3[0x1d] = 0;
    puVar3[0x1e] = 0;
    puVar3[0x1f] = 0;
    puVar3[0x20] = 0;
    puVar3[0x21] = 0;
    puVar3[0x22] = 0;
    puVar3[0x23] = 0;
    puVar3[0x24] = 0;
    puVar3[0x25] = 0;
    puVar3[0x26] = 0;
    DAT_1462bc638 = puVar3;
    puVar3[5] = 0;
    puVar3[6] = 0;
    *(undefined4 *)(puVar3 + 0x27) = 0x3f800000;
    *(byte *)((longlong)puVar3 + 0x13c) = *(byte *)((longlong)puVar3 + 0x13c) & 0xfc;
    break;
  case 0xc:
    puVar3 = (undefined8 *)FUN_1443d5968(0x138);
    *puVar3 = &PTR_FUN_1451fbff8;
    puVar3[1] = 0;
    puVar3[2] = 0;
    puVar3[3] = 0;
    puVar3[4] = &PTR_FUN_1451fd280;
    *puVar3 = &PTR_FUN_1451fc600;
    puVar3[4] = &PTR_LAB_1451fc788;
    puVar3[6] = 0;
    puVar3[7] = 0;
    puVar3[8] = 0;
    puVar3[0x16] = 0;
    puVar3[0x17] = 0;
    puVar3[0x18] = 0;
    puVar3[0x19] = 0;
    puVar3[0x1a] = 0;
    puVar3[0x1b] = 0;
    puVar3[0x1c] = 0;
    puVar3[0x1d] = 0;
    DAT_1462bc690 = puVar3;
    puVar3[5] = 0;
    puVar3[9] = 0;
    puVar3[10] = 0;
    *(undefined4 *)(puVar3 + 0x15) = 0xffffffff;
    puVar3[0x1e] = 0;
    puVar3[0x1f] = 0;
    puVar3[0x20] = 0;
    puVar3[0x21] = 0;
    puVar3[0x22] = 0;
    puVar3[0x23] = 0;
    puVar3[0x24] = 0;
    puVar3[0x25] = 0;
    puVar3[0x26] = 0;
    puVar3[0xb] = 0;
    puVar3[0xc] = 0;
    uVar1 = _UNK_14550fb48;
    uVar2 = _DAT_14550fb40;
    puVar3[0xd] = _DAT_14550fb40;
    puVar3[0xe] = uVar1;
    puVar3[0xf] = uVar2;
    puVar3[0x10] = uVar1;
    puVar3[0x11] = uVar2;
    puVar3[0x12] = uVar1;
    puVar3[0x13] = uVar2;
    puVar3[0x14] = uVar1;
    return puVar3;
  case 0xd:
    puVar3 = (undefined8 *)FUN_1443d5968(0x30);
    *puVar3 = &PTR_FUN_1451fbff8;
    puVar3[1] = 0;
    puVar3[2] = 0;
    puVar3[3] = 0;
    *puVar3 = &PTR_FUN_1451fca20;
    puVar3[4] = &PTR_LAB_1451fc938;
    puVar3[5] = 0;
    break;
  case 0xe:
    puVar3 = (undefined8 *)FUN_1443d5968(0x178);
    *puVar3 = &PTR_FUN_1451fbff8;
    puVar3[1] = 0;
    puVar3[2] = 0;
    puVar3[3] = 0;
    *puVar3 = &PTR_FUN_1451fc890;
    puVar3[4] = &PTR_LAB_1451fc870;
    puVar3[6] = 0;
    puVar3[7] = 0;
    puVar3[8] = 0;
    puVar3[9] = 0;
    puVar3[10] = 0;
    puVar3[0xb] = 0;
    puVar3[0xc] = 0;
    puVar3[0xd] = 0;
    puVar3[0xe] = 0;
    puVar3[0xf] = 0;
    puVar3[0x10] = 0;
    puVar3[0x11] = 0;
    puVar3[0x12] = 0;
    puVar3[0x13] = 0;
    puVar3[0x14] = 0;
    puVar3[0x15] = 0;
    puVar3[0x16] = 0;
    puVar3[0x17] = 0;
    puVar3[0x18] = 0;
    puVar3[0x19] = 0;
    puVar3[0x1a] = 0;
    puVar3[0x1b] = 0;
    puVar3[0x1c] = 0;
    puVar3[0x1d] = 0;
    puVar3[0x1e] = 0;
    puVar3[0x1f] = 0;
    puVar3[0x20] = 0;
    puVar3[0x21] = 0;
    puVar3[0x22] = 0;
    puVar3[0x23] = 0;
    DAT_1462bc6a0 = puVar3;
    puVar3[5] = 0;
    puVar3[0x2c] = 0;
    *(undefined4 *)(puVar3 + 0x2d) = 0x3f800000;
    puVar3[0x2e] = 0;
    puVar3[0x24] = 0;
    puVar3[0x25] = 0;
    puVar3[0x26] = 0;
    puVar3[0x27] = 0;
    puVar3[0x28] = 0;
    puVar3[0x29] = 0;
    puVar3[0x2a] = 0;
    puVar3[0x2b] = 0;
    break;
  case 0xf:
    uVar2 = FUN_1443d5968(0x150);
    puVar3 = (undefined8 *)FUN_141d887f0(uVar2);
    return puVar3;
  case 0x10:
    puVar3 = (undefined8 *)FUN_1443d5968(0x1c0);
    *puVar3 = &PTR_FUN_1451fbff8;
    puVar3[1] = 0;
    puVar3[2] = 0;
    puVar3[3] = 0;
    puVar3[4] = &PTR_FUN_1451fd280;
    *puVar3 = &PTR_FUN_1451fce28;
    puVar3[4] = &PTR_LAB_1451fce08;
    FUN_1443d612c(puVar3 + 5,0x10,0x19,FUN_141e060f0,FUN_141d8be50);
    DAT_1462bc6c0 = puVar3;
    puVar3[0x37] = 0;
    return puVar3;
  case 0x11:
    uVar2 = FUN_1443d5968(0x440);
    puVar3 = (undefined8 *)FUN_141d99810(uVar2);
    return puVar3;
  case 0x12:
    puVar3 = (undefined8 *)FUN_1443d5968(0x80);
    *puVar3 = &PTR_FUN_1451fbff8;
    puVar3[1] = 0;
    puVar3[2] = 0;
    puVar3[3] = 0;
    puVar3[4] = &PTR_FUN_145053578;
    *puVar3 = &PTR_FUN_1451f94c8;
    puVar3[4] = &PTR_LAB_1451f9498;
    puVar3[6] = 0;
    puVar3[7] = 0;
    puVar3[8] = 0;
    puVar3[9] = 0;
    puVar3[10] = 0;
    puVar3[0xb] = 0;
    *(undefined4 *)(puVar3 + 5) = 0;
    *(undefined4 *)(puVar3 + 0xc) = 0xffffffff;
    *(undefined1 *)((longlong)puVar3 + 100) = 0;
    *puVar3 = &PTR_FUN_1451fc6d8;
    puVar3[4] = &PTR_LAB_1451fc6a8;
    puVar3[0xd] = 0;
    puVar3[0xe] = 0;
    puVar3[0xf] = 0;
    DAT_1462bc678 = puVar3;
    break;
  case 0x13:
    puVar3 = (undefined8 *)FUN_1443d5968(0xf8);
    *puVar3 = &PTR_FUN_1451fbff8;
    puVar3[1] = 0;
    puVar3[2] = 0;
    puVar3[3] = 0;
    puVar3[4] = &PTR_FUN_1451fd280;
    *puVar3 = &PTR_FUN_1451fd1d8;
    puVar3[4] = &PTR_LAB_1451fd1b8;
    puVar3[5] = &PTR_FUN_1451f96b0;
    puVar3[6] = 0;
    puVar3[7] = 0;
    puVar3[8] = 0;
    puVar3[9] = 0;
    puVar3[10] = 0;
    puVar3[0xb] = 0;
    puVar3[0xc] = &PTR_FUN_1451f9810;
    puVar3[0xd] = 0;
    puVar3[0xe] = 0;
    puVar3[0xf] = 0;
    puVar3[0x10] = 0;
    puVar3[0x11] = 0;
    puVar3[0x12] = 0;
    puVar3[0x13] = 0;
    puVar3[0x14] = 0;
    puVar3[0x15] = 0;
    puVar3[0x16] = 0;
    puVar3[0x17] = 0;
    puVar3[0x18] = 0;
    puVar3[0x19] = 0;
    puVar3[0x1a] = 0;
    puVar3[0x1b] = 0;
    DAT_1462bc6d0 = puVar3;
    *(undefined4 *)(puVar3 + 0x1c) = 0xffffffff;
    *(undefined1 *)((longlong)puVar3 + 0xe4) = 1;
    puVar3[0x1d] = 0;
    puVar3[0x1e] = 0;
    return puVar3;
  case 0x14:
    uVar2 = FUN_1443d5968(0x200);
    puVar3 = (undefined8 *)FUN_141d90530(uVar2);
    return puVar3;
  case 0x15:
    puVar3 = (undefined8 *)FUN_1443d5968(0xa0);
    *puVar3 = &PTR_FUN_1451fbff8;
    puVar3[1] = 0;
    puVar3[2] = 0;
    puVar3[3] = 0;
    *puVar3 = &PTR_FUN_1451fd010;
    puVar3[4] = &PTR_LAB_1451fcff0;
    puVar3[0x10] = 0;
    puVar3[0x11] = 0;
    puVar3[0x12] = 0;
    DAT_1462bc6b8 = puVar3;
    puVar3[5] = 0;
    puVar3[6] = 0;
    puVar3[7] = 0;
    *(undefined1 *)(puVar3 + 8) = 0;
    *(undefined4 *)((longlong)puVar3 + 0x44) = 0;
    puVar3[0xc] = 0;
    puVar3[0xd] = 0;
    puVar3[0xe] = 0;
    puVar3[0xf] = 0;
    *(undefined4 *)(puVar3 + 0xb) = 0;
    *(undefined4 *)(puVar3 + 0x13) = 0;
    puVar3[9] = 0;
    puVar3[10] = 0;
    break;
  case 0x16:
    puVar3 = (undefined8 *)FUN_1443d5968(0xe8);
    *puVar3 = &PTR_FUN_1451fbff8;
    puVar3[1] = 0;
    puVar3[2] = 0;
    puVar3[3] = 0;
    puVar3[4] = &PTR_FUN_1451fd280;
    *puVar3 = &PTR_FUN_1451fc290;
    puVar3[4] = &PTR_LAB_1451fc248;
    puVar3[0xe] = 0;
    puVar3[0xf] = 0;
    puVar3[0x10] = 0;
    FUN_1443d612c(puVar3 + 0x11,0x18,4,FUN_140053fc0,FUN_1400eddd0);
    DAT_1462bc648 = puVar3;
    puVar3[5] = 0;
    puVar3[6] = 0;
    puVar3[7] = 0;
    puVar3[8] = 0;
    puVar3[9] = 0;
    puVar3[10] = 0;
    puVar3[0xb] = 0;
    puVar3[0xc] = 0;
    puVar3[0xd] = 0;
    return puVar3;
  case 0x17:
    puVar3 = (undefined8 *)FUN_1443d5968(0x40b0);
    *puVar3 = &PTR_FUN_1451fbff8;
    puVar3[1] = 0;
    puVar3[2] = 0;
    puVar3[3] = 0;
    puVar3[4] = &PTR_FUN_1451fd280;
    *puVar3 = &PTR_FUN_1451fc1a0;
    puVar3[4] = &PTR_FUN_1451fc270;
    *(undefined1 *)(puVar3 + 7) = 0;
    puVar3[8] = 0;
    FUN_1443d8b60(puVar3 + 7,0,0x4020);
    puVar3[0x80b] = 0;
    puVar3[0x80c] = 0;
    puVar3[0x80d] = 0;
    DAT_1462bc640 = puVar3;
    puVar3[5] = 0;
    puVar3[6] = 0;
    puVar3[0x80e] = 0;
    puVar3[0x80f] = 0;
    puVar3[0x810] = 0;
    puVar3[0x811] = 0;
    puVar3[0x812] = 0;
    puVar3[0x813] = 0;
    puVar3[0x814] = 0;
    puVar3[0x815] = 0;
    return puVar3;
  case 0x18:
    puVar3 = (undefined8 *)FUN_1443d5968(0xc0);
    *puVar3 = &PTR_FUN_1451fbff8;
    puVar3[1] = 0;
    puVar3[2] = 0;
    puVar3[3] = 0;
    *puVar3 = &PTR_FUN_1451fbf50;
    puVar3[4] = &PTR_LAB_1451fbf30;
    DAT_1462bc668 = puVar3;
    puVar3[5] = 0;
    puVar3[6] = 0;
    *(undefined1 *)(puVar3 + 0x17) = 0;
    puVar3[7] = 0;
    puVar3[8] = 0;
    break;
  case 0x19:
    puVar3 = (undefined8 *)FUN_1443d5968(0x50);
    *puVar3 = &PTR_FUN_1451fbff8;
    puVar3[1] = 0;
    puVar3[2] = 0;
    puVar3[3] = 0;
    *puVar3 = &PTR_FUN_1451fcef0;
    puVar3[4] = &PTR_LAB_1451fced0;
    puVar3[6] = 0;
    puVar3[7] = 0;
    puVar3[8] = 0;
    DAT_1462bc6d8 = puVar3;
    puVar3[5] = 0;
    *(undefined4 *)(puVar3 + 9) = 0;
  }
  return puVar3;
}

  


```

### ```141c412f0```

```c
name=FUN_141c412f0 body=141c412f0..141c41ac5 size=2006  

void FUN_141c412f0(longlong param_1)

{
  byte *pbVar1;
  ulonglong *puVar2;
  undefined4 uVar3;
  undefined4 uVar4;
  int *piVar5;
  longlong *plVar6;
  ulonglong *puVar7;
  ulonglong uVar8;
  undefined8 *puVar9;
  undefined1 auVar10 [16];
  longlong lVar11;
  char cVar12;
  uint uVar13;
  int iVar14;
  ulonglong uVar15;
  longlong *plVar16;
  longlong *plVar17;
  longlong *plVar18;
  undefined8 *puVar19;
  ulonglong uVar20;
  longlong lVar21;
  int *piVar22;
  undefined8 *puVar23;
  longlong lVar24;
  longlong lVar25;
  longlong lStackX_8;
  longlong lStackX_10;
  ulonglong uStackX_18;
  longlong *plStackX_20;
  undefined8 in_stack_ffffffffffffff88;
  undefined4 uVar26;
  undefined1 auStack_68 [40];
  
  lVar11 = DAT_1462d7748;
  lVar25 = 0x28;
  lStackX_8 = param_1;
  if (*(longlong *)(DAT_1462d7748 + 0x388) == 0) {
    plVar16 = (longlong *)(DAT_1462d7748 + 0xf0);
    lVar21 = 0x28;
    do {
      if ((longlong *)*plVar16 != (longlong *)0x0) {
        (**(code **)(*(longlong *)*plVar16 + 0x50))();
      }
      plVar16 = plVar16 + 1;
      lVar21 = lVar21 + -1;
    } while (lVar21 != 0);
  }
  plVar16 = (longlong *)(lVar11 + 0xf0);
  lVar21 = 0x28;
  plVar17 = plVar16;
  do {
    if (((longlong *)*plVar17 != (longlong *)0x0) &&
       (cVar12 = (**(code **)(*(longlong *)*plVar17 + 8))(), cVar12 != '\0')) {
      (**(code **)(*(longlong *)*plVar17 + 0x40))();
    }
    plVar17 = plVar17 + 1;
    lVar21 = lVar21 + -1;
  } while (lVar21 != 0);
  plVar17 = (longlong *)(lVar11 + 0x230);
  lVar24 = 0x1a;
  lVar21 = 0x1a;
  plVar18 = plVar17;
  do {
    if (((longlong *)*plVar18 != (longlong *)0x0) &&
       (cVar12 = (**(code **)(*(longlong *)*plVar18 + 8))(), cVar12 != '\0')) {
      (**(code **)(*(longlong *)*plVar18 + 0x40))();
    }
    plVar18 = plVar18 + 1;
    lVar21 = lVar21 + -1;
  } while (lVar21 != 0);
  lVar21 = 0x1a;
  plVar18 = plVar17;
  do {
    if (((longlong *)*plVar18 != (longlong *)0x0) &&
       (cVar12 = (**(code **)(*(longlong *)*plVar18 + 8))(), cVar12 != '\0')) {
      (**(code **)(*(longlong *)*plVar18 + 0x48))();
    }
    plVar18 = plVar18 + 1;
    lVar21 = lVar21 + -1;
  } while (lVar21 != 0);
  lVar21 = 0x1a;
  plVar18 = plVar17;
  do {
    if (((longlong *)*plVar18 != (longlong *)0x0) &&
       (cVar12 = (**(code **)(*(longlong *)*plVar18 + 8))(), cVar12 != '\0')) {
      (**(code **)(*(longlong *)*plVar18 + 0x50))();
    }
    plVar18 = plVar18 + 1;
    lVar21 = lVar21 + -1;
  } while (lVar21 != 0);
  (**(code **)(*DAT_1462bc5e0 + 0x48))();
  if ((*(longlong *)(lVar11 + 0x3c0) != 0) && (*(longlong *)(lVar11 + 0x388) == 0)) {
    FUN_141d0c390();
  }
  lVar21 = 0x28;
  plVar18 = plVar16;
  do {
    if (((longlong *)*plVar18 != (longlong *)0x0) &&
       (cVar12 = (**(code **)(*(longlong *)*plVar18 + 8))(), cVar12 != '\0')) {
      (**(code **)(*(longlong *)*plVar18 + 0x60))();
    }
    plVar18 = plVar18 + 1;
    lVar21 = lVar21 + -1;
  } while (lVar21 != 0);
  lVar21 = 0x1a;
  plVar18 = plVar17;
  do {
    if (((longlong *)*plVar18 != (longlong *)0x0) &&
       (cVar12 = (**(code **)(*(longlong *)*plVar18 + 8))(), cVar12 != '\0')) {
      (**(code **)(*(longlong *)*plVar18 + 0x58))();
    }
    plVar18 = plVar18 + 1;
    lVar21 = lVar21 + -1;
  } while (lVar21 != 0);
  piVar5 = *(int **)(lVar11 + 0x368);
  for (piVar22 = *(int **)(lVar11 + 0x360); piVar22 != piVar5; piVar22 = piVar22 + 1) {
    plVar18 = *(longlong **)(*(longlong *)(lVar11 + 0x348) + (longlong)*piVar22 * 8);
    if (((plVar18 != (longlong *)0x0) &&
        (plVar6 = *(longlong **)(lVar11 + 0xf0 + (ulonglong)*(byte *)((longlong)plVar18 + 0xc) * 8),
        plVar6 != (longlong *)0x0)) && (cVar12 = (**(code **)(*plVar6 + 8))(), cVar12 != '\0')) {
      (**(code **)(*plVar18 + 0x18))(plVar18);
    }
  }
  if ((*(byte *)(lVar11 + 0x300) & 1) == 0) {
    lVar21 = *(longlong *)ThreadLocalStoragePointer;
    if (*(char *)(lVar21 + 0x14) == '\0') {
      FUN_1443d62dc();
    }
    (**(code **)(**(longlong **)(*(longlong *)(lVar21 + 0x1560) + 0x30) + 0x38))();
  }
  else {
    FUN_141c42b00(lVar11);
    lVar21 = DAT_1462bc820[0x12];
    FUN_141db83c0(DAT_1462bc820[0x13]);
    FUN_141db83c0(lVar21);
    FUN_141c41f80(lVar11);
  }
  lVar21 = 0x28;
  plVar18 = plVar16;
  do {
    if (((longlong *)*plVar18 != (longlong *)0x0) &&
       (cVar12 = (**(code **)(*(longlong *)*plVar18 + 8))(), cVar12 != '\0')) {
      (**(code **)(*(longlong *)*plVar18 + 0x68))();
    }
    plVar18 = plVar18 + 1;
    lVar21 = lVar21 + -1;
  } while (lVar21 != 0);
  lVar21 = 0x1a;
  plVar18 = plVar17;
  do {
    if (((longlong *)*plVar18 != (longlong *)0x0) &&
       (cVar12 = (**(code **)(*(longlong *)*plVar18 + 8))(), cVar12 != '\0')) {
      (**(code **)(*(longlong *)*plVar18 + 0x60))();
    }
    plVar18 = plVar18 + 1;
    lVar21 = lVar21 + -1;
  } while (lVar21 != 0);
  puVar23 = *(undefined8 **)(lVar11 + 0x338);
  for (puVar19 = *(undefined8 **)(lVar11 + 0x330); puVar19 != puVar23; puVar19 = puVar19 + 1) {
    (**(code **)(*(longlong *)*puVar19 + 0x30))();
  }
  do {
    if ((longlong *)*plVar17 != (longlong *)0x0) {
      (**(code **)(*(longlong *)*plVar17 + 0x68))();
    }
    plVar17 = plVar17 + 1;
    lVar24 = lVar24 + -1;
  } while (lVar24 != 0);
  do {
    if ((longlong *)*plVar16 != (longlong *)0x0) {
      (**(code **)(*(longlong *)*plVar16 + 0x70))();
    }
    uVar26 = (undefined4)((ulonglong)in_stack_ffffffffffffff88 >> 0x20);
    plVar16 = plVar16 + 1;
    lVar25 = lVar25 + -1;
  } while (lVar25 != 0);
  (**(code **)(*DAT_1462bc820 + 0xb0))(DAT_1462bc820,0,0,*(longlong *)(lVar11 + 0x388) == 0);
  if ((*(char *)(lVar11 + 0x390) != '\0') && (*(longlong *)(lVar11 + 0x388) == 0)) {
    uVar3 = *(undefined4 *)(lVar11 + 0x3bc);
    uVar4 = *(undefined4 *)(lVar11 + 0x3b8);
    plVar16 = (longlong *)(lVar11 + 0x398);
    if (7 < *(ulonglong *)(lVar11 + 0x3b0)) {
      plVar16 = (longlong *)*plVar16;
    }
    FUN_140051850(auStack_68,plVar16);
    lVar25 = *(longlong *)ThreadLocalStoragePointer;
    if (*(char *)(lVar25 + 0x14) == '\0') {
      FUN_1443d62dc();
    }
    plVar16 = *(longlong **)(*(longlong *)(lVar25 + 0x1560) + 0x28);
    lVar25 = **(longlong **)
               (plVar16[0x19] + (plVar16[0x1b] + -1 + plVar16[0x1c] & plVar16[0x1a] - 1U) * 8);
    if ((lVar25 != 0) && (lVar25 = *(longlong *)(lVar25 + 8), lVar25 != 0)) {
      (**(code **)(*plVar16 + 0xe8))(plVar16,lVar25,auStack_68,uVar4,CONCAT44(uVar26,uVar3));
    }
    FUN_14004ee50(auStack_68);
    *(undefined1 *)(lVar11 + 0x390) = 0;
  }
  if (((*(longlong *)(lVar11 + 0x3c0) != 0) && (*(longlong *)(lVar11 + 0x388) == 0)) &&
     (cVar12 = FUN_141d0bf80(), cVar12 == '\0')) {
    FUN_141c42960(lVar11);
  }
  (**(code **)(*DAT_1462bc5e0 + 0x50))();
  if (*(longlong *)(lVar11 + 0x388) == 0) {
    *(int *)(lVar11 + 1000) = *(int *)(lVar11 + 1000) + 1;
    *(undefined1 *)(lVar11 + 0x408) = 0;
    (**(code **)(*DAT_1462bc5e0 + 0x30))();
    lVar25 = FUN_141fc9370();
    if (*(char *)(lVar25 + 8) == '\0') {
      uVar13 = (*DAT_144ec9418)();
      uVar20 = (ulonglong)uVar13 * 1000;
    }
    else {
      iVar14 = (*DAT_144ec9420)(&lStackX_10);
      lVar21 = lStackX_8;
      if (iVar14 != 0) {
        lVar21 = lStackX_10;
      }
      uVar20 = (ulonglong)(lVar21 * 1000000) / *(ulonglong *)(lVar25 + 0x10);
    }
    lVar25 = DAT_1462bc818;
    if (*(longlong *)(lVar11 + 0x3f0) != 0) {
      uVar15 = uVar20 - *(longlong *)(lVar11 + 0x3f0);
      puVar2 = (ulonglong *)(DAT_1462bc818 + 0x36510);
      *puVar2 = uVar15;
      auVar10._8_8_ = 0;
      auVar10._0_8_ = uVar15;
      lVar21 = SUB168(ZEXT816(0x624dd2f1a9fbe77) * auVar10,8);
      iVar14 = (int)((uVar15 - lVar21 >> 1) + lVar21 >> 9);
      lStackX_8 = CONCAT44(lStackX_8._4_4_,iVar14);
      *(int *)(lVar25 + 0x6e208) = *(int *)(lVar25 + 0x6e208) + iVar14;
      *(int *)(lVar25 + 0x6e20c) = *(int *)(lVar25 + 0x6e20c) + 1;
      FUN_140708a70(lVar25 + 0x6e210);
      if (100 < *(ulonglong *)(lVar25 + 0x6e230)) {
        lVar21 = *(ulonglong *)(lVar25 + 0x6e230) - 1;
        *(longlong *)(lVar25 + 0x6e230) = lVar21;
        if (lVar21 == 0) {
          *(undefined8 *)(lVar25 + 0x6e228) = 0;
        }
        else {
          *(longlong *)(lVar25 + 0x6e228) = *(longlong *)(lVar25 + 0x6e228) + 1;
        }
      }
      lVar21 = *(longlong *)(lVar25 + 0x6e2d0);
      if (lVar21 != 0) {
        lVar24 = FUN_141fc9370();
        if (*(char *)(lVar24 + 8) == '\0') {
          uVar13 = (*DAT_144ec9418)();
          uStackX_18 = (ulonglong)uVar13 * 1000;
        }
        else {
          (*DAT_144ec9420)(&lStackX_8);
          uStackX_18 = (ulonglong)(lStackX_8 * 1000000) / *(ulonglong *)(lVar24 + 0x10);
        }
        puVar7 = *(ulonglong **)(lVar21 + 8);
        if (puVar7 == *(ulonglong **)(lVar21 + 0x10)) {
          FUN_141f1d580(lVar21,puVar7,&uStackX_18,puVar2,(ulonglong *)(lVar25 + 0x36508));
        }
        else {
          uVar15 = *(ulonglong *)(lVar25 + 0x36508);
          uVar8 = *puVar2;
          *puVar7 = uStackX_18;
          puVar7[1] = uVar8;
          puVar7[2] = uVar15;
          *(longlong *)(lVar21 + 8) = *(longlong *)(lVar21 + 8) + 0x18;
        }
      }
    }
    *(ulonglong *)(lVar11 + 0x3f0) = uVar20;
  }
  plVar16 = *(longlong **)(lVar11 + 0x350);
  for (plVar17 = *(longlong **)(lVar11 + 0x348); plVar17 != plVar16; plVar17 = plVar17 + 1) {
    lVar25 = *plVar17;
    if (lVar25 != 0) {
      *(undefined1 *)(lVar25 + 0xd) = 0;
      for (plVar18 = (longlong *)(lVar25 + 0x18); plVar18 != (longlong *)(lVar25 + 0x38);
          plVar18 = plVar18 + 1) {
        if (*plVar18 != 0) {
          pbVar1 = (byte *)(*plVar18 + 0x18);
          *pbVar1 = *pbVar1 & 0xfe;
        }
      }
    }
  }
  if (*(longlong *)(lVar11 + 0x388) != 0) {
    plVar16 = (longlong *)DAT_1462bc820[2];
    for (plVar17 = (longlong *)DAT_1462bc820[1]; plVar17 != plVar16; plVar17 = plVar17 + 1) {
      plVar18 = (longlong *)*plVar17;
      if (plVar18 != (longlong *)0x0) {
        if ((1 < (ulonglong)plVar18[0x1c]) &&
           (lVar25 = plVar18[0x1c] - 1, plVar18[0x1c] = lVar25, lVar25 == 0)) {
          plVar18[0x1b] = 0;
        }
        if (plVar18[0x21] != 0) {
          (**(code **)(*plVar18 + 0x68))
                    (plVar18,*(undefined8 *)
                              (plVar18[0x1e] +
                              (plVar18[0x20] + plVar18[0x21] + -1 & plVar18[0x1f] - 1U) * 8));
          plVar6 = plVar18 + 0x21;
          *plVar6 = *plVar6 + -1;
          if (*plVar6 == 0) {
            plVar18[0x20] = 0;
          }
        }
      }
    }
    *(undefined8 *)(lVar11 + 0x388) = 0;
  }
  if (-1 < *(int *)(lVar11 + 0x3f8)) {
    *(undefined4 *)(lVar11 + 0x3f8) = 0xffffffff;
    *(undefined4 *)(DAT_1462bc5e8 + 0x84) = 0xffffffff;
  }
  plVar16 = DAT_1462d7738;
  if (DAT_1462d7738 != (longlong *)0x0) {
    plStackX_20 = DAT_1462d7738;
    if (((*DAT_1462d7738 == 0) || (iVar14 = (*DAT_144ec95d8)(), iVar14 == 0)) && (*plVar16 != 0)) {
      (*DAT_144ec95d0)();
    }
    plVar16[4] = 0;
    puVar23 = (undefined8 *)plVar16[5];
    puVar19 = (undefined8 *)plVar16[6];
    if (puVar23 != puVar19) {
      do {
        FUN_1443e9800(*puVar23);
        puVar23 = puVar23 + 1;
      } while (puVar23 != puVar19);
      puVar23 = (undefined8 *)plVar16[5];
    }
    plVar16[6] = (longlong)puVar23;
    puVar23 = (undefined8 *)plVar16[9];
    for (puVar19 = (undefined8 *)plVar16[8]; puVar19 != puVar23; puVar19 = puVar19 + 1) {
      puVar9 = (undefined8 *)*puVar19;
      *puVar9 = 0;
      puVar9[1] = 0;
      puVar9[2] = 0;
    }
    if (*plVar16 != 0) {
      (*DAT_144ec95e0)();
    }
  }
  return;
}

  


```

### ```141c41f80```

```c
name=FUN_141c41f80 body=141c41f80..141c42162 size=483  

void FUN_141c41f80(longlong *param_1)

{
  int *piVar1;
  longlong lVar2;
  longlong lVar3;
  int *piVar4;
  longlong *plVar5;
  char *pcVar6;
  longlong *plVar7;
  longlong lVar8;
  
  lVar8 = *(longlong *)ThreadLocalStoragePointer;
  pcVar6 = (char *)(lVar8 + 0x14);
  if (*pcVar6 == '\0') {
    FUN_1443d62dc();
  }
  plVar7 = (longlong *)(lVar8 + 0x1560);
  (**(code **)(**(longlong **)(*plVar7 + 0x30) + 0x38))();
  if (((int)param_1[0x6f] != -1) && ((*(byte *)((longlong)param_1 + 0xe4) & 0x40) == 0)) {
    lVar3 = 4;
    lVar2 = 4;
    plVar5 = param_1 + 0x6f;
    lVar8 = 0x10;
    do {
      FUN_1400ca070(DAT_1462bc210,(int)*plVar5,param_1,*(undefined8 *)(lVar8 + param_1[0x66]),0);
      lVar8 = lVar8 + 8;
      plVar5 = (longlong *)((longlong)plVar5 + 4);
      lVar2 = lVar2 + -1;
    } while (lVar2 != 0);
    (**(code **)(*param_1 + 0x10))(param_1,*(undefined8 *)param_1[0x66]);
    plVar5 = param_1 + 0x6f;
    do {
      FUN_1400c9fe0(DAT_1462bc210,(int)*plVar5);
      plVar5 = (longlong *)((longlong)plVar5 + 4);
      lVar3 = lVar3 + -1;
    } while (lVar3 != 0);
  }
  piVar1 = (int *)param_1[0x6d];
  for (piVar4 = (int *)param_1[0x6c]; piVar4 != piVar1; piVar4 = piVar4 + 1) {
    if (((((ulonglong)(longlong)*piVar4 < (ulonglong)(param_1[0x6a] - param_1[0x69] >> 3)) &&
         (plVar5 = *(longlong **)(param_1[0x69] + (longlong)*piVar4 * 8), plVar5 != (longlong *)0x0)
         ) && ((int)plVar5[1] != 0)) &&
       (((**(code **)(*plVar5 + 0x38))(plVar5), *(char *)((longlong)plVar5 + 0xd) != '\0' &&
        (((int)param_1[0x6f] == -1 || ((*(byte *)((longlong)param_1 + 0xe4) & 0x40) != 0)))))) {
      FUN_141c423d0(param_1,plVar5);
    }
  }
  lVar8 = *(longlong *)param_1[0x66];
  if (*pcVar6 == '\0') {
    FUN_1443d62dc();
  }
  *plVar7 = lVar8;
  plVar7 = *(longlong **)param_1[0x69];
  if (plVar7 != (longlong *)0x0) {
    plVar5 = (longlong *)plVar7[3];
    *(longlong **)(lVar8 + 0x28) = plVar5;
    *(longlong **)(lVar8 + 0x30) = plVar7;
    *(undefined8 *)(lVar8 + 0x38) = 0;
    (**(code **)(*plVar5 + 0x248))(plVar5,(int)plVar7[1]);
    (**(code **)(*plVar7 + 0x28))(plVar7);
  }
  return;
}

  


```

### ```141c42170```

```c
name=FUN_141c42170 body=141c42170..141c423ce size=607  

void FUN_141c42170(longlong param_1,longlong param_2)

{
  longlong *plVar1;
  longlong *plVar2;
  longlong *plVar3;
  longlong lVar4;
  longlong *plVar5;
  longlong lVar6;
  undefined8 uVar7;
  char cVar8;
  ulonglong uVar9;
  ulonglong uVar10;
  longlong lVar11;
  longlong *plVar12;
  longlong *plVar13;
  char *pcVar14;
  
  lVar11 = *(longlong *)ThreadLocalStoragePointer;
  pcVar14 = (char *)(lVar11 + 0x14);
  if (*pcVar14 == '\0') {
    FUN_1443d62dc();
  }
  plVar13 = (longlong *)(lVar11 + 0x1560);
  *plVar13 = param_2;
  plVar12 = *(longlong **)(param_2 + 0x10);
  plVar1 = *(longlong **)(param_2 + 0x18);
  do {
    if (plVar12 == plVar1) {
      return;
    }
    plVar2 = (longlong *)*plVar12;
    if ((plVar2 != (longlong *)0x0) && (*(char *)((longlong)plVar2 + 0xd) != '\0')) {
      if (*pcVar14 == '\0') {
        FUN_1443d62dc();
      }
      plVar3 = (longlong *)plVar2[3];
      lVar11 = *plVar13;
      *(longlong **)(lVar11 + 0x28) = plVar3;
      *(longlong **)(lVar11 + 0x30) = plVar2;
      *(undefined8 *)(lVar11 + 0x38) = 0;
      (**(code **)(*plVar3 + 0x248))(plVar3,(int)plVar2[1]);
      cVar8 = (**(code **)(*plVar2 + 0x28))(plVar2);
      if ((cVar8 != '\0') && (*(longlong *)(lVar11 + 0x28) != 0)) {
        if ((*(uint *)(plVar2 + 1) <
             (uint)(*(longlong *)(param_1 + 800) - *(longlong *)(param_1 + 0x318) >> 3)) &&
           (plVar3 = *(longlong **)
                      (*(longlong *)(param_1 + 0x318) + (ulonglong)*(uint *)(plVar2 + 1) * 8),
           plVar3 != (longlong *)0x0)) {
          uVar9 = 0;
          uVar10 = plVar3[1] - *plVar3 >> 5;
          if (uVar10 != 0) {
            lVar11 = 0;
            do {
              lVar4 = *plVar3;
              if ((ulonglong)(plVar3[1] - lVar4 >> 5) <= uVar9) {
                    /* WARNING: Subroutine does not return */
                FUN_140138760();
              }
              plVar5 = *(longlong **)(param_1 + 0x230 + (ulonglong)*(byte *)(lVar11 + lVar4) * 8);
              if ((plVar5 != (longlong *)0x0) &&
                 (cVar8 = (**(code **)(*plVar5 + 8))(), cVar8 != '\0')) {
                if (*pcVar14 == '\0') {
                  FUN_1443d62dc();
                }
                lVar6 = *plVar13;
                *(undefined8 *)(lVar6 + 0x38) = *(undefined8 *)(lVar11 + 0x10 + lVar4);
                *(undefined8 *)(lVar6 + 0x40) = *(undefined8 *)(lVar11 + 0x18 + lVar4);
                (**(code **)(lVar11 + 8 + lVar4))(*(undefined8 *)(lVar11 + 0x10 + lVar4));
                if (*pcVar14 == '\0') {
                  FUN_1443d62dc();
                }
                lVar4 = *plVar13;
                *(undefined8 *)(lVar4 + 0x38) = 0;
                *(undefined1 **)(lVar4 + 0x40) = &DAT_14504cb43;
              }
              uVar9 = uVar9 + 1;
              lVar11 = lVar11 + 0x20;
            } while (uVar9 < uVar10);
          }
        }
        if ((int)plVar2[1] == 1) {
          uVar7 = *(undefined8 *)(DAT_1462bc820 + 0xa0);
          FUN_141db83c0(*(undefined8 *)(DAT_1462bc820 + 0xa8));
          FUN_141db83c0(uVar7);
        }
        if (*pcVar14 == '\0') {
          FUN_1443d62dc();
        }
        lVar11 = *plVar13;
        if (*(longlong **)(lVar11 + 0x30) != (longlong *)0x0) {
          (**(code **)(**(longlong **)(lVar11 + 0x30) + 0x30))();
        }
        *(undefined8 *)(lVar11 + 0x28) = 0;
        *(undefined8 *)(lVar11 + 0x30) = 0;
        *(undefined8 *)(lVar11 + 0x38) = 0;
      }
    }
    plVar12 = plVar12 + 1;
  } while( true );
}

  

```

### ```141c43a10```

```c
name=FUN_141c43a10 body=141c43a10..141c43b99 size=394  

undefined8
FUN_141c43a10(longlong param_1,undefined1 *param_2,int *param_3,undefined8 param_4,
             undefined8 param_5)

{
  undefined8 *puVar1;
  undefined8 uVar2;
  undefined1 auStack_58 [56];
  undefined8 uStack_20;
  
  FUN_141c43ba0();
  *(undefined1 *)(param_1 + 0x28) = *param_2;
  if (*param_3 == 0) {
    puVar1 = (undefined8 *)FUN_1443d5968(0x410);
    FUN_141c376e0(puVar1);
    *puVar1 = &PTR_FUN_1451f5638;
  }
  else {
    if (*param_3 != 1) {
      return 0x44d;
    }
    puVar1 = (undefined8 *)FUN_1443d5968(0x410);
    FUN_141c376e0(puVar1);
    *puVar1 = &PTR_FUN_1451f3fb8;
    DAT_1462d7888 = puVar1;
  }
  if (puVar1 == (undefined8 *)0x0) {
    return 0x44d;
  }
  uVar2 = FUN_141c3f7b0(puVar1,param_3,param_4,param_5);
  if ((int)uVar2 == 0) {
    uStack_20 = 0;
    FUN_141c43ef0(param_1,0,*(byte *)(param_1 + 0x28) & 1,auStack_58);
    uVar2 = FUN_1443d5968(0xb0);
    uVar2 = FUN_141c367e0(uVar2);
    *(undefined8 *)(param_1 + 0x150) = uVar2;
    uVar2 = FUN_1443d5968(0xb0);
    uVar2 = FUN_141c367e0(uVar2);
    *(undefined8 *)(param_1 + 0x158) = uVar2;
    uVar2 = FUN_1443d5968(0xa8);
    uVar2 = FUN_1400960e0(uVar2,1);
    *(undefined8 *)(param_1 + 0x50) = uVar2;
    puVar1 = (undefined8 *)FUN_1443d5968(0x18);
    FUN_141fa5380(puVar1);
    *puVar1 = &PTR_FUN_1451f1a48;
    *(undefined8 **)(param_1 + 0x60) = puVar1;
    uVar2 = 0;
  }
  return uVar2;
}

  


```

### ```141c423d0```

```c
name=FUN_141c423d0 body=141c423d0..141c425f1 size=546  

void FUN_141c423d0(longlong param_1,longlong *param_2)

{
  longlong lVar1;
  longlong *plVar2;
  longlong lVar3;
  longlong *plVar4;
  longlong lVar5;
  undefined8 uVar6;
  char cVar7;
  uint uVar8;
  ulonglong uVar9;
  longlong lVar10;
  ulonglong uVar11;
  
  if ((param_2 != (longlong *)0x0) && (*(char *)((longlong)param_2 + 0xd) != '\0')) {
    lVar1 = *(longlong *)ThreadLocalStoragePointer;
    if (*(char *)(lVar1 + 0x14) == '\0') {
      FUN_1443d62dc();
    }
    plVar2 = (longlong *)param_2[3];
    lVar10 = *(longlong *)(lVar1 + 0x1560);
    *(longlong **)(lVar10 + 0x28) = plVar2;
    *(longlong **)(lVar10 + 0x30) = param_2;
    *(undefined8 *)(lVar10 + 0x38) = 0;
    (**(code **)(*plVar2 + 0x248))(plVar2,(int)param_2[1]);
    cVar7 = (**(code **)(*param_2 + 0x28))(param_2);
    if ((cVar7 != '\0') && (*(longlong *)(lVar10 + 0x28) != 0)) {
      uVar8 = *(uint *)(param_2 + 1);
      if ((uVar8 < (uint)(*(longlong *)(param_1 + 800) - *(longlong *)(param_1 + 0x318) >> 3)) &&
         (plVar2 = *(longlong **)(*(longlong *)(param_1 + 0x318) + (ulonglong)uVar8 * 8),
         plVar2 != (longlong *)0x0)) {
        uVar9 = 0;
        uVar11 = plVar2[1] - *plVar2 >> 5;
        if (uVar11 != 0) {
          lVar10 = 0;
          do {
            lVar3 = *plVar2;
            if ((ulonglong)(plVar2[1] - lVar3 >> 5) <= uVar9) {
                    /* WARNING: Subroutine does not return */
              FUN_140138760();
            }
            plVar4 = *(longlong **)(param_1 + 0x230 + (ulonglong)*(byte *)(lVar10 + lVar3) * 8);
            if ((plVar4 != (longlong *)0x0) && (cVar7 = (**(code **)(*plVar4 + 8))(), cVar7 != '\0')
               ) {
              if (*(char *)(lVar1 + 0x14) == '\0') {
                FUN_1443d62dc();
              }
              lVar5 = *(longlong *)(lVar1 + 0x1560);
              *(undefined8 *)(lVar5 + 0x38) = *(undefined8 *)(lVar10 + 0x10 + lVar3);
              *(undefined8 *)(lVar5 + 0x40) = *(undefined8 *)(lVar10 + 0x18 + lVar3);
              (**(code **)(lVar10 + 8 + lVar3))(*(undefined8 *)(lVar10 + 0x10 + lVar3));
              if (*(char *)(lVar1 + 0x14) == '\0') {
                FUN_1443d62dc();
              }
              lVar3 = *(longlong *)(lVar1 + 0x1560);
              *(undefined8 *)(lVar3 + 0x38) = 0;
              *(undefined1 **)(lVar3 + 0x40) = &DAT_14504cb43;
            }
            uVar9 = uVar9 + 1;
            lVar10 = lVar10 + 0x20;
          } while (uVar9 < uVar11);
          uVar8 = *(uint *)(param_2 + 1);
        }
      }
      if (uVar8 == 1) {
        uVar6 = *(undefined8 *)(DAT_1462bc820 + 0xa0);
        FUN_141db83c0(*(undefined8 *)(DAT_1462bc820 + 0xa8));
        FUN_141db83c0(uVar6);
      }
      if (*(char *)(lVar1 + 0x14) == '\0') {
        FUN_1443d62dc();
      }
      lVar1 = *(longlong *)(lVar1 + 0x1560);
      if (*(longlong **)(lVar1 + 0x30) != (longlong *)0x0) {
        (**(code **)(**(longlong **)(lVar1 + 0x30) + 0x30))();
      }
      *(undefined8 *)(lVar1 + 0x28) = 0;
      *(undefined8 *)(lVar1 + 0x30) = 0;
      *(undefined8 *)(lVar1 + 0x38) = 0;
    }
  }
  return;
}

  


```

### ```141c42600```

```c
name=FUN_141c42600 body=141c42600..141c42834 size=565  

void FUN_141c42600(longlong param_1,undefined8 *param_2,uint param_3)

{
  uint uVar1;
  uint uVar2;
  longlong lVar3;
  longlong *plVar4;
  longlong *plVar5;
  longlong lVar6;
  longlong *plVar7;
  longlong lVar8;
  int iVar9;
  longlong lStack_78;
  undefined4 uStack_70;
  undefined8 uStack_68;
  undefined8 uStack_60;
  undefined8 uStack_58;
  undefined8 uStack_50;
  undefined4 uStack_48;
  undefined4 uStack_44;
  undefined4 uStack_40;
  undefined4 uStack_3c;
  undefined4 uStack_38;
  undefined4 uStack_34;
  undefined4 uStack_30;
  undefined4 uStack_2c;
  
  uStack_68 = *param_2;
  uStack_60 = param_2[1];
  uStack_58 = param_2[2];
  uStack_50 = param_2[3];
  uStack_48 = *(undefined4 *)(param_2 + 4);
  uStack_44 = *(undefined4 *)((longlong)param_2 + 0x24);
  uStack_40 = *(undefined4 *)(param_2 + 5);
  uStack_3c = *(undefined4 *)((longlong)param_2 + 0x2c);
  uStack_38 = *(undefined4 *)(param_2 + 6);
  uStack_34 = *(undefined4 *)((longlong)param_2 + 0x34);
  uStack_30 = *(undefined4 *)(param_2 + 7);
  uStack_2c = *(undefined4 *)((longlong)param_2 + 0x3c);
  FUN_141c35770(uStack_48,&uStack_68);
  uVar2 = 0;
  if ((*(byte *)(DAT_1462bc5e8 + 0x1b0) & 0x80) != 0) {
    (**(code **)(*DAT_1462bc5e0 + 0xd8))(DAT_1462bc5e0,*(undefined4 *)(DAT_1462bc5e8 + 0x60));
  }
  if ((*(uint *)(DAT_1462bc5e8 + 0x1b0) & 0x400) != 0) {
    (**(code **)(*DAT_1462bc5e0 + 0xe0))(DAT_1462bc5e0,*(int *)(DAT_1462bc5e8 + 0x70) != 0);
  }
  if ((param_3 & 1) != 0) {
    plVar4 = (longlong *)(param_1 + 0xf0);
    lVar6 = 0x28;
    lVar3 = 0x28;
    plVar5 = plVar4;
    do {
      if ((longlong *)*plVar5 != (longlong *)0x0) {
        uVar1 = (**(code **)(*(longlong *)*plVar5 + 0x78))();
        uVar2 = uVar2 | uVar1;
      }
      plVar5 = plVar5 + 1;
      lVar3 = lVar3 + -1;
    } while (lVar3 != 0);
    lVar3 = 0x28;
    plVar5 = plVar4;
    do {
      if ((longlong *)*plVar5 != (longlong *)0x0) {
        uVar1 = (**(code **)(*(longlong *)*plVar5 + 0x80))();
        uVar2 = uVar2 | uVar1;
      }
      plVar5 = plVar5 + 1;
      lVar3 = lVar3 + -1;
    } while (lVar3 != 0);
    plVar5 = (longlong *)(param_1 + 0x230);
    lVar3 = 0x1a;
    lVar8 = 0x1a;
    plVar7 = plVar5;
    do {
      if ((longlong *)*plVar7 != (longlong *)0x0) {
        uVar1 = (**(code **)(*(longlong *)*plVar7 + 0x70))();
        uVar2 = uVar2 | uVar1;
      }
      plVar7 = plVar7 + 1;
      lVar8 = lVar8 + -1;
    } while (lVar8 != 0);
    do {
      if ((longlong *)*plVar4 != (longlong *)0x0) {
        uVar1 = (**(code **)(*(longlong *)*plVar4 + 0x88))();
        uVar2 = uVar2 | uVar1;
      }
      plVar4 = plVar4 + 1;
      lVar6 = lVar6 + -1;
    } while (lVar6 != 0);
    do {
      if ((longlong *)*plVar5 != (longlong *)0x0) {
        uVar1 = (**(code **)(*(longlong *)*plVar5 + 0x78))();
        uVar2 = uVar2 | uVar1;
      }
      plVar5 = plVar5 + 1;
      lVar3 = lVar3 + -1;
    } while (lVar3 != 0);
    if (((uVar2 & 1) != 0) || (*(char *)(DAT_1462bc728 + 0x180) != '\0')) {
      *(undefined1 *)(DAT_1462bc728 + 0x1f8) = 1;
    }
  }
  if ((param_3 & 2) != 0) {
    lStack_78 = *(longlong *)(DAT_1462bc5e8 + 0x40);
    iVar9 = (int)lStack_78;
    uStack_70 = *(undefined4 *)(DAT_1462bc5e8 + 0x48);
    if ((iVar9 == 0) || ((int)((ulonglong)lStack_78 >> 0x20) == 0)) {
      lStack_78 = DAT_1462bc5e0[3];
    }
    thunk_FUN_14f92e160(iVar9,&lStack_78);
  }
  return;
}

  

```

### ```141d1d0b0```

```c
name=FUN_141d1d0b0 body=141d1d0b0..141d1d42d size=894  

undefined8 * FUN_141d1d0b0(undefined8 param_1,undefined1 param_2)

{
  undefined8 uVar1;
  longlong lVar2;
  undefined8 *puVar3;
  undefined8 *puVar4;
  
  switch(param_2) {
  case 0:
    puVar4 = (undefined8 *)FUN_1443d5968(0xb8);
    FUN_141e52e50(puVar4);
    *puVar4 = &PTR_FUN_1451f4990;
    break;
  default:
    goto switchD_141d1d0eb_caseD_1;
  case 2:
    uVar1 = FUN_1443d5968(0xf8);
    puVar4 = (undefined8 *)FUN_141d2c000(uVar1);
    break;
  case 3:
    puVar4 = (undefined8 *)FUN_1443d5968(0x4d0);
    FUN_141ebaf30(puVar4);
    puVar4[0x93] = &PTR_FUN_145053578;
    *puVar4 = &PTR_FUN_1451f4ca8;
    puVar4[1] = &PTR_LAB_1451f4d88;
    puVar4[0x93] = &PTR_LAB_1451f4c78;
    puVar4[0x94] = 0;
    puVar4[0x95] = 0;
    lVar2 = FUN_1443d5968(0x40);
    *(longlong *)lVar2 = lVar2;
    *(longlong *)(lVar2 + 8) = lVar2;
    *(longlong *)(lVar2 + 0x10) = lVar2;
    *(undefined2 *)(lVar2 + 0x18) = 0x101;
    puVar4[0x94] = lVar2;
    *(undefined1 *)((longlong)puVar4 + 0x4b4) = 0;
    puVar4[0x97] = 0;
    puVar4[0x98] = 0;
    puVar4[0x99] = 0;
    DAT_1462bc610 = puVar4;
    *(undefined4 *)(puVar4 + 0x96) = 0xffffffff;
    LOCK();
    *(undefined1 *)((longlong)puVar4 + 0x4b4) = 0;
    UNLOCK();
    break;
  case 4:
    puVar4 = (undefined8 *)FUN_1443d5968(0x290);
    FUN_141e97670(puVar4);
    *puVar4 = &PTR_FUN_1451f4648;
    puVar4[1] = &PTR_LAB_1451f4e08;
    puVar4[0x51] = 0;
    puVar4[0x41] = 0;
    puVar4[0x42] = 0;
    puVar4[0x43] = 0;
    puVar4[0x44] = 0;
    puVar4[0x45] = 0;
    puVar4[0x46] = 0;
    puVar4[0x47] = 0;
    puVar4[0x48] = 0;
    puVar4[0x49] = 0;
    puVar4[0x4a] = 0;
    puVar4[0x4b] = 0;
    puVar4[0x4c] = 0;
    puVar4[0x4d] = 0;
    puVar4[0x4e] = 0;
    puVar4[0x4f] = 0;
    puVar4[0x50] = 0;
    DAT_1462bc628 = puVar4;
    puVar3 = (undefined8 *)FUN_1443d5968(0x80);
    *puVar3 = &PTR_FUN_1451f45b8;
    puVar3[1] = 0;
    puVar3[2] = 0;
    puVar3[3] = 0;
    puVar3[4] = 0;
    puVar3[5] = 0;
    puVar3[6] = 0;
    puVar3[7] = 0;
    puVar3[8] = 0;
    puVar3[9] = 0;
    puVar3[10] = 0;
    puVar3[0xb] = 0;
    puVar3[0xc] = 0;
    puVar3[0xd] = 0;
    puVar3[0xe] = 0;
    puVar3[0xf] = 0;
    puVar4[0x40] = puVar3;
    puVar4[0x51] = 0;
    puVar4[0x41] = 0;
    puVar4[0x42] = 0;
    puVar4[0x43] = 0;
    puVar4[0x44] = 0;
    puVar4[0x45] = 0;
    puVar4[0x46] = 0;
    puVar4[0x47] = 0;
    puVar4[0x48] = 0;
    puVar4[0x49] = 0;
    puVar4[0x4a] = 0;
    puVar4[0x4b] = 0;
    puVar4[0x4c] = 0;
    puVar4[0x4d] = 0;
    puVar4[0x4e] = 0;
    puVar4[0x4f] = 0;
    puVar4[0x50] = 0;
    break;
  case 5:
    puVar4 = (undefined8 *)FUN_1443d5968(0xc0);
    FUN_141e7a360(puVar4);
    *puVar4 = &PTR_FUN_1451f4730;
    puVar4[1] = &PTR_LAB_1451f45c8;
    puVar4[0x12] = 0;
    puVar4[0x13] = 0;
    puVar4[0x14] = 0;
    puVar4[0x15] = 0;
    puVar4[0x16] = 0;
    puVar4[0x17] = 0;
    puVar3 = (undefined8 *)FUN_1443d5968(0x20);
    *puVar3 = 0;
    puVar3[1] = 0;
    puVar3[2] = 0;
    puVar3[3] = 0;
    *puVar3 = &PTR_FUN_1451f1f78;
    puVar3[1] = 0;
    puVar3[2] = 0;
    puVar3[3] = 0;
    puVar4[0x11] = puVar3;
    break;
  case 6:
    puVar4 = (undefined8 *)FUN_1443d5968(0x360);
    FUN_141e663e0(puVar4);
    *puVar4 = &PTR_FUN_1451f48e8;
    puVar4[1] = &PTR_FUN_1451f4810;
    DAT_1462bc620 = puVar4;
    break;
  case 0x26:
    puVar4 = (undefined8 *)FUN_1443d5968(0x188);
    FUN_141e75b40(puVar4);
    *puVar4 = &PTR_FUN_1451f4830;
    FUN_141d6dce0(puVar4 + 0x2a);
  }
  if (puVar4 == (undefined8 *)0x0) {
switchD_141d1d0eb_caseD_1:
    puVar4 = (undefined8 *)FUN_141c3dd70(param_1,param_2);
  }
  return puVar4;
}

  


```

### ```141c376e0```

```c
name=FUN_141c376e0 body=141c376e0..141c37a67 size=904  
STR: CTempAllocatorInternal  

undefined8 * FUN_141c376e0(undefined8 *param_1)

{
  longlong *plVar1;
  longlong lVar2;
  undefined8 uVar3;
  
  *param_1 = &PTR_FUN_145053578;
  *param_1 = &PTR_FUN_1451f18c0;
  FUN_1400dce70(param_1 + 1);
  param_1[99] = 0;
  param_1[100] = 0;
  param_1[0x65] = 0;
  param_1[0x66] = 0;
  param_1[0x67] = 0;
  param_1[0x68] = 0;
  param_1[0x69] = 0;
  param_1[0x6a] = 0;
  param_1[0x6b] = 0;
  param_1[0x6c] = 0;
  param_1[0x6d] = 0;
  param_1[0x6e] = 0;
  param_1[0x75] = 0;
  param_1[0x76] = 7;
  *(undefined2 *)(param_1 + 0x73) = 0;
  DAT_1462d7748 = param_1;
  param_1[0x1d] = 0;
  *(byte *)(param_1 + 0x60) = *(byte *)(param_1 + 0x60) & 0xfe;
  *(undefined8 *)((longlong)param_1 + 0x304) = 0;
  param_1[0x62] = 0;
  param_1[0x71] = 0;
  *(undefined1 *)(param_1 + 0x72) = 0;
  param_1[0x77] = 0;
  param_1[0x78] = 0;
  param_1[0x79] = 0;
  param_1[0x7a] = 0;
  param_1[0x7b] = 0;
  param_1[0x7c] = 0;
  param_1[0x7d] = 0;
  param_1[0x7e] = 0;
  *(undefined4 *)(param_1 + 0x7f) = 0xffffffff;
  param_1[0x80] = 0;
  *(undefined1 *)(param_1 + 0x81) = 0;
  param_1[0x1e] = 0;
  param_1[0x1f] = 0;
  param_1[0x20] = 0;
  param_1[0x21] = 0;
  param_1[0x22] = 0;
  param_1[0x23] = 0;
  param_1[0x24] = 0;
  param_1[0x25] = 0;
  param_1[0x26] = 0;
  param_1[0x27] = 0;
  param_1[0x28] = 0;
  param_1[0x29] = 0;
  param_1[0x2a] = 0;
  param_1[0x2b] = 0;
  param_1[0x2c] = 0;
  param_1[0x2d] = 0;
  param_1[0x2e] = 0;
  param_1[0x2f] = 0;
  param_1[0x30] = 0;
  param_1[0x31] = 0;
  param_1[0x32] = 0;
  param_1[0x33] = 0;
  param_1[0x34] = 0;
  param_1[0x35] = 0;
  param_1[0x36] = 0;
  param_1[0x37] = 0;
  param_1[0x38] = 0;
  param_1[0x39] = 0;
  param_1[0x3a] = 0;
  param_1[0x3b] = 0;
  param_1[0x3c] = 0;
  param_1[0x3d] = 0;
  param_1[0x3e] = 0;
  param_1[0x3f] = 0;
  param_1[0x40] = 0;
  param_1[0x41] = 0;
  param_1[0x42] = 0;
  param_1[0x43] = 0;
  param_1[0x44] = 0;
  param_1[0x45] = 0;
  param_1[0x46] = 0;
  param_1[0x47] = 0;
  param_1[0x48] = 0;
  param_1[0x49] = 0;
  param_1[0x4a] = 0;
  param_1[0x4b] = 0;
  param_1[0x4c] = 0;
  param_1[0x4d] = 0;
  param_1[0x4e] = 0;
  param_1[0x4f] = 0;
  param_1[0x50] = 0;
  param_1[0x51] = 0;
  param_1[0x52] = 0;
  param_1[0x53] = 0;
  param_1[0x54] = 0;
  param_1[0x55] = 0;
  param_1[0x56] = 0;
  param_1[0x57] = 0;
  param_1[0x58] = 0;
  param_1[0x59] = 0;
  param_1[0x5a] = 0;
  param_1[0x5b] = 0;
  param_1[0x5c] = 0;
  param_1[0x5d] = 0;
  param_1[0x5e] = 0;
  param_1[0x5f] = 0;
  param_1[0x6f] = 0xffffffffffffffff;
  param_1[0x70] = 0xffffffffffffffff;
  plVar1 = (longlong *)FUN_1443d5968(0x58);
  lVar2 = FUN_1443d5968(0x30);
  (*DAT_144ec95c0)(lVar2);
  uVar3 = thunk_FUN_1443d5968(0x17);
  *(undefined8 *)(lVar2 + 0x28) = uVar3;
  FUN_1443f16a0(uVar3,0x17,"CTempAllocatorInternal");
  *plVar1 = lVar2;
  plVar1[1] = 0;
  plVar1[2] = 0;
  plVar1[3] = 0;
  plVar1[4] = 0;
  plVar1[5] = 0;
  plVar1[6] = 0;
  plVar1[7] = 0;
  plVar1[8] = 0;
  plVar1[9] = 0;
  plVar1[10] = 0;
  DAT_1462d7738 = plVar1;
  return param_1;
}

  


```

### ```141c37ab0```

```c
name=FUN_141c37ab0 body=141c37ab0..141c37c21 size=370  

void FUN_141c37ab0(undefined8 *param_1)

{
  undefined8 *puVar1;
  longlong *plVar2;
  longlong lVar3;
  undefined8 *puVar4;
  
  *param_1 = &PTR_FUN_1451f18c0;
  plVar2 = DAT_1462d7738;
  if (DAT_1462d7738 != (longlong *)0x0) {
    puVar4 = (undefined8 *)DAT_1462d7738[1];
    puVar1 = (undefined8 *)DAT_1462d7738[2];
    if (puVar4 != puVar1) {
      do {
        FUN_1443e9800(*puVar4);
        puVar4 = puVar4 + 1;
      } while (puVar4 != puVar1);
      puVar4 = (undefined8 *)plVar2[1];
    }
    plVar2[2] = (longlong)puVar4;
    puVar4 = (undefined8 *)plVar2[5];
    puVar1 = (undefined8 *)plVar2[6];
    if (puVar4 != puVar1) {
      do {
        FUN_1443e9800(*puVar4);
        puVar4 = puVar4 + 1;
      } while (puVar4 != puVar1);
      puVar4 = (undefined8 *)plVar2[5];
    }
    plVar2[6] = (longlong)puVar4;
    FUN_140082590(plVar2 + 8);
    FUN_140082590(plVar2 + 5);
    FUN_140082590(plVar2 + 1);
    if (*plVar2 != 0) {
      (*DAT_144ec95c8)();
      lVar3 = *plVar2;
      if (*(longlong *)(lVar3 + 0x28) != 0) {
        thunk_FUN_1443e9800(*(longlong *)(lVar3 + 0x28));
        *(undefined8 *)(*plVar2 + 0x28) = 0;
        lVar3 = *plVar2;
      }
      thunk_FUN_1443e9800(lVar3,0x30);
      *plVar2 = 0;
    }
    thunk_FUN_1443e9800(plVar2,0x58);
    DAT_1462d7738 = (longlong *)0x0;
  }
  DAT_1462d7748 = 0;
  FUN_14004ee50();
  FUN_140094e00(param_1 + 0x6c);
  FUN_140082590(param_1 + 0x69);
  FUN_140082590(param_1 + 0x66);
  FUN_140082590(param_1 + 99);
  FUN_1400e27a0(param_1 + 1);
  *param_1 = &PTR_FUN_145053578;
  return;
}

  


```

### ```141c38930```

```c
name=FUN_141c38930 body=141c38930..141c389ac size=125  

void FUN_141c38930(longlong param_1,int param_2,int param_3,undefined8 param_4,int param_5)

{
  longlong lVar1;
  longlong lVar2;
  longlong *plVar3;
  longlong alStackX_8 [4];
  
  lVar1 = *(longlong *)(*(longlong *)(param_1 + 0x348) + (longlong)param_2 * 8);
  if ((((lVar1 != 0) && (lVar2 = *(longlong *)(*(longlong *)(param_1 + 0x348) + 0x90), lVar2 != 0))
      && (lVar1 = *(longlong *)(lVar1 + 0x18 + (longlong)param_3 * 8), lVar1 != 0)) &&
     (alStackX_8[0] = *(longlong *)(lVar2 + 0x18 + (longlong)param_5 * 8), alStackX_8[0] != 0)) {
    plVar3 = *(longlong **)(lVar1 + 400);
    if (plVar3 != *(longlong **)(lVar1 + 0x198)) {
      *plVar3 = alStackX_8[0];
      *(longlong *)(lVar1 + 400) = *(longlong *)(lVar1 + 400) + 8;
      return;
    }
    FUN_1400831e0(lVar1 + 0x188,plVar3,alStackX_8);
  }
  return;
}

  


```

### ```141c39500```

```c
name=FUN_141c39500 body=141c39500..141c3952c size=45  

void FUN_141c39500(undefined8 param_1)

{
  FUN_141de4c10(param_1,3,7);
  FUN_141de4c10(param_1,4,8);
  return;
}

  


```

### ```141c39550```

```c
name=FUN_141c39550 body=141c39550..141c39587 size=56  

void FUN_141c39550(undefined8 param_1)

{
  FUN_141de4c10(param_1,2,2);
  FUN_141de4c10(param_1,0,0);
  FUN_141de4c10(param_1,1,1);
  return;
}

  

```


