# RD3D vtables — authoritative list (CRenderEngine, CEngineSettings, renderers, managers)

Game: 1800        Topic: reference
Status: current
Last verified: 2026-11-02 (doc)
Supersedes: -        Superseded by: -

Date: 2026-11-02
Binary: `Anno1800.exe` (AnnoEngine / project "Anno7"), image base `0x140000000`
Project: `ghproj/Anno1800`, program `Anno1800.exe` (272,473 functions)

## How these tables were produced

`Vtables.java <addr>...` reads 8-byte slots from the loaded image and prints
`slot, target, function name`. A slot whose value does **not** point into an executable
memory block is flagged `DATA/COL` and ends the table: MSVC x64 emits the RTTI
Complete Object Locator pointer immediately **before** each vtable, so the first
non-code pointer after a run of code pointers is the *next* class's COL.

Two shared stubs appear as slot values and must not be mistaken for real methods:

| stub | meaning in this binary |
|---|---|
| `0x14004ee00` `_guard_check_icall` | CFG check thunk; the linker filled slots that the compiler emitted as no-op / pure-virtual placeholders with it. |
| `0x14006b010` | shared trivial stub (empty virtual body, `ret`). |
| `0x140068c00` `AK::WriteBytesCount::Bytes` | shared trivial stub (Wwise class whose empty virtual folded onto the same code). |

Slot boundaries were additionally cross-checked against the code that *uses* the
slots (`Create` calls `+0x28/+0x30/+0x38/+0x40`; `BeginFrame` calls `+0x48`/`+0x38`;
`EssentialsLoaded` calls `+0x28`/`+0x20`; the pass dispatcher calls `+0x08`/`+0x18`;
`DefineRenderPassIO` calls `+0x80` on the manager).

## CRITICAL CORRECTION: `0x1451f1968` is **not** `CRenderEngine`

The previously recorded anchor "CRenderEngine vtable = `0x1451f1968`" is wrong. Evidence:

1. `CRenderEngine::Create` (`0x141c3f7b0`) allocates **0x1b8 bytes**, calls
   `FUN_141c34cd0` on it, and stores the result in `DAT_1462bc5e8`:
   ```c
   uStackX_8 = FUN_1443d5968(0x1b8);
   lVar8 = FUN_141c34cd0(uStackX_8);          // ctor that writes vtable 0x1451f1968
   ...
   pwVar14 = L"data/config/engine/enginesettings/default.xml";
   FUN_141c35170(uVar19,&uStack_48);          // loads that XML into the 0x1b8 object
   ```
2. The constructor `0x141c34cd0` writes the literal **`"CEngineSettings"`** into the
   object (`FUN_14004f460(puVar1,"CEngineSettings",0xf)`), i.e. it is a named settings
   object, and the last field it touches is `+0x1b4`, exactly inside a 0x1b8 allocation.
3. `FUN_141c352e0` (vtable slot 6) parses `"EngineSettings"`, `"ViewDistance"` and
   `"QualityLevel%d"` and writes the quality block `+0x4c .. +0x7c` of that object.
4. The real engine object is **0x410 bytes** and is built by `FUN_141c376e0`
   (`*param_1 = &PTR_FUN_1451f18c0`, then 40+26+vector members), and the factory
   `FUN_141c43a10` immediately overwrites the vptr with `0x1451f5638` (device type 0)
   or `0x1451f3fb8` (device type 1) before calling `CRenderEngine::Create`.
   `CRenderEngine::Create` then drives that object through `*param_1 + 0x28/0x30/0x38/0x40`,
   which are exactly slots 5/6/7/8 of those two vtables.

So:

| object | size | vtable | ctor | singleton |
|---|---:|---|---|---|
| `rd3d::CRenderEngine` (backend variant 0) | 0x410 | **0x1451f5638** | `0x141c376e0` (+ `0x141d1d020` sets vptr) | `DAT_1462d7748` |
| `rd3d::CRenderEngine` (backend variant 1) | 0x410 | **0x1451f3fb8** | `0x141c376e0` (+ `0x141d376e0` sets vptr) | `DAT_1462d7748` |
| `rd3d::CEngineSettings` | 0x1b8 | **0x1451f1968** | `0x141c34cd0` | `DAT_1462bc5e8` |

Backend mapping caveat: `FUN_141c43a10` picks the vtable from `*param_3` (0 or 1), which is
the engine config `DeviceType` forwarded to the device factory. Variant 0 builds a
**0x300-byte** device object (`0x141d1d070` → `0x141d1fa40`, base vtable `0x1451f5210`);
variant 1 builds a **0x330-byte** device object (`0x141d37730`, base vtable `0x1451f3b70`,
stored to `0x1462bc600`). The shipped `engine.ini` says `"DeviceType": "DX12"` and the
runtime log shows `rd3d::CDevice3D12::CreateDevice`, so variant 0 is the DX12 path —
but no logged string distinguishes the two vtables directly (see NOT FOUND in
`RD3D-RENDER-MAP.md`).

## CRenderEngine slot semantics

Both backend vtables have the same 10-slot layout; only the backend-specific
implementations differ (variant 0 implementations live at `0x141d1d0xx`, variant 1 at
`0x141d37xxx`).

| slot | offset | meaning | evidence |
|---:|---:|---|---|
| 0 | 0x00 | scalar deleting destructor | `FUN_141d1d020` sets `*this = 0x1451f5638`, calls `FUN_141c40500` (release) + `FUN_141c37ab0` (dtor body), frees 0x410 |
| 1 | 0x08 | placeholder (CFG thunk) | — |
| 2 | 0x10 | `ExecutePassList(passObject)` | `FUN_141c42170` walks the pass's 0x20-byte render records and invokes each callback |
| 3 | 0x18 | placeholder | — |
| 4 | 0x20 | trivial stub | shared `AK::WriteBytesCount::Bytes` code |
| 5 | 0x28 | `CreateDevice()` / device init | `CRenderEngine::Create` calls it right after the settings load; `0x141d1d070` allocates 0x300 and ctor `0x141d1fa40` |
| 6 | 0x30 | `CreateRenderer(id)` (26 renderers) | thunk `0x141d1d0a0` → `0x141c3e920` |
| 7 | 0x38 | `CreateManager(id)` (40 managers) | `0x141d1d0b0` switch, default → `0x141c3dd70` |
| 8 | 0x40 | `CreateSession()` | `0x141d1d480` allocates 0x48, vtable `0x1451f40b0` |
| 9 | 0x48 | `CreateAuxObject()` | `0x141d1d4d0` allocates 8 bytes, vtable `0x1451f4c50` |

## CEngineSettings slot semantics (`0x1451f1968`, 15 slots)

| slot | offset | target | meaning | evidence |
|---:|---:|---|---|---|
| 0 | 0x00 | `0x141c35110` | scalar deleting destructor | clears `DAT_1462bc5e8`, frees 0x1b8 |
| 1 | 0x08 | `0x141fbef30` | deleting-dtor thunk | — |
| 2,4,5 | 0x10,0x20,0x28 | `_guard_check_icall` | placeholders | — |
| 3 | 0x18 | `0x14006b010` | trivial stub | — |
| 6 | 0x30 | `0x141c35560` | `LoadFromXML(document)` → parses `<EngineSettings>` via `0x141c352e0` | reads `param_2+0x38/0x41` (XML doc), calls `FUN_141c352e0` |
| 7,8,9 | 0x38..0x48 | `_guard_check_icall` | placeholders | — |
| 10 | 0x50 | `0x141fbefc0` | trivial helper | — |
| 11 | 0x58 | `0x141c356d0` | `Apply(device)` — applies settings to the device, calls `0x141c42600` | calls vtable+0x30 then `FUN_141c42600(DAT_1462d7748, this+8, -3)` |
| 12,14 | 0x60,0x70 | `AK::WriteBytesCount::Reserve` | trivial stubs | — |
| 13 | 0x68 | `_guard_check_icall` | placeholder | — |

## Generated slot tables

The tables below are machine-generated from the Ghidra dumps (`slot | byte offset |
target | Ghidra name`). "inferred name" is only filled where the function's own body
proves the role (see `RD3D-RENDER-MAP.md` for the per-function evidence); the raw
`FUN_xxxxxxxx` name is shown otherwise.

### 0x1451f5638 - CRenderEngine (DX12 backend vtable)

Slots: **10** (index 0..9, byte offsets 0x00..0x48)

| slot | offset | target | inferred name |
|---:|---:|---|---|
| 0 | 0x0 | 0x141d1d020 | FUN_141d1d020 |
| 1 | 0x8 | 0x14004ee00 | _guard_check_icall |
| 2 | 0x10 | 0x141c42170 | FUN_141c42170 |
| 3 | 0x18 | 0x14004ee00 | _guard_check_icall |
| 4 | 0x20 | 0x140068c00 | ?Bytes@WriteBytesCount@AK@@UEBAPEAEXZ |
| 5 | 0x28 | 0x141d1d070 | FUN_141d1d070 |
| 6 | 0x30 | 0x141d1d0a0 | ? |
| 7 | 0x38 | 0x141d1d0b0 | FUN_141d1d0b0 |
| 8 | 0x40 | 0x141d1d480 | FUN_141d1d480 |
| 9 | 0x48 | 0x141d1d4d0 | FUN_141d1d4d0 |

### 0x1451f3fb8 - CRenderEngine (DX11 backend vtable)

Slots: **10** (index 0..9, byte offsets 0x00..0x48)

| slot | offset | target | inferred name |
|---:|---:|---|---|
| 0 | 0x0 | 0x141d376e0 | FUN_141d376e0 |
| 1 | 0x8 | 0x14004ee00 | _guard_check_icall |
| 2 | 0x10 | 0x141c42170 | FUN_141c42170 |
| 3 | 0x18 | 0x14004ee00 | _guard_check_icall |
| 4 | 0x20 | 0x140068c00 | ?Bytes@WriteBytesCount@AK@@UEBAPEAEXZ |
| 5 | 0x28 | 0x141d37730 | FUN_141d37730 |
| 6 | 0x30 | 0x141d1d0a0 | ? |
| 7 | 0x38 | 0x141d378e0 | FUN_141d378e0 |
| 8 | 0x40 | 0x141d37e10 | FUN_141d37e10 |
| 9 | 0x48 | 0x141d37ed0 | FUN_141d37ed0 |

### 0x1451f1968 - CEngineSettings

Slots: **15** (index 0..14, byte offsets 0x00..0x70)

| slot | offset | target | inferred name |
|---:|---:|---|---|
| 0 | 0x0 | 0x141c35110 | FUN_141c35110 |
| 1 | 0x8 | 0x141fbef30 | ? |
| 2 | 0x10 | 0x14004ee00 | _guard_check_icall |
| 3 | 0x18 | 0x14006b010 | FUN_14006b010 |
| 4 | 0x20 | 0x14004ee00 | _guard_check_icall |
| 5 | 0x28 | 0x14004ee00 | _guard_check_icall |
| 6 | 0x30 | 0x141c35560 | FUN_141c35560 |
| 7 | 0x38 | 0x14004ee00 | _guard_check_icall |
| 8 | 0x40 | 0x14004ee00 | _guard_check_icall |
| 9 | 0x48 | 0x14004ee00 | _guard_check_icall |
| 10 | 0x50 | 0x141fbefc0 | FUN_141fbefc0 |
| 11 | 0x58 | 0x141c356d0 | FUN_141c356d0 |
| 12 | 0x60 | 0x1400783c0 | ?Reserve@WriteBytesCount@AK@@UEAA_NJ@Z |
| 13 | 0x68 | 0x14004ee00 | _guard_check_icall |
| 14 | 0x70 | 0x1400783c0 | ?Reserve@WriteBytesCount@AK@@UEAA_NJ@Z |

### 0x1451fb550 - pass-renderer for pass id 0 (created by CRenderEngine::Create)

Slots: **9** (index 0..8, byte offsets 0x00..0x40)

| slot | offset | target | inferred name |
|---:|---:|---|---|
| 0 | 0x0 | 0x141dabbd0 | FUN_141dabbd0 |
| 1 | 0x8 | 0x141dab710 | FUN_141dab710 |
| 2 | 0x10 | 0x141dab5a0 | FUN_141dab5a0 |
| 3 | 0x18 | 0x141dabc40 | ? |
| 4 | 0x20 | 0x14004ee00 | _guard_check_icall |
| 5 | 0x28 | 0x141dab7f0 | FUN_141dab7f0 |
| 6 | 0x30 | 0x141dab810 | FUN_141dab810 |
| 7 | 0x38 | 0x141dad040 | FUN_141dad040 |
| 8 | 0x40 | 0x140068c00 | ?Bytes@WriteBytesCount@AK@@UEBAPEAEXZ |

### 0x1451fbff8 - rd3d::CRendererBase (primary base vtable of all 26 renderers)

Slots: **20** (index 0..19, byte offsets 0x00..0x98)

| slot | offset | target | inferred name |
|---:|---:|---|---|
| 0 | 0x0 | 0x141da19b0 | FUN_141da19b0 |
| 1 | 0x8 | 0x14006b010 | FUN_14006b010 |
| 2 | 0x10 | 0x14006b010 | FUN_14006b010 |
| 3 | 0x18 | 0x141d84700 | ? |
| 4 | 0x20 | 0x14006b010 | FUN_14006b010 |
| 5 | 0x28 | 0x14004ee00 | _guard_check_icall |
| 6 | 0x30 | 0x14004ee00 | _guard_check_icall |
| 7 | 0x38 | 0x14004ee00 | _guard_check_icall |
| 8 | 0x40 | 0x14004ee00 | _guard_check_icall |
| 9 | 0x48 | 0x14004ee00 | _guard_check_icall |
| 10 | 0x50 | 0x14004ee00 | _guard_check_icall |
| 11 | 0x58 | 0x141da1a20 | FUN_141da1a20 |
| 12 | 0x60 | 0x141d89c30 | FUN_141d89c30 |
| 13 | 0x68 | 0x141d8cea0 | FUN_141d8cea0 |
| 14 | 0x70 | 0x140068c00 | ?Bytes@WriteBytesCount@AK@@UEBAPEAEXZ |
| 15 | 0x78 | 0x140068c00 | ?Bytes@WriteBytesCount@AK@@UEBAPEAEXZ |
| 16 | 0x80 | 0x141da1a60 | FUN_141da1a60 |
| 17 | 0x88 | 0x141da1ac0 | FUN_141da1ac0 |
| 18 | 0x90 | 0x1443d7da0 | FUN_1443d7da0 |
| 19 | 0x98 | 0x1443d7da0 | FUN_1443d7da0 |

### 0x1451fd280 - rd3d::CRendererBase sub-object vtable (secondary)

Slots: **3** (index 0..2, byte offsets 0x00..0x10)

| slot | offset | target | inferred name |
|---:|---:|---|---|
| 0 | 0x0 | 0x1443d7da0 | FUN_1443d7da0 |
| 1 | 0x8 | 0x1443d7da0 | FUN_1443d7da0 |
| 2 | 0x10 | 0x140068c00 | ?Bytes@WriteBytesCount@AK@@UEBAPEAEXZ |

### 0x1451fcbe0 - renderer[0x00] - CMiscRenderer

Slots: **21** (index 0..20, byte offsets 0x00..0xa0)

| slot | offset | target | inferred name |
|---:|---:|---|---|
| 0 | 0x0 | 0x141d93670 | FUN_141d93670 |
| 1 | 0x8 | 0x141d8bda0 | ? |
| 2 | 0x10 | 0x141d93740 | FUN_141d93740 |
| 3 | 0x18 | 0x141d93c90 | FUN_141d93c90 |
| 4 | 0x20 | 0x141d93f50 | ? |
| 5 | 0x28 | 0x14004ee00 | _guard_check_icall |
| 6 | 0x30 | 0x14004ee00 | _guard_check_icall |
| 7 | 0x38 | 0x14004ee00 | _guard_check_icall |
| 8 | 0x40 | 0x141d94110 | FUN_141d94110 |
| 9 | 0x48 | 0x14004ee00 | _guard_check_icall |
| 10 | 0x50 | 0x141d94490 | FUN_141d94490 |
| 11 | 0x58 | 0x141d944d0 | FUN_141d944d0 |
| 12 | 0x60 | 0x141d946b0 | FUN_141d946b0 |
| 13 | 0x68 | 0x141d93f90 | FUN_141d93f90 |
| 14 | 0x70 | 0x140068c00 | ?Bytes@WriteBytesCount@AK@@UEBAPEAEXZ |
| 15 | 0x78 | 0x140068c00 | ?Bytes@WriteBytesCount@AK@@UEBAPEAEXZ |
| 16 | 0x80 | 0x141da1a60 | FUN_141da1a60 |
| 17 | 0x88 | 0x141da1ac0 | FUN_141da1ac0 |
| 18 | 0x90 | 0x141d947b0 | FUN_141d947b0 |
| 19 | 0x98 | 0x141d84760 | FUN_141d84760 |
| 20 | 0xa0 | 0x141d948f0 | ? |

### 0x1451fc358 - renderer[0x01] - terrain renderer (bound to "Terrain (Z Pre-Pass)"/"Terrain Shadow"/"Terrain Reflection")

Slots: **20** (index 0..19, byte offsets 0x00..0x98)

| slot | offset | target | inferred name |
|---:|---:|---|---|
| 0 | 0x0 | 0x141da4e50 | FUN_141da4e50 |
| 1 | 0x8 | 0x141da4c90 | ? |
| 2 | 0x10 | 0x141da4f80 | FUN_141da4f80 |
| 3 | 0x18 | 0x141da5010 | ? |
| 4 | 0x20 | 0x14006b010 | FUN_14006b010 |
| 5 | 0x28 | 0x14004ee00 | _guard_check_icall |
| 6 | 0x30 | 0x14004ee00 | _guard_check_icall |
| 7 | 0x38 | 0x14004ee00 | _guard_check_icall |
| 8 | 0x40 | 0x14004ee00 | _guard_check_icall |
| 9 | 0x48 | 0x141da5590 | FUN_141da5590 |
| 10 | 0x50 | 0x14004ee00 | _guard_check_icall |
| 11 | 0x58 | 0x141da1a20 | FUN_141da1a20 |
| 12 | 0x60 | 0x141d89c30 | FUN_141d89c30 |
| 13 | 0x68 | 0x141da5210 | FUN_141da5210 |
| 14 | 0x70 | 0x140068c00 | ?Bytes@WriteBytesCount@AK@@UEBAPEAEXZ |
| 15 | 0x78 | 0x141da5770 | FUN_141da5770 |
| 16 | 0x80 | 0x141da1a60 | FUN_141da1a60 |
| 17 | 0x88 | 0x141da1ac0 | FUN_141da1ac0 |
| 18 | 0x90 | 0x141da6340 | FUN_141da6340 |
| 19 | 0x98 | 0x141d84760 | FUN_141d84760 |

### 0x1451fc0f0 - renderer[0x02] - model renderer

Slots: **21** (index 0..20, byte offsets 0x00..0xa0)

| slot | offset | target | inferred name |
|---:|---:|---|---|
| 0 | 0x0 | 0x141da04c0 | FUN_141da04c0 |
| 1 | 0x8 | 0x141d82980 | ? |
| 2 | 0x10 | 0x141da0540 | FUN_141da0540 |
| 3 | 0x18 | 0x141da0750 | FUN_141da0750 |
| 4 | 0x20 | 0x141da08d0 | ? |
| 5 | 0x28 | 0x14004ee00 | _guard_check_icall |
| 6 | 0x30 | 0x14004ee00 | _guard_check_icall |
| 7 | 0x38 | 0x14004ee00 | _guard_check_icall |
| 8 | 0x40 | 0x141da0910 | FUN_141da0910 |
| 9 | 0x48 | 0x14004ee00 | _guard_check_icall |
| 10 | 0x50 | 0x141da0ad0 | FUN_141da0ad0 |
| 11 | 0x58 | 0x141e083f0 | ? |
| 12 | 0x60 | 0x141d89c30 | FUN_141d89c30 |
| 13 | 0x68 | 0x141da0b10 | FUN_141da0b10 |
| 14 | 0x70 | 0x140068c00 | ?Bytes@WriteBytesCount@AK@@UEBAPEAEXZ |
| 15 | 0x78 | 0x141da0c80 | FUN_141da0c80 |
| 16 | 0x80 | 0x141da1a60 | FUN_141da1a60 |
| 17 | 0x88 | 0x141da1ac0 | FUN_141da1ac0 |
| 18 | 0x90 | 0x141da0cb0 | FUN_141da0cb0 |
| 19 | 0x98 | 0x141d84760 | FUN_141d84760 |
| 20 | 0xa0 | 0x14020bc40 | FUN_14020bc40 |

### 0x1451fc400 - renderer[0x03] - street renderer

Slots: **20** (index 0..19, byte offsets 0x00..0x98)

| slot | offset | target | inferred name |
|---:|---:|---|---|
| 0 | 0x0 | 0x141da4350 | FUN_141da4350 |
| 1 | 0x8 | 0x141da4230 | ? |
| 2 | 0x10 | 0x141da43d0 | FUN_141da43d0 |
| 3 | 0x18 | 0x141da4440 | FUN_141da4440 |
| 4 | 0x20 | 0x14006b010 | FUN_14006b010 |
| 5 | 0x28 | 0x14004ee00 | _guard_check_icall |
| 6 | 0x30 | 0x14004ee00 | _guard_check_icall |
| 7 | 0x38 | 0x14004ee00 | _guard_check_icall |
| 8 | 0x40 | 0x14004ee00 | _guard_check_icall |
| 9 | 0x48 | 0x14004ee00 | _guard_check_icall |
| 10 | 0x50 | 0x14004ee00 | _guard_check_icall |
| 11 | 0x58 | 0x141da1a20 | FUN_141da1a20 |
| 12 | 0x60 | 0x141da44c0 | FUN_141da44c0 |
| 13 | 0x68 | 0x141da49a0 | FUN_141da49a0 |
| 14 | 0x70 | 0x140068c00 | ?Bytes@WriteBytesCount@AK@@UEBAPEAEXZ |
| 15 | 0x78 | 0x140068c00 | ?Bytes@WriteBytesCount@AK@@UEBAPEAEXZ |
| 16 | 0x80 | 0x141da1a60 | FUN_141da1a60 |
| 17 | 0x88 | 0x141da1ac0 | FUN_141da1ac0 |
| 18 | 0x90 | 0x141da49f0 | FUN_141da49f0 |
| 19 | 0x98 | 0x141d84760 | FUN_141d84760 |

### 0x1451fcc90 - renderer[0x04] - decal renderer

Slots: **21** (index 0..20, byte offsets 0x00..0xa0)

| slot | offset | target | inferred name |
|---:|---:|---|---|
| 0 | 0x0 | 0x141d89990 | FUN_141d89990 |
| 1 | 0x8 | 0x141d89970 | ? |
| 2 | 0x10 | 0x141d89a10 | FUN_141d89a10 |
| 3 | 0x18 | 0x141d89ad0 | FUN_141d89ad0 |
| 4 | 0x20 | 0x14006b010 | FUN_14006b010 |
| 5 | 0x28 | 0x14004ee00 | _guard_check_icall |
| 6 | 0x30 | 0x14004ee00 | _guard_check_icall |
| 7 | 0x38 | 0x14004ee00 | _guard_check_icall |
| 8 | 0x40 | 0x141d89b60 | FUN_141d89b60 |
| 9 | 0x48 | 0x14004ee00 | _guard_check_icall |
| 10 | 0x50 | 0x14004ee00 | _guard_check_icall |
| 11 | 0x58 | 0x141e083f0 | ? |
| 12 | 0x60 | 0x141d89c30 | FUN_141d89c30 |
| 13 | 0x68 | 0x141d89c70 | FUN_141d89c70 |
| 14 | 0x70 | 0x140068c00 | ?Bytes@WriteBytesCount@AK@@UEBAPEAEXZ |
| 15 | 0x78 | 0x140068c00 | ?Bytes@WriteBytesCount@AK@@UEBAPEAEXZ |
| 16 | 0x80 | 0x141da1a60 | FUN_141da1a60 |
| 17 | 0x88 | 0x141da1ac0 | FUN_141da1ac0 |
| 18 | 0x90 | 0x141d89dc0 | FUN_141d89dc0 |
| 19 | 0x98 | 0x141d84760 | FUN_141d84760 |
| 20 | 0xa0 | 0x14020bc40 | FUN_14020bc40 |

### 0x1451fd108 - renderer[0x05] - cloth-shadow/reflection renderer

Slots: **21** (index 0..20, byte offsets 0x00..0xa0)

| slot | offset | target | inferred name |
|---:|---:|---|---|
| 0 | 0x0 | 0x141d86020 | FUN_141d86020 |
| 1 | 0x8 | 0x141d86000 | ? |
| 2 | 0x10 | 0x141d860b0 | FUN_141d860b0 |
| 3 | 0x18 | 0x141d861b0 | FUN_141d861b0 |
| 4 | 0x20 | 0x14006b010 | FUN_14006b010 |
| 5 | 0x28 | 0x14004ee00 | _guard_check_icall |
| 6 | 0x30 | 0x14004ee00 | _guard_check_icall |
| 7 | 0x38 | 0x14004ee00 | _guard_check_icall |
| 8 | 0x40 | 0x141d863b0 | FUN_141d863b0 |
| 9 | 0x48 | 0x141d866a0 | ? |
| 10 | 0x50 | 0x141d866b0 | ? |
| 11 | 0x58 | 0x141e083f0 | ? |
| 12 | 0x60 | 0x141d89c30 | FUN_141d89c30 |
| 13 | 0x68 | 0x141d86290 | FUN_141d86290 |
| 14 | 0x70 | 0x140068c00 | ?Bytes@WriteBytesCount@AK@@UEBAPEAEXZ |
| 15 | 0x78 | 0x140068c00 | ?Bytes@WriteBytesCount@AK@@UEBAPEAEXZ |
| 16 | 0x80 | 0x141da1a60 | FUN_141da1a60 |
| 17 | 0x88 | 0x141da1ac0 | FUN_141da1ac0 |
| 18 | 0x90 | 0x141d866c0 | FUN_141d866c0 |
| 19 | 0x98 | 0x141d84760 | FUN_141d84760 |
| 20 | 0xa0 | 0x14020bc40 | FUN_14020bc40 |

### 0x1451fd2a0 - renderer[0x06]

Slots: **20** (index 0..19, byte offsets 0x00..0x98)

| slot | offset | target | inferred name |
|---:|---:|---|---|
| 0 | 0x0 | 0x141d846a0 | FUN_141d846a0 |
| 1 | 0x8 | 0x14006b010 | FUN_14006b010 |
| 2 | 0x10 | 0x14006b010 | FUN_14006b010 |
| 3 | 0x18 | 0x141d84700 | ? |
| 4 | 0x20 | 0x14006b010 | FUN_14006b010 |
| 5 | 0x28 | 0x14004ee00 | _guard_check_icall |
| 6 | 0x30 | 0x14004ee00 | _guard_check_icall |
| 7 | 0x38 | 0x14004ee00 | _guard_check_icall |
| 8 | 0x40 | 0x14004ee00 | _guard_check_icall |
| 9 | 0x48 | 0x14004ee00 | _guard_check_icall |
| 10 | 0x50 | 0x14004ee00 | _guard_check_icall |
| 11 | 0x58 | 0x141da1a20 | FUN_141da1a20 |
| 12 | 0x60 | 0x141d89c30 | FUN_141d89c30 |
| 13 | 0x68 | 0x141d8cea0 | FUN_141d8cea0 |
| 14 | 0x70 | 0x140068c00 | ?Bytes@WriteBytesCount@AK@@UEBAPEAEXZ |
| 15 | 0x78 | 0x140068c00 | ?Bytes@WriteBytesCount@AK@@UEBAPEAEXZ |
| 16 | 0x80 | 0x141da1a60 | FUN_141da1a60 |
| 17 | 0x88 | 0x141da1ac0 | FUN_141da1ac0 |
| 18 | 0x90 | 0x141d84710 | FUN_141d84710 |
| 19 | 0x98 | 0x141d84760 | FUN_141d84760 |

### 0x1451fbd88 - renderer[0x07] - SSAO renderer

Slots: **20** (index 0..19, byte offsets 0x00..0x98)

| slot | offset | target | inferred name |
|---:|---:|---|---|
| 0 | 0x0 | 0x141da3c00 | FUN_141da3c00 |
| 1 | 0x8 | 0x14006b010 | FUN_14006b010 |
| 2 | 0x10 | 0x141da3c70 | FUN_141da3c70 |
| 3 | 0x18 | 0x141da3cf0 | ? |
| 4 | 0x20 | 0x141da3dc0 | ? |
| 5 | 0x28 | 0x14004ee00 | _guard_check_icall |
| 6 | 0x30 | 0x14004ee00 | _guard_check_icall |
| 7 | 0x38 | 0x14004ee00 | _guard_check_icall |
| 8 | 0x40 | 0x14004ee00 | _guard_check_icall |
| 9 | 0x48 | 0x14004ee00 | _guard_check_icall |
| 10 | 0x50 | 0x14004ee00 | _guard_check_icall |
| 11 | 0x58 | 0x141da1a20 | FUN_141da1a20 |
| 12 | 0x60 | 0x141d89c30 | FUN_141d89c30 |
| 13 | 0x68 | 0x141d8cea0 | FUN_141d8cea0 |
| 14 | 0x70 | 0x140068c00 | ?Bytes@WriteBytesCount@AK@@UEBAPEAEXZ |
| 15 | 0x78 | 0x141da3df0 | FUN_141da3df0 |
| 16 | 0x80 | 0x141da1a60 | FUN_141da1a60 |
| 17 | 0x88 | 0x141da1ac0 | FUN_141da1ac0 |
| 18 | 0x90 | 0x141da3e50 | FUN_141da3e50 |
| 19 | 0x98 | 0x141d84760 | FUN_141d84760 |

### 0x1451fb800 - renderer[0x08] - water FFT / physical waves compute renderer

Slots: **20** (index 0..19, byte offsets 0x00..0x98)

| slot | offset | target | inferred name |
|---:|---:|---|---|
| 0 | 0x0 | 0x141daa200 | FUN_141daa200 |
| 1 | 0x8 | 0x141daa1e0 | ? |
| 2 | 0x10 | 0x141daa270 | FUN_141daa270 |
| 3 | 0x18 | 0x141daa450 | ? |
| 4 | 0x20 | 0x141daa570 | ? |
| 5 | 0x28 | 0x14004ee00 | _guard_check_icall |
| 6 | 0x30 | 0x14004ee00 | _guard_check_icall |
| 7 | 0x38 | 0x14004ee00 | _guard_check_icall |
| 8 | 0x40 | 0x14004ee00 | _guard_check_icall |
| 9 | 0x48 | 0x141daa5b0 | ? — clock update; **no `.pdata` record** (leaf, in the gap `0x1daa44a..0x1daa600`; see `docs/audit/CORRECTIONS-2026-11-13.md` §4) |
| 10 | 0x50 | 0x14004ee00 | _guard_check_icall |
| 11 | 0x58 | 0x14004ee00 | _guard_check_icall |
| 12 | 0x60 | 0x141d89c30 | FUN_141d89c30 |
| 13 | 0x68 | 0x141d8cea0 | FUN_141d8cea0 |
| 14 | 0x70 | 0x140068c00 | ?Bytes@WriteBytesCount@AK@@UEBAPEAEXZ |
| 15 | 0x78 | 0x141daa600 | FUN_141daa600 |
| 16 | 0x80 | 0x141da1a60 | FUN_141da1a60 |
| 17 | 0x88 | 0x141da1ac0 | FUN_141da1ac0 |
| 18 | 0x90 | 0x141daab60 | FUN_141daab60 |
| 19 | 0x98 | 0x141d84760 | FUN_141d84760 |

### 0x1451fc978 - renderer[0x09] - inland-water SSR renderer

Slots: **20** (index 0..19, byte offsets 0x00..0x98)

| slot | offset | target | inferred name |
|---:|---:|---|---|
| 0 | 0x0 | 0x141d8cd30 | FUN_141d8cd30 |
| 1 | 0x8 | 0x141d8cd10 | ? |
| 2 | 0x10 | 0x141d8cda0 | FUN_141d8cda0 |
| 3 | 0x18 | 0x141d8ce30 | ? |
| 4 | 0x20 | 0x14006b010 | FUN_14006b010 |
| 5 | 0x28 | 0x14004ee00 | _guard_check_icall |
| 6 | 0x30 | 0x14004ee00 | _guard_check_icall |
| 7 | 0x38 | 0x14004ee00 | _guard_check_icall |
| 8 | 0x40 | 0x14004ee00 | _guard_check_icall |
| 9 | 0x48 | 0x14004ee00 | _guard_check_icall |
| 10 | 0x50 | 0x14004ee00 | _guard_check_icall |
| 11 | 0x58 | 0x141da1a20 | FUN_141da1a20 |
| 12 | 0x60 | 0x14004ee00 | _guard_check_icall |
| 13 | 0x68 | 0x141d8cea0 | FUN_141d8cea0 |
| 14 | 0x70 | 0x140068c00 | ?Bytes@WriteBytesCount@AK@@UEBAPEAEXZ |
| 15 | 0x78 | 0x141d8cee0 | FUN_141d8cee0 |
| 16 | 0x80 | 0x141da1a60 | FUN_141da1a60 |
| 17 | 0x88 | 0x141da1ac0 | FUN_141da1ac0 |
| 18 | 0x90 | 0x141d8cf00 | FUN_141d8cf00 |
| 19 | 0x98 | 0x141d84760 | FUN_141d84760 |

### 0x1451fcae8 - renderer[0x0a] - CParticleRenderer

Slots: **20** (index 0..19, byte offsets 0x00..0x98)

| slot | offset | target | inferred name |
|---:|---:|---|---|
| 0 | 0x0 | 0x141d96380 | FUN_141d96380 |
| 1 | 0x8 | 0x141d95f60 | ? |
| 2 | 0x10 | 0x141d964a0 | FUN_141d964a0 |
| 3 | 0x18 | 0x141d96620 | FUN_141d96620 |
| 4 | 0x20 | 0x14006b010 | FUN_14006b010 |
| 5 | 0x28 | 0x14004ee00 | _guard_check_icall |
| 6 | 0x30 | 0x14004ee00 | _guard_check_icall |
| 7 | 0x38 | 0x14004ee00 | _guard_check_icall |
| 8 | 0x40 | 0x141d96720 | FUN_141d96720 |
| 9 | 0x48 | 0x14004ee00 | _guard_check_icall |
| 10 | 0x50 | 0x14004ee00 | _guard_check_icall |
| 11 | 0x58 | 0x141d969c0 | FUN_141d969c0 |
| 12 | 0x60 | 0x141d89c30 | FUN_141d89c30 |
| 13 | 0x68 | 0x141d96b00 | FUN_141d96b00 |
| 14 | 0x70 | 0x140068c00 | ?Bytes@WriteBytesCount@AK@@UEBAPEAEXZ |
| 15 | 0x78 | 0x140068c00 | ?Bytes@WriteBytesCount@AK@@UEBAPEAEXZ |
| 16 | 0x80 | 0x141da1a60 | FUN_141da1a60 |
| 17 | 0x88 | 0x141da1ac0 | FUN_141da1ac0 |
| 18 | 0x90 | 0x141d96b80 | FUN_141d96b80 |
| 19 | 0x98 | 0x141d84760 | FUN_141d84760 |

### 0x1451fbe50 - renderer[0x0b]

Slots: **20** (index 0..19, byte offsets 0x00..0x98)

| slot | offset | target | inferred name |
|---:|---:|---|---|
| 0 | 0x0 | 0x141da2420 | FUN_141da2420 |
| 1 | 0x8 | 0x141da2400 | ? |
| 2 | 0x10 | 0x141da2490 | FUN_141da2490 |
| 3 | 0x18 | 0x141da2570 | ? |
| 4 | 0x20 | 0x141da2640 | ? |
| 5 | 0x28 | 0x14004ee00 | _guard_check_icall |
| 6 | 0x30 | 0x141da2680 | ? |
| 7 | 0x38 | 0x14004ee00 | _guard_check_icall |
| 8 | 0x40 | 0x14004ee00 | _guard_check_icall |
| 9 | 0x48 | 0x141da2690 | FUN_141da2690 |
| 10 | 0x50 | 0x14004ee00 | _guard_check_icall |
| 11 | 0x58 | 0x141da2760 | FUN_141da2760 |
| 12 | 0x60 | 0x141d89c30 | FUN_141d89c30 |
| 13 | 0x68 | 0x141da2e10 | FUN_141da2e10 |
| 14 | 0x70 | 0x140068c00 | ?Bytes@WriteBytesCount@AK@@UEBAPEAEXZ |
| 15 | 0x78 | 0x140068c00 | ?Bytes@WriteBytesCount@AK@@UEBAPEAEXZ |
| 16 | 0x80 | 0x141da1a60 | FUN_141da1a60 |
| 17 | 0x88 | 0x141da1ac0 | FUN_141da1ac0 |
| 18 | 0x90 | 0x141da2ea0 | FUN_141da2ea0 |
| 19 | 0x98 | 0x141d84760 | FUN_141d84760 |

### 0x1451fc600 - renderer[0x0c]

Slots: **20** (index 0..19, byte offsets 0x00..0x98)

| slot | offset | target | inferred name |
|---:|---:|---|---|
| 0 | 0x0 | 0x141d9e510 | FUN_141d9e510 |
| 1 | 0x8 | 0x14006b010 | FUN_14006b010 |
| 2 | 0x10 | 0x141d9e580 | FUN_141d9e580 |
| 3 | 0x18 | 0x141d9eaf0 | FUN_141d9eaf0 |
| 4 | 0x20 | 0x141d9ecd0 | ? |
| 5 | 0x28 | 0x14004ee00 | _guard_check_icall |
| 6 | 0x30 | 0x14004ee00 | _guard_check_icall |
| 7 | 0x38 | 0x141d9ecf0 | FUN_141d9ecf0 |
| 8 | 0x40 | 0x14004ee00 | _guard_check_icall |
| 9 | 0x48 | 0x14004ee00 | _guard_check_icall |
| 10 | 0x50 | 0x14004ee00 | _guard_check_icall |
| 11 | 0x58 | 0x141da1a20 | FUN_141da1a20 |
| 12 | 0x60 | 0x141d89c30 | FUN_141d89c30 |
| 13 | 0x68 | 0x141d8cea0 | FUN_141d8cea0 |
| 14 | 0x70 | 0x140068c00 | ?Bytes@WriteBytesCount@AK@@UEBAPEAEXZ |
| 15 | 0x78 | 0x141d9edb0 | ? |
| 16 | 0x80 | 0x141da1a60 | FUN_141da1a60 |
| 17 | 0x88 | 0x141da1ac0 | FUN_141da1ac0 |
| 18 | 0x90 | 0x141d9fdb0 | FUN_141d9fdb0 |
| 19 | 0x98 | 0x141d84760 | FUN_141d84760 |

### 0x1451fca20 - renderer[0x0d]

Slots: **20** (index 0..19, byte offsets 0x00..0x98)

| slot | offset | target | inferred name |
|---:|---:|---|---|
| 0 | 0x0 | 0x141d8c830 | FUN_141d8c830 |
| 1 | 0x8 | 0x141d0b8f0 | ? |
| 2 | 0x10 | 0x141d8c890 | FUN_141d8c890 |
| 3 | 0x18 | 0x141d8a2a0 | ? |
| 4 | 0x20 | 0x14006b010 | FUN_14006b010 |
| 5 | 0x28 | 0x14004ee00 | _guard_check_icall |
| 6 | 0x30 | 0x14004ee00 | _guard_check_icall |
| 7 | 0x38 | 0x14004ee00 | _guard_check_icall |
| 8 | 0x40 | 0x14004ee00 | _guard_check_icall |
| 9 | 0x48 | 0x14004ee00 | _guard_check_icall |
| 10 | 0x50 | 0x14004ee00 | _guard_check_icall |
| 11 | 0x58 | 0x141da1a20 | FUN_141da1a20 |
| 12 | 0x60 | 0x141d89c30 | FUN_141d89c30 |
| 13 | 0x68 | 0x141d8cea0 | FUN_141d8cea0 |
| 14 | 0x70 | 0x140068c00 | ?Bytes@WriteBytesCount@AK@@UEBAPEAEXZ |
| 15 | 0x78 | 0x140068c00 | ?Bytes@WriteBytesCount@AK@@UEBAPEAEXZ |
| 16 | 0x80 | 0x141da1a60 | FUN_141da1a60 |
| 17 | 0x88 | 0x141da1ac0 | FUN_141da1ac0 |
| 18 | 0x90 | 0x141d8c900 | FUN_141d8c900 |
| 19 | 0x98 | 0x141d84760 | FUN_141d84760 |

### 0x1451fc890 - renderer[0x0e]

Slots: **20** (index 0..19, byte offsets 0x00..0x98)

| slot | offset | target | inferred name |
|---:|---:|---|---|
| 0 | 0x0 | 0x141d8d090 | FUN_141d8d090 |
| 1 | 0x8 | 0x14006b010 | FUN_14006b010 |
| 2 | 0x10 | 0x141d8d180 | FUN_141d8d180 |
| 3 | 0x18 | 0x141d8d4a0 | FUN_141d8d4a0 |
| 4 | 0x20 | 0x14006b010 | FUN_14006b010 |
| 5 | 0x28 | 0x14004ee00 | _guard_check_icall |
| 6 | 0x30 | 0x14004ee00 | _guard_check_icall |
| 7 | 0x38 | 0x141d8d690 | FUN_141d8d690 |
| 8 | 0x40 | 0x14004ee00 | _guard_check_icall |
| 9 | 0x48 | 0x141d8d7c0 | ? |
| 10 | 0x50 | 0x14004ee00 | _guard_check_icall |
| 11 | 0x58 | 0x141da1a20 | FUN_141da1a20 |
| 12 | 0x60 | 0x141d89c30 | FUN_141d89c30 |
| 13 | 0x68 | 0x141d8d7f0 | FUN_141d8d7f0 |
| 14 | 0x70 | 0x140068c00 | ?Bytes@WriteBytesCount@AK@@UEBAPEAEXZ |
| 15 | 0x78 | 0x140068c00 | ?Bytes@WriteBytesCount@AK@@UEBAPEAEXZ |
| 16 | 0x80 | 0x141da1a60 | FUN_141da1a60 |
| 17 | 0x88 | 0x141da1ac0 | FUN_141da1ac0 |
| 18 | 0x90 | 0x141d8ef50 | FUN_141d8ef50 |
| 19 | 0x98 | 0x141d84760 | FUN_141d84760 |

### 0x1451fcd60 - renderer[0x0f] - CClothRenderer

Slots: **20** (index 0..19, byte offsets 0x00..0x98)

| slot | offset | target | inferred name |
|---:|---:|---|---|
| 0 | 0x0 | 0x141d889d0 | FUN_141d889d0 |
| 1 | 0x8 | 0x14006b010 | FUN_14006b010 |
| 2 | 0x10 | 0x141d88a70 | FUN_141d88a70 |
| 3 | 0x18 | 0x141d88ae0 | ? |
| 4 | 0x20 | 0x14006b010 | FUN_14006b010 |
| 5 | 0x28 | 0x14004ee00 | _guard_check_icall |
| 6 | 0x30 | 0x14004ee00 | _guard_check_icall |
| 7 | 0x38 | 0x14004ee00 | _guard_check_icall |
| 8 | 0x40 | 0x14004ee00 | _guard_check_icall |
| 9 | 0x48 | 0x14004ee00 | _guard_check_icall |
| 10 | 0x50 | 0x14004ee00 | _guard_check_icall |
| 11 | 0x58 | 0x141da1a20 | FUN_141da1a20 |
| 12 | 0x60 | 0x141d89c30 | FUN_141d89c30 |
| 13 | 0x68 | 0x141d88c00 | FUN_141d88c00 |
| 14 | 0x70 | 0x140068c00 | ?Bytes@WriteBytesCount@AK@@UEBAPEAEXZ |
| 15 | 0x78 | 0x140068c00 | ?Bytes@WriteBytesCount@AK@@UEBAPEAEXZ |
| 16 | 0x80 | 0x141da1a60 | FUN_141da1a60 |
| 17 | 0x88 | 0x141da1ac0 | FUN_141da1ac0 |
| 18 | 0x90 | 0x141d89530 | FUN_141d89530 |
| 19 | 0x98 | 0x141d84760 | FUN_141d84760 |

### 0x1451fce28 - renderer[0x10] - ghost renderer

Slots: **20** (index 0..19, byte offsets 0x00..0x98)

| slot | offset | target | inferred name |
|---:|---:|---|---|
| 0 | 0x0 | 0x141d8bdc0 | FUN_141d8bdc0 |
| 1 | 0x8 | 0x141d8bda0 | ? |
| 2 | 0x10 | 0x141d8be80 | FUN_141d8be80 |
| 3 | 0x18 | 0x141d8bef0 | ? |
| 4 | 0x20 | 0x14006b010 | FUN_14006b010 |
| 5 | 0x28 | 0x14004ee00 | _guard_check_icall |
| 6 | 0x30 | 0x14004ee00 | _guard_check_icall |
| 7 | 0x38 | 0x14004ee00 | _guard_check_icall |
| 8 | 0x40 | 0x14004ee00 | _guard_check_icall |
| 9 | 0x48 | 0x14004ee00 | _guard_check_icall |
| 10 | 0x50 | 0x14004ee00 | _guard_check_icall |
| 11 | 0x58 | 0x141da1a20 | FUN_141da1a20 |
| 12 | 0x60 | 0x141d89c30 | FUN_141d89c30 |
| 13 | 0x68 | 0x141d8bf60 | FUN_141d8bf60 |
| 14 | 0x70 | 0x140068c00 | ?Bytes@WriteBytesCount@AK@@UEBAPEAEXZ |
| 15 | 0x78 | 0x140068c00 | ?Bytes@WriteBytesCount@AK@@UEBAPEAEXZ |
| 16 | 0x80 | 0x141da1a60 | FUN_141da1a60 |
| 17 | 0x88 | 0x141da1ac0 | FUN_141da1ac0 |
| 18 | 0x90 | 0x141d8c2d0 | FUN_141d8c2d0 |
| 19 | 0x98 | 0x141d84760 | FUN_141d84760 |

### 0x1451fc4f0 - renderer[0x11]

Slots: **20** (index 0..19, byte offsets 0x00..0x98)

| slot | offset | target | inferred name |
|---:|---:|---|---|
| 0 | 0x0 | 0x141d99bd0 | FUN_141d99bd0 |
| 1 | 0x8 | 0x141d0b8f0 | ? |
| 2 | 0x10 | 0x141d99f50 | FUN_141d99f50 |
| 3 | 0x18 | 0x141d9a0c0 | ? |
| 4 | 0x20 | 0x14006b010 | FUN_14006b010 |
| 5 | 0x28 | 0x14004ee00 | _guard_check_icall |
| 6 | 0x30 | 0x14004ee00 | _guard_check_icall |
| 7 | 0x38 | 0x14004ee00 | _guard_check_icall |
| 8 | 0x40 | 0x14004ee00 | _guard_check_icall |
| 9 | 0x48 | 0x14004ee00 | _guard_check_icall |
| 10 | 0x50 | 0x14004ee00 | _guard_check_icall |
| 11 | 0x58 | 0x141da1a20 | FUN_141da1a20 |
| 12 | 0x60 | 0x141d89c30 | FUN_141d89c30 |
| 13 | 0x68 | 0x141d9a150 | FUN_141d9a150 |
| 14 | 0x70 | 0x140068c00 | ?Bytes@WriteBytesCount@AK@@UEBAPEAEXZ |
| 15 | 0x78 | 0x140068c00 | ?Bytes@WriteBytesCount@AK@@UEBAPEAEXZ |
| 16 | 0x80 | 0x141da1a60 | FUN_141da1a60 |
| 17 | 0x88 | 0x141da1ac0 | FUN_141da1ac0 |
| 18 | 0x90 | 0x141d9cc80 | FUN_141d9cc80 |
| 19 | 0x98 | 0x141d84760 | FUN_141d84760 |

### 0x1451fc6d8 - renderer[0x12] - physics renderer

Slots: **21** (index 0..20, byte offsets 0x00..0xa0)

| slot | offset | target | inferred name |
|---:|---:|---|---|
| 0 | 0x0 | 0x141d9e270 | FUN_141d9e270 |
| 1 | 0x8 | 0x141d9e250 | ? |
| 2 | 0x10 | 0x141d9e2e0 | ? |
| 3 | 0x18 | 0x141d9e350 | FUN_141d9e350 |
| 4 | 0x20 | 0x14006b010 | FUN_14006b010 |
| 5 | 0x28 | 0x14004ee00 | _guard_check_icall |
| 6 | 0x30 | 0x14004ee00 | _guard_check_icall |
| 7 | 0x38 | 0x14004ee00 | _guard_check_icall |
| 8 | 0x40 | 0x141d89b60 | FUN_141d89b60 |
| 9 | 0x48 | 0x14004ee00 | _guard_check_icall |
| 10 | 0x50 | 0x14004ee00 | _guard_check_icall |
| 11 | 0x58 | 0x141e083f0 | ? |
| 12 | 0x60 | 0x141d89c30 | FUN_141d89c30 |
| 13 | 0x68 | 0x141d9e390 | FUN_141d9e390 |
| 14 | 0x70 | 0x140068c00 | ?Bytes@WriteBytesCount@AK@@UEBAPEAEXZ |
| 15 | 0x78 | 0x140068c00 | ?Bytes@WriteBytesCount@AK@@UEBAPEAEXZ |
| 16 | 0x80 | 0x141da1a60 | FUN_141da1a60 |
| 17 | 0x88 | 0x141da1ac0 | FUN_141da1ac0 |
| 18 | 0x90 | 0x141d9e4b0 | FUN_141d9e4b0 |
| 19 | 0x98 | 0x141d84760 | FUN_141d84760 |
| 20 | 0xa0 | 0x140a512e0 | FUN_140a512e0 |

### 0x1451fd1d8 - renderer[0x13]

Slots: **20** (index 0..19, byte offsets 0x00..0x98)

| slot | offset | target | inferred name |
|---:|---:|---|---|
| 0 | 0x0 | 0x141d84790 | FUN_141d84790 |
| 1 | 0x8 | 0x14006b010 | FUN_14006b010 |
| 2 | 0x10 | 0x141d84940 | FUN_141d84940 |
| 3 | 0x18 | 0x141d84b10 | FUN_141d84b10 |
| 4 | 0x20 | 0x14006b010 | FUN_14006b010 |
| 5 | 0x28 | 0x14004ee00 | _guard_check_icall |
| 6 | 0x30 | 0x14004ee00 | _guard_check_icall |
| 7 | 0x38 | 0x14004ee00 | _guard_check_icall |
| 8 | 0x40 | 0x141d84db0 | FUN_141d84db0 |
| 9 | 0x48 | 0x141d84de0 | FUN_141d84de0 |
| 10 | 0x50 | 0x14004ee00 | _guard_check_icall |
| 11 | 0x58 | 0x141d850b0 | FUN_141d850b0 |
| 12 | 0x60 | 0x141d89c30 | FUN_141d89c30 |
| 13 | 0x68 | 0x141d84bc0 | FUN_141d84bc0 |
| 14 | 0x70 | 0x140068c00 | ?Bytes@WriteBytesCount@AK@@UEBAPEAEXZ |
| 15 | 0x78 | 0x140068c00 | ?Bytes@WriteBytesCount@AK@@UEBAPEAEXZ |
| 16 | 0x80 | 0x141da1a60 | FUN_141da1a60 |
| 17 | 0x88 | 0x141da1ac0 | FUN_141da1ac0 |
| 18 | 0x90 | 0x141d85580 | FUN_141d85580 |
| 19 | 0x98 | 0x141d84760 | FUN_141d84760 |

### 0x1451fc7c8 - renderer[0x14]

Slots: **20** (index 0..19, byte offsets 0x00..0x98)

| slot | offset | target | inferred name |
|---:|---:|---|---|
| 0 | 0x0 | 0x141d90720 | FUN_141d90720 |
| 1 | 0x8 | 0x14006b010 | FUN_14006b010 |
| 2 | 0x10 | 0x141d90840 | FUN_141d90840 |
| 3 | 0x18 | 0x141d91b60 | FUN_141d91b60 |
| 4 | 0x20 | 0x14006b010 | FUN_14006b010 |
| 5 | 0x28 | 0x14004ee00 | _guard_check_icall |
| 6 | 0x30 | 0x14004ee00 | _guard_check_icall |
| 7 | 0x38 | 0x14004ee00 | _guard_check_icall |
| 8 | 0x40 | 0x14004ee00 | _guard_check_icall |
| 9 | 0x48 | 0x141d91cd0 | FUN_141d91cd0 |
| 10 | 0x50 | 0x14004ee00 | _guard_check_icall |
| 11 | 0x58 | 0x141da1a20 | FUN_141da1a20 |
| 12 | 0x60 | 0x141d89c30 | FUN_141d89c30 |
| 13 | 0x68 | 0x141d91e70 | FUN_141d91e70 |
| 14 | 0x70 | 0x140068c00 | ?Bytes@WriteBytesCount@AK@@UEBAPEAEXZ |
| 15 | 0x78 | 0x140068c00 | ?Bytes@WriteBytesCount@AK@@UEBAPEAEXZ |
| 16 | 0x80 | 0x141da1a60 | FUN_141da1a60 |
| 17 | 0x88 | 0x141da1ac0 | FUN_141da1ac0 |
| 18 | 0x90 | 0x141d921f0 | FUN_141d921f0 |
| 19 | 0x98 | 0x141d84760 | FUN_141d84760 |

### 0x1451fd010 - renderer[0x15]

Slots: **20** (index 0..19, byte offsets 0x00..0x98)

| slot | offset | target | inferred name |
|---:|---:|---|---|
| 0 | 0x0 | 0x141d8a450 | FUN_141d8a450 |
| 1 | 0x8 | 0x14006b010 | FUN_14006b010 |
| 2 | 0x10 | 0x141d8a4d0 | FUN_141d8a4d0 |
| 3 | 0x18 | 0x141d8b9a0 | FUN_141d8b9a0 |
| 4 | 0x20 | 0x141d8ba40 | ? |
| 5 | 0x28 | 0x14004ee00 | _guard_check_icall |
| 6 | 0x30 | 0x14004ee00 | _guard_check_icall |
| 7 | 0x38 | 0x14004ee00 | _guard_check_icall |
| 8 | 0x40 | 0x14004ee00 | _guard_check_icall |
| 9 | 0x48 | 0x141d8ba60 | FUN_141d8ba60 |
| 10 | 0x50 | 0x14004ee00 | _guard_check_icall |
| 11 | 0x58 | 0x141da1a20 | FUN_141da1a20 |
| 12 | 0x60 | 0x141d8bb90 | ? |
| 13 | 0x68 | 0x141d8bbb0 | FUN_141d8bbb0 |
| 14 | 0x70 | 0x140068c00 | ?Bytes@WriteBytesCount@AK@@UEBAPEAEXZ |
| 15 | 0x78 | 0x140068c00 | ?Bytes@WriteBytesCount@AK@@UEBAPEAEXZ |
| 16 | 0x80 | 0x141da1a60 | FUN_141da1a60 |
| 17 | 0x88 | 0x141da1ac0 | FUN_141da1ac0 |
| 18 | 0x90 | 0x141d8bc10 | FUN_141d8bc10 |
| 19 | 0x98 | 0x141d84760 | FUN_141d84760 |

### 0x1451fc290 - renderer[0x16]

Slots: **20** (index 0..19, byte offsets 0x00..0x98)

| slot | offset | target | inferred name |
|---:|---:|---|---|
| 0 | 0x0 | 0x141da71f0 | FUN_141da71f0 |
| 1 | 0x8 | 0x141da71d0 | ? |
| 2 | 0x10 | 0x141da7280 | FUN_141da7280 |
| 3 | 0x18 | 0x141da74a0 | FUN_141da74a0 |
| 4 | 0x20 | 0x14006b010 | FUN_14006b010 |
| 5 | 0x28 | 0x14004ee00 | _guard_check_icall |
| 6 | 0x30 | 0x14004ee00 | _guard_check_icall |
| 7 | 0x38 | 0x14004ee00 | _guard_check_icall |
| 8 | 0x40 | 0x14004ee00 | _guard_check_icall |
| 9 | 0x48 | 0x141da7530 | FUN_141da7530 |
| 10 | 0x50 | 0x14004ee00 | _guard_check_icall |
| 11 | 0x58 | 0x141da1a20 | FUN_141da1a20 |
| 12 | 0x60 | 0x141d89c30 | FUN_141d89c30 |
| 13 | 0x68 | 0x141da7670 | FUN_141da7670 |
| 14 | 0x70 | 0x140068c00 | ?Bytes@WriteBytesCount@AK@@UEBAPEAEXZ |
| 15 | 0x78 | 0x140068c00 | ?Bytes@WriteBytesCount@AK@@UEBAPEAEXZ |
| 16 | 0x80 | 0x141da1a60 | FUN_141da1a60 |
| 17 | 0x88 | 0x141da1ac0 | FUN_141da1ac0 |
| 18 | 0x90 | 0x141da7750 | FUN_141da7750 |
| 19 | 0x98 | 0x141d84760 | FUN_141d84760 |

### 0x1451fc1a0 - renderer[0x17]

Slots: **20** (index 0..19, byte offsets 0x00..0x98)

| slot | offset | target | inferred name |
|---:|---:|---|---|
| 0 | 0x0 | 0x141da8a20 | FUN_141da8a20 |
| 1 | 0x8 | 0x141da8a00 | ? |
| 2 | 0x10 | 0x141da8aa0 | FUN_141da8aa0 |
| 3 | 0x18 | 0x141da93a0 | FUN_141da93a0 |
| 4 | 0x20 | 0x141da94b0 | ? |
| 5 | 0x28 | 0x14004ee00 | _guard_check_icall |
| 6 | 0x30 | 0x14004ee00 | _guard_check_icall |
| 7 | 0x38 | 0x14004ee00 | _guard_check_icall |
| 8 | 0x40 | 0x14004ee00 | _guard_check_icall |
| 9 | 0x48 | 0x141da94d0 | FUN_141da94d0 |
| 10 | 0x50 | 0x14004ee00 | _guard_check_icall |
| 11 | 0x58 | 0x141da1a20 | FUN_141da1a20 |
| 12 | 0x60 | 0x141d89c30 | FUN_141d89c30 |
| 13 | 0x68 | 0x141da9930 | FUN_141da9930 |
| 14 | 0x70 | 0x140068c00 | ?Bytes@WriteBytesCount@AK@@UEBAPEAEXZ |
| 15 | 0x78 | 0x140068c00 | ?Bytes@WriteBytesCount@AK@@UEBAPEAEXZ |
| 16 | 0x80 | 0x141da1a60 | FUN_141da1a60 |
| 17 | 0x88 | 0x141da1ac0 | FUN_141da1ac0 |
| 18 | 0x90 | 0x141da9d00 | FUN_141da9d00 |
| 19 | 0x98 | 0x141d84760 | FUN_141d84760 |

### 0x1451fbf50 - renderer[0x18] - SDSM shadow renderer

Slots: **20** (index 0..19, byte offsets 0x00..0x98)

| slot | offset | target | inferred name |
|---:|---:|---|---|
| 0 | 0x0 | 0x141da1b30 | FUN_141da1b30 |
| 1 | 0x8 | 0x14006b010 | FUN_14006b010 |
| 2 | 0x10 | 0x141da1ba0 | FUN_141da1ba0 |
| 3 | 0x18 | 0x141da2200 | FUN_141da2200 |
| 4 | 0x20 | 0x141d8ba40 | ? |
| 5 | 0x28 | 0x14004ee00 | _guard_check_icall |
| 6 | 0x30 | 0x14004ee00 | _guard_check_icall |
| 7 | 0x38 | 0x14004ee00 | _guard_check_icall |
| 8 | 0x40 | 0x14004ee00 | _guard_check_icall |
| 9 | 0x48 | 0x14004ee00 | _guard_check_icall |
| 10 | 0x50 | 0x14004ee00 | _guard_check_icall |
| 11 | 0x58 | 0x141da1a20 | FUN_141da1a20 |
| 12 | 0x60 | 0x141d89c30 | FUN_141d89c30 |
| 13 | 0x68 | 0x141da2280 | FUN_141da2280 |
| 14 | 0x70 | 0x140068c00 | ?Bytes@WriteBytesCount@AK@@UEBAPEAEXZ |
| 15 | 0x78 | 0x140068c00 | ?Bytes@WriteBytesCount@AK@@UEBAPEAEXZ |
| 16 | 0x80 | 0x141da1a60 | FUN_141da1a60 |
| 17 | 0x88 | 0x141da1ac0 | FUN_141da1ac0 |
| 18 | 0x90 | 0x141da22f0 | FUN_141da22f0 |
| 19 | 0x98 | 0x141d84760 | FUN_141d84760 |

### 0x1451fcef0 - renderer[0x19]

Slots: **20** (index 0..19, byte offsets 0x00..0x98)

| slot | offset | target | inferred name |
|---:|---:|---|---|
| 0 | 0x0 | 0x141d8a070 | FUN_141d8a070 |
| 1 | 0x8 | 0x141d8a050 | ? |
| 2 | 0x10 | 0x141d8a0f0 | FUN_141d8a0f0 |
| 3 | 0x18 | 0x141d8a2a0 | ? |
| 4 | 0x20 | 0x14006b010 | FUN_14006b010 |
| 5 | 0x28 | 0x14004ee00 | _guard_check_icall |
| 6 | 0x30 | 0x14004ee00 | _guard_check_icall |
| 7 | 0x38 | 0x14004ee00 | _guard_check_icall |
| 8 | 0x40 | 0x14004ee00 | _guard_check_icall |
| 9 | 0x48 | 0x14004ee00 | _guard_check_icall |
| 10 | 0x50 | 0x14004ee00 | _guard_check_icall |
| 11 | 0x58 | 0x141da1a20 | FUN_141da1a20 |
| 12 | 0x60 | 0x141d89c30 | FUN_141d89c30 |
| 13 | 0x68 | 0x141d8a310 | ? |
| 14 | 0x70 | 0x140068c00 | ?Bytes@WriteBytesCount@AK@@UEBAPEAEXZ |
| 15 | 0x78 | 0x140068c00 | ?Bytes@WriteBytesCount@AK@@UEBAPEAEXZ |
| 16 | 0x80 | 0x141da1a60 | FUN_141da1a60 |
| 17 | 0x88 | 0x141da1ac0 | FUN_141da1ac0 |
| 18 | 0x90 | 0x141d8a350 | FUN_141d8a350 |
| 19 | 0x98 | 0x141d84760 | FUN_141d84760 |

### 0x145207908 - rd3d::CManagerBase (primary base vtable of the 40 managers)

Slots: **18** (index 0..17, byte offsets 0x00..0x88)

| slot | offset | target | inferred name |
|---:|---:|---|---|
| 0 | 0x0 | 0x141e7a320 | FUN_141e7a320 |
| 1 | 0x8 | 0x14006b010 | FUN_14006b010 |
| 2 | 0x10 | 0x14006b010 | FUN_14006b010 |
| 3 | 0x18 | 0x14006b010 | FUN_14006b010 |
| 4 | 0x20 | 0x14004ee00 | _guard_check_icall |
| 5 | 0x28 | 0x14006b010 | FUN_14006b010 |
| 6 | 0x30 | 0x14004ee00 | _guard_check_icall |
| 7 | 0x38 | 0x14004ee00 | _guard_check_icall |
| 8 | 0x40 | 0x14004ee00 | _guard_check_icall |
| 9 | 0x48 | 0x14004ee00 | _guard_check_icall |
| 10 | 0x50 | 0x14004ee00 | _guard_check_icall |
| 11 | 0x58 | 0x140068c00 | ?Bytes@WriteBytesCount@AK@@UEBAPEAEXZ |
| 12 | 0x60 | 0x14004ee00 | _guard_check_icall |
| 13 | 0x68 | 0x14004ee00 | _guard_check_icall |
| 14 | 0x70 | 0x14004ee00 | _guard_check_icall |
| 15 | 0x78 | 0x140068c00 | ?Bytes@WriteBytesCount@AK@@UEBAPEAEXZ |
| 16 | 0x80 | 0x140068c00 | ?Bytes@WriteBytesCount@AK@@UEBAPEAEXZ |
| 17 | 0x88 | 0x140068c00 | ?Bytes@WriteBytesCount@AK@@UEBAPEAEXZ |

### 0x1451f4990 - manager[0x00]

Slots: **30** (index 0..29, byte offsets 0x00..0xe8)

| slot | offset | target | inferred name |
|---:|---:|---|---|
| 0 | 0x0 | 0x141d2d0f0 | FUN_141d2d0f0 |
| 1 | 0x8 | 0x14006b010 | FUN_14006b010 |
| 2 | 0x10 | 0x14006b010 | FUN_14006b010 |
| 3 | 0x18 | 0x141d2d140 | ? |
| 4 | 0x20 | 0x141d2d160 | ? |
| 5 | 0x28 | 0x14006b010 | FUN_14006b010 |
| 6 | 0x30 | 0x141d2d170 | ? |
| 7 | 0x38 | 0x141d2d180 | ? |
| 8 | 0x40 | 0x14004ee00 | _guard_check_icall |
| 9 | 0x48 | 0x141d2d190 | ? |
| 10 | 0x50 | 0x14004ee00 | _guard_check_icall |
| 11 | 0x58 | 0x140068c00 | ?Bytes@WriteBytesCount@AK@@UEBAPEAEXZ |
| 12 | 0x60 | 0x141d2d1a0 | ? |
| 13 | 0x68 | 0x141d2d1b0 | ? |
| 14 | 0x70 | 0x14004ee00 | _guard_check_icall |
| 15 | 0x78 | 0x140068c00 | ?Bytes@WriteBytesCount@AK@@UEBAPEAEXZ |
| 16 | 0x80 | 0x140068c00 | ?Bytes@WriteBytesCount@AK@@UEBAPEAEXZ |
| 17 | 0x88 | 0x140068c00 | ?Bytes@WriteBytesCount@AK@@UEBAPEAEXZ |
| 18 | 0x90 | 0x141d2d1c0 | ? |
| 19 | 0x98 | 0x141d2d1d0 | FUN_141d2d1d0 |
| 20 | 0xa0 | 0x14004ee00 | _guard_check_icall |
| 21 | 0xa8 | 0x14004ee00 | _guard_check_icall |
| 22 | 0xb0 | 0x141d2d380 | ? |
| 23 | 0xb8 | 0x141e538c0 | FUN_141e538c0 |
| 24 | 0xc0 | 0x141e53530 | FUN_141e53530 |
| 25 | 0xc8 | 0x141d2d390 | ? |
| 26 | 0xd0 | 0x14004ee00 | _guard_check_icall |
| 27 | 0xd8 | 0x141d2d390 | ? |
| 28 | 0xe0 | 0x14004ee00 | _guard_check_icall |
| 29 | 0xe8 | 0x141d2d3a0 | ? |

### 0x1451f4ca8 - manager[0x03]

Slots: **27** (index 0..26, byte offsets 0x00..0xd0)

| slot | offset | target | inferred name |
|---:|---:|---|---|
| 0 | 0x0 | 0x141d2eeb0 | FUN_141d2eeb0 |
| 1 | 0x8 | 0x14006b010 | FUN_14006b010 |
| 2 | 0x10 | 0x141d2ef70 | ? |
| 3 | 0x18 | 0x141d2ef90 | ? |
| 4 | 0x20 | 0x141d2efe0 | FUN_141d2efe0 |
| 5 | 0x28 | 0x14006b010 | FUN_14006b010 |
| 6 | 0x30 | 0x141ebbc30 | FUN_141ebbc30 |
| 7 | 0x38 | 0x141ebbce0 | ? |
| 8 | 0x40 | 0x14004ee00 | _guard_check_icall |
| 9 | 0x48 | 0x141d2f030 | FUN_141d2f030 |
| 10 | 0x50 | 0x141ebbff0 | FUN_141ebbff0 |
| 11 | 0x58 | 0x140068c00 | ?Bytes@WriteBytesCount@AK@@UEBAPEAEXZ |
| 12 | 0x60 | 0x141ebc170 | FUN_141ebc170 |
| 13 | 0x68 | 0x14004ee00 | _guard_check_icall |
| 14 | 0x70 | 0x141ebc2a0 | ? |
| 15 | 0x78 | 0x140068c00 | ?Bytes@WriteBytesCount@AK@@UEBAPEAEXZ |
| 16 | 0x80 | 0x140068c00 | ?Bytes@WriteBytesCount@AK@@UEBAPEAEXZ |
| 17 | 0x88 | 0x141ebc2b0 | FUN_141ebc2b0 |
| 18 | 0x90 | 0x141d2f1b0 | FUN_141d2f1b0 |
| 19 | 0x98 | 0x141d2f200 | ? |
| 20 | 0xa0 | 0x141d2f820 | FUN_141d2f820 |
| 21 | 0xa8 | 0x141d2f8f0 | FUN_141d2f8f0 |
| 22 | 0xb0 | 0x141d2f9c0 | FUN_141d2f9c0 |
| 23 | 0xb8 | 0x141ebe730 | FUN_141ebe730 |
| 24 | 0xc0 | 0x141d2fa10 | FUN_141d2fa10 |
| 25 | 0xc8 | 0x141d2faf0 | ? |
| 26 | 0xd0 | 0x141d2fb00 | FUN_141d2fb00 |

### 0x1451f4648 - manager[0x04]

Slots: **28** (index 0..27, byte offsets 0x00..0xd8)

| slot | offset | target | inferred name |
|---:|---:|---|---|
| 0 | 0x0 | 0x141d2d980 | FUN_141d2d980 |
| 1 | 0x8 | 0x14006b010 | FUN_14006b010 |
| 2 | 0x10 | 0x14006b010 | FUN_14006b010 |
| 3 | 0x18 | 0x141d2d9e0 | ? |
| 4 | 0x20 | 0x141d2da00 | FUN_141d2da00 |
| 5 | 0x28 | 0x14006b010 | FUN_14006b010 |
| 6 | 0x30 | 0x14004ee00 | _guard_check_icall |
| 7 | 0x38 | 0x14004ee00 | _guard_check_icall |
| 8 | 0x40 | 0x14004ee00 | _guard_check_icall |
| 9 | 0x48 | 0x14004ee00 | _guard_check_icall |
| 10 | 0x50 | 0x141e98090 | FUN_141e98090 |
| 11 | 0x58 | 0x141e98230 | ? |
| 12 | 0x60 | 0x14004ee00 | _guard_check_icall |
| 13 | 0x68 | 0x14004ee00 | _guard_check_icall |
| 14 | 0x70 | 0x14004ee00 | _guard_check_icall |
| 15 | 0x78 | 0x141d2da50 | FUN_141d2da50 |
| 16 | 0x80 | 0x140068c00 | ?Bytes@WriteBytesCount@AK@@UEBAPEAEXZ |
| 17 | 0x88 | 0x140068c00 | ?Bytes@WriteBytesCount@AK@@UEBAPEAEXZ |
| 18 | 0x90 | 0x141d2ea70 | FUN_141d2ea70 |
| 19 | 0x98 | 0x141d2ead0 | FUN_141d2ead0 |
| 20 | 0xa0 | 0x141d2eb50 | FUN_141d2eb50 |
| 21 | 0xa8 | 0x141d2ec50 | FUN_141d2ec50 |
| 22 | 0xb0 | 0x141d2ec90 | FUN_141d2ec90 |
| 23 | 0xb8 | 0x141d2ece0 | FUN_141d2ece0 |
| 24 | 0xc0 | 0x141d2ed90 | FUN_141d2ed90 |
| 25 | 0xc8 | 0x14004ee00 | _guard_check_icall |
| 26 | 0xd0 | 0x141d2edd0 | FUN_141d2edd0 |
| 27 | 0xd8 | 0x141e99a00 | FUN_141e99a00 |

### 0x1451f4730 - manager[0x05]

Slots: **27** (index 0..26, byte offsets 0x00..0xd0)

| slot | offset | target | inferred name |
|---:|---:|---|---|
| 0 | 0x0 | 0x141d2d650 | FUN_141d2d650 |
| 1 | 0x8 | 0x14006b010 | FUN_14006b010 |
| 2 | 0x10 | 0x14006b010 | FUN_14006b010 |
| 3 | 0x18 | 0x141e7a5a0 | FUN_141e7a5a0 |
| 4 | 0x20 | 0x141d2d6b0 | FUN_141d2d6b0 |
| 5 | 0x28 | 0x14006b010 | FUN_14006b010 |
| 6 | 0x30 | 0x14004ee00 | _guard_check_icall |
| 7 | 0x38 | 0x14004ee00 | _guard_check_icall |
| 8 | 0x40 | 0x141e7a870 | FUN_141e7a870 |
| 9 | 0x48 | 0x14004ee00 | _guard_check_icall |
| 10 | 0x50 | 0x14004ee00 | _guard_check_icall |
| 11 | 0x58 | 0x140068c00 | ?Bytes@WriteBytesCount@AK@@UEBAPEAEXZ |
| 12 | 0x60 | 0x14004ee00 | _guard_check_icall |
| 13 | 0x68 | 0x14004ee00 | _guard_check_icall |
| 14 | 0x70 | 0x14004ee00 | _guard_check_icall |
| 15 | 0x78 | 0x140068c00 | ?Bytes@WriteBytesCount@AK@@UEBAPEAEXZ |
| 16 | 0x80 | 0x140068c00 | ?Bytes@WriteBytesCount@AK@@UEBAPEAEXZ |
| 17 | 0x88 | 0x140068c00 | ?Bytes@WriteBytesCount@AK@@UEBAPEAEXZ |
| 18 | 0x90 | 0x141e7aab0 | FUN_141e7aab0 |
| 19 | 0x98 | 0x141e7bdb0 | FUN_141e7bdb0 |
| 20 | 0xa0 | 0x141e7c100 | FUN_141e7c100 |
| 21 | 0xa8 | 0x141e7c1a0 | FUN_141e7c1a0 |
| 22 | 0xb0 | 0x141e7c420 | FUN_141e7c420 |
| 23 | 0xb8 | 0x141d2d760 | ? |
| 24 | 0xc0 | 0x141d2d780 | FUN_141d2d780 |
| 25 | 0xc8 | 0x141d2d890 | FUN_141d2d890 |
| 26 | 0xd0 | 0x141d2d970 | ? |

### 0x1451f48e8 - manager[0x06]

Slots: **20** (index 0..19, byte offsets 0x00..0x98)

| slot | offset | target | inferred name |
|---:|---:|---|---|
| 0 | 0x0 | 0x141d2d3b0 | FUN_141d2d3b0 |
| 1 | 0x8 | 0x14006b010 | FUN_14006b010 |
| 2 | 0x10 | 0x14006b010 | FUN_14006b010 |
| 3 | 0x18 | 0x141e66650 | FUN_141e66650 |
| 4 | 0x20 | 0x141e66da0 | FUN_141e66da0 |
| 5 | 0x28 | 0x141e67030 | ? |
| 6 | 0x30 | 0x14004ee00 | _guard_check_icall |
| 7 | 0x38 | 0x14004ee00 | _guard_check_icall |
| 8 | 0x40 | 0x141e67040 | FUN_141e67040 |
| 9 | 0x48 | 0x14004ee00 | _guard_check_icall |
| 10 | 0x50 | 0x14004ee00 | _guard_check_icall |
| 11 | 0x58 | 0x140068c00 | ?Bytes@WriteBytesCount@AK@@UEBAPEAEXZ |
| 12 | 0x60 | 0x141e670d0 | FUN_141e670d0 |
| 13 | 0x68 | 0x14004ee00 | _guard_check_icall |
| 14 | 0x70 | 0x14004ee00 | _guard_check_icall |
| 15 | 0x78 | 0x140068c00 | ?Bytes@WriteBytesCount@AK@@UEBAPEAEXZ |
| 16 | 0x80 | 0x140068c00 | ?Bytes@WriteBytesCount@AK@@UEBAPEAEXZ |
| 17 | 0x88 | 0x140068c00 | ?Bytes@WriteBytesCount@AK@@UEBAPEAEXZ |
| 18 | 0x90 | 0x14004ee00 | _guard_check_icall |
| 19 | 0x98 | 0x141d2d410 | FUN_141d2d410 |

### 0x145207358 - manager[0x07]

Slots: **18** (index 0..17, byte offsets 0x00..0x88)

| slot | offset | target | inferred name |
|---:|---:|---|---|
| 0 | 0x0 | 0x141e968e0 | FUN_141e968e0 |
| 1 | 0x8 | 0x14006b010 | FUN_14006b010 |
| 2 | 0x10 | 0x14006b010 | FUN_14006b010 |
| 3 | 0x18 | 0x141e96940 | ? |
| 4 | 0x20 | 0x141e96980 | FUN_141e96980 |
| 5 | 0x28 | 0x14006b010 | FUN_14006b010 |
| 6 | 0x30 | 0x14004ee00 | _guard_check_icall |
| 7 | 0x38 | 0x14004ee00 | _guard_check_icall |
| 8 | 0x40 | 0x141e96be0 | ? |
| 9 | 0x48 | 0x14004ee00 | _guard_check_icall |
| 10 | 0x50 | 0x141e969b0 | FUN_141e969b0 |
| 11 | 0x58 | 0x141e96b10 | FUN_141e96b10 |
| 12 | 0x60 | 0x14004ee00 | _guard_check_icall |
| 13 | 0x68 | 0x14004ee00 | _guard_check_icall |
| 14 | 0x70 | 0x14004ee00 | _guard_check_icall |
| 15 | 0x78 | 0x140068c00 | ?Bytes@WriteBytesCount@AK@@UEBAPEAEXZ |
| 16 | 0x80 | 0x140068c00 | ?Bytes@WriteBytesCount@AK@@UEBAPEAEXZ |
| 17 | 0x88 | 0x140068c00 | ?Bytes@WriteBytesCount@AK@@UEBAPEAEXZ |

### 0x145208698 - manager[0x0a]

Slots: **18** (index 0..17, byte offsets 0x00..0x88)

| slot | offset | target | inferred name |
|---:|---:|---|---|
| 0 | 0x0 | 0x141e4dd60 | FUN_141e4dd60 |
| 1 | 0x8 | 0x14006b010 | FUN_14006b010 |
| 2 | 0x10 | 0x14006b010 | FUN_14006b010 |
| 3 | 0x18 | 0x14006b010 | FUN_14006b010 |
| 4 | 0x20 | 0x14004ee00 | _guard_check_icall |
| 5 | 0x28 | 0x14006b010 | FUN_14006b010 |
| 6 | 0x30 | 0x14004ee00 | _guard_check_icall |
| 7 | 0x38 | 0x14004ee00 | _guard_check_icall |
| 8 | 0x40 | 0x14004ee00 | _guard_check_icall |
| 9 | 0x48 | 0x14004ee00 | _guard_check_icall |
| 10 | 0x50 | 0x14004ee00 | _guard_check_icall |
| 11 | 0x58 | 0x140068c00 | ?Bytes@WriteBytesCount@AK@@UEBAPEAEXZ |
| 12 | 0x60 | 0x141e4ddc0 | ? |
| 13 | 0x68 | 0x14004ee00 | _guard_check_icall |
| 14 | 0x70 | 0x14004ee00 | _guard_check_icall |
| 15 | 0x78 | 0x140068c00 | ?Bytes@WriteBytesCount@AK@@UEBAPEAEXZ |
| 16 | 0x80 | 0x140068c00 | ?Bytes@WriteBytesCount@AK@@UEBAPEAEXZ |
| 17 | 0x88 | 0x140068c00 | ?Bytes@WriteBytesCount@AK@@UEBAPEAEXZ |

### 0x1452076a0 - manager[0x0b]

Slots: **18** (index 0..17, byte offsets 0x00..0x88)

| slot | offset | target | inferred name |
|---:|---:|---|---|
| 0 | 0x0 | 0x141e813d0 | FUN_141e813d0 |
| 1 | 0x8 | 0x141d9e250 | ? |
| 2 | 0x10 | 0x14006b010 | FUN_14006b010 |
| 3 | 0x18 | 0x14006b010 | FUN_14006b010 |
| 4 | 0x20 | 0x141e81480 | FUN_141e81480 |
| 5 | 0x28 | 0x14006b010 | FUN_14006b010 |
| 6 | 0x30 | 0x14004ee00 | _guard_check_icall |
| 7 | 0x38 | 0x14004ee00 | _guard_check_icall |
| 8 | 0x40 | 0x141e814d0 | FUN_141e814d0 |
| 9 | 0x48 | 0x14004ee00 | _guard_check_icall |
| 10 | 0x50 | 0x14004ee00 | _guard_check_icall |
| 11 | 0x58 | 0x140068c00 | ?Bytes@WriteBytesCount@AK@@UEBAPEAEXZ |
| 12 | 0x60 | 0x141e81a90 | FUN_141e81a90 |
| 13 | 0x68 | 0x141e81e10 | FUN_141e81e10 |
| 14 | 0x70 | 0x14004ee00 | _guard_check_icall |
| 15 | 0x78 | 0x140068c00 | ?Bytes@WriteBytesCount@AK@@UEBAPEAEXZ |
| 16 | 0x80 | 0x140068c00 | ?Bytes@WriteBytesCount@AK@@UEBAPEAEXZ |
| 17 | 0x88 | 0x140068c00 | ?Bytes@WriteBytesCount@AK@@UEBAPEAEXZ |

### 0x1452080b8 - manager[0x12]

Slots: **18** (index 0..17, byte offsets 0x00..0x88)

| slot | offset | target | inferred name |
|---:|---:|---|---|
| 0 | 0x0 | 0x141e752e0 | FUN_141e752e0 |
| 1 | 0x8 | 0x141d8bda0 | ? |
| 2 | 0x10 | 0x14006b010 | FUN_14006b010 |
| 3 | 0x18 | 0x141e753a0 | ? |
| 4 | 0x20 | 0x141e753d0 | FUN_141e753d0 |
| 5 | 0x28 | 0x14006b010 | FUN_14006b010 |
| 6 | 0x30 | 0x14004ee00 | _guard_check_icall |
| 7 | 0x38 | 0x14004ee00 | _guard_check_icall |
| 8 | 0x40 | 0x141e75410 | ? |
| 9 | 0x48 | 0x14004ee00 | _guard_check_icall |
| 10 | 0x50 | 0x14004ee00 | _guard_check_icall |
| 11 | 0x58 | 0x140068c00 | ?Bytes@WriteBytesCount@AK@@UEBAPEAEXZ |
| 12 | 0x60 | 0x141e75420 | FUN_141e75420 |
| 13 | 0x68 | 0x14004ee00 | _guard_check_icall |
| 14 | 0x70 | 0x14004ee00 | _guard_check_icall |
| 15 | 0x78 | 0x140068c00 | ?Bytes@WriteBytesCount@AK@@UEBAPEAEXZ |
| 16 | 0x80 | 0x140068c00 | ?Bytes@WriteBytesCount@AK@@UEBAPEAEXZ |
| 17 | 0x88 | 0x140068c00 | ?Bytes@WriteBytesCount@AK@@UEBAPEAEXZ |

### 0x145208750 - manager[0x15]

Slots: **18** (index 0..17, byte offsets 0x00..0x88)

| slot | offset | target | inferred name |
|---:|---:|---|---|
| 0 | 0x0 | 0x141e4c720 | FUN_141e4c720 |
| 1 | 0x8 | 0x14006b010 | FUN_14006b010 |
| 2 | 0x10 | 0x14006b010 | FUN_14006b010 |
| 3 | 0x18 | 0x14006b010 | FUN_14006b010 |
| 4 | 0x20 | 0x141e4c7c0 | FUN_141e4c7c0 |
| 5 | 0x28 | 0x14006b010 | FUN_14006b010 |
| 6 | 0x30 | 0x14004ee00 | _guard_check_icall |
| 7 | 0x38 | 0x14004ee00 | _guard_check_icall |
| 8 | 0x40 | 0x14004ee00 | _guard_check_icall |
| 9 | 0x48 | 0x14004ee00 | _guard_check_icall |
| 10 | 0x50 | 0x14004ee00 | _guard_check_icall |
| 11 | 0x58 | 0x140068c00 | ?Bytes@WriteBytesCount@AK@@UEBAPEAEXZ |
| 12 | 0x60 | 0x141e4c850 | FUN_141e4c850 |
| 13 | 0x68 | 0x14004ee00 | _guard_check_icall |
| 14 | 0x70 | 0x14004ee00 | _guard_check_icall |
| 15 | 0x78 | 0x140068c00 | ?Bytes@WriteBytesCount@AK@@UEBAPEAEXZ |
| 16 | 0x80 | 0x140068c00 | ?Bytes@WriteBytesCount@AK@@UEBAPEAEXZ |
| 17 | 0x88 | 0x140068c00 | ?Bytes@WriteBytesCount@AK@@UEBAPEAEXZ |

### 0x145206ea8 - manager[0x16]

Slots: **18** (index 0..17, byte offsets 0x00..0x88)

| slot | offset | target | inferred name |
|---:|---:|---|---|
| 0 | 0x0 | 0x141eafb90 | FUN_141eafb90 |
| 1 | 0x8 | 0x14006b010 | FUN_14006b010 |
| 2 | 0x10 | 0x14006b010 | FUN_14006b010 |
| 3 | 0x18 | 0x141eafbe0 | FUN_141eafbe0 |
| 4 | 0x20 | 0x141eafdd0 | FUN_141eafdd0 |
| 5 | 0x28 | 0x141eafe10 | ? |
| 6 | 0x30 | 0x14004ee00 | _guard_check_icall |
| 7 | 0x38 | 0x14004ee00 | _guard_check_icall |
| 8 | 0x40 | 0x141eafe90 | FUN_141eafe90 |
| 9 | 0x48 | 0x141eafe20 | FUN_141eafe20 |
| 10 | 0x50 | 0x14004ee00 | _guard_check_icall |
| 11 | 0x58 | 0x140068c00 | ?Bytes@WriteBytesCount@AK@@UEBAPEAEXZ |
| 12 | 0x60 | 0x141eb0010 | FUN_141eb0010 |
| 13 | 0x68 | 0x14004ee00 | _guard_check_icall |
| 14 | 0x70 | 0x14004ee00 | _guard_check_icall |
| 15 | 0x78 | 0x141eb0050 | FUN_141eb0050 |
| 16 | 0x80 | 0x140068c00 | ?Bytes@WriteBytesCount@AK@@UEBAPEAEXZ |
| 17 | 0x88 | 0x140068c00 | ?Bytes@WriteBytesCount@AK@@UEBAPEAEXZ |

### 0x145206f40 - manager[0x18]

Slots: **18** (index 0..17, byte offsets 0x00..0x88)

| slot | offset | target | inferred name |
|---:|---:|---|---|
| 0 | 0x0 | 0x141eaf1d0 | FUN_141eaf1d0 |
| 1 | 0x8 | 0x14006b010 | FUN_14006b010 |
| 2 | 0x10 | 0x14006b010 | FUN_14006b010 |
| 3 | 0x18 | 0x141eaf240 | FUN_141eaf240 |
| 4 | 0x20 | 0x141eafb00 | FUN_141eafb00 |
| 5 | 0x28 | 0x14006b010 | FUN_14006b010 |
| 6 | 0x30 | 0x14004ee00 | _guard_check_icall |
| 7 | 0x38 | 0x14004ee00 | _guard_check_icall |
| 8 | 0x40 | 0x141eafb80 | ? |
| 9 | 0x48 | 0x14004ee00 | _guard_check_icall |
| 10 | 0x50 | 0x14004ee00 | _guard_check_icall |
| 11 | 0x58 | 0x140068c00 | ?Bytes@WriteBytesCount@AK@@UEBAPEAEXZ |
| 12 | 0x60 | 0x14004ee00 | _guard_check_icall |
| 13 | 0x68 | 0x14004ee00 | _guard_check_icall |
| 14 | 0x70 | 0x14004ee00 | _guard_check_icall |
| 15 | 0x78 | 0x140068c00 | ?Bytes@WriteBytesCount@AK@@UEBAPEAEXZ |
| 16 | 0x80 | 0x140068c00 | ?Bytes@WriteBytesCount@AK@@UEBAPEAEXZ |
| 17 | 0x88 | 0x140068c00 | ?Bytes@WriteBytesCount@AK@@UEBAPEAEXZ |

### 0x145206c48 - manager[0x1a]

Slots: **18** (index 0..17, byte offsets 0x00..0x88)

| slot | offset | target | inferred name |
|---:|---:|---|---|
| 0 | 0x0 | 0x141eb6ff0 | FUN_141eb6ff0 |
| 1 | 0x8 | 0x141da4230 | ? |
| 2 | 0x10 | 0x14006b010 | FUN_14006b010 |
| 3 | 0x18 | 0x14006b010 | FUN_14006b010 |
| 4 | 0x20 | 0x14004ee00 | _guard_check_icall |
| 5 | 0x28 | 0x14006b010 | FUN_14006b010 |
| 6 | 0x30 | 0x14004ee00 | _guard_check_icall |
| 7 | 0x38 | 0x14004ee00 | _guard_check_icall |
| 8 | 0x40 | 0x14004ee00 | _guard_check_icall |
| 9 | 0x48 | 0x14004ee00 | _guard_check_icall |
| 10 | 0x50 | 0x14004ee00 | _guard_check_icall |
| 11 | 0x58 | 0x140068c00 | ?Bytes@WriteBytesCount@AK@@UEBAPEAEXZ |
| 12 | 0x60 | 0x14004ee00 | _guard_check_icall |
| 13 | 0x68 | 0x14004ee00 | _guard_check_icall |
| 14 | 0x70 | 0x14004ee00 | _guard_check_icall |
| 15 | 0x78 | 0x140068c00 | ?Bytes@WriteBytesCount@AK@@UEBAPEAEXZ |
| 16 | 0x80 | 0x140068c00 | ?Bytes@WriteBytesCount@AK@@UEBAPEAEXZ |
| 17 | 0x88 | 0x140068c00 | ?Bytes@WriteBytesCount@AK@@UEBAPEAEXZ |

### 0x145207eb0 - manager[0x1c]

Slots: **18** (index 0..17, byte offsets 0x00..0x88)

| slot | offset | target | inferred name |
|---:|---:|---|---|
| 0 | 0x0 | 0x141e76e80 | FUN_141e76e80 |
| 1 | 0x8 | 0x141d8cd10 | ? |
| 2 | 0x10 | 0x14006b010 | FUN_14006b010 |
| 3 | 0x18 | 0x141e76f30 | FUN_141e76f30 |
| 4 | 0x20 | 0x141e77090 | FUN_141e77090 |
| 5 | 0x28 | 0x141e77170 | ? |
| 6 | 0x30 | 0x14004ee00 | _guard_check_icall |
| 7 | 0x38 | 0x14004ee00 | _guard_check_icall |
| 8 | 0x40 | 0x141e771a0 | FUN_141e771a0 |
| 9 | 0x48 | 0x14004ee00 | _guard_check_icall |
| 10 | 0x50 | 0x14004ee00 | _guard_check_icall |
| 11 | 0x58 | 0x140068c00 | ?Bytes@WriteBytesCount@AK@@UEBAPEAEXZ |
| 12 | 0x60 | 0x14004ee00 | _guard_check_icall |
| 13 | 0x68 | 0x14004ee00 | _guard_check_icall |
| 14 | 0x70 | 0x14004ee00 | _guard_check_icall |
| 15 | 0x78 | 0x140068c00 | ?Bytes@WriteBytesCount@AK@@UEBAPEAEXZ |
| 16 | 0x80 | 0x140068c00 | ?Bytes@WriteBytesCount@AK@@UEBAPEAEXZ |
| 17 | 0x88 | 0x140068c00 | ?Bytes@WriteBytesCount@AK@@UEBAPEAEXZ |

### 0x145206d78 - manager[0x1d]

Slots: **18** (index 0..17, byte offsets 0x00..0x88)

| slot | offset | target | inferred name |
|---:|---:|---|---|
| 0 | 0x0 | 0x141eae390 | FUN_141eae390 |
| 1 | 0x8 | 0x141da2400 | ? |
| 2 | 0x10 | 0x14006b010 | FUN_14006b010 |
| 3 | 0x18 | 0x141eae440 | FUN_141eae440 |
| 4 | 0x20 | 0x141eae730 | FUN_141eae730 |
| 5 | 0x28 | 0x14006b010 | FUN_14006b010 |
| 6 | 0x30 | 0x14004ee00 | _guard_check_icall |
| 7 | 0x38 | 0x14004ee00 | _guard_check_icall |
| 8 | 0x40 | 0x14004ee00 | _guard_check_icall |
| 9 | 0x48 | 0x14004ee00 | _guard_check_icall |
| 10 | 0x50 | 0x14004ee00 | _guard_check_icall |
| 11 | 0x58 | 0x140068c00 | ?Bytes@WriteBytesCount@AK@@UEBAPEAEXZ |
| 12 | 0x60 | 0x14004ee00 | _guard_check_icall |
| 13 | 0x68 | 0x14004ee00 | _guard_check_icall |
| 14 | 0x70 | 0x14004ee00 | _guard_check_icall |
| 15 | 0x78 | 0x140068c00 | ?Bytes@WriteBytesCount@AK@@UEBAPEAEXZ |
| 16 | 0x80 | 0x140068c00 | ?Bytes@WriteBytesCount@AK@@UEBAPEAEXZ |
| 17 | 0x88 | 0x140068c00 | ?Bytes@WriteBytesCount@AK@@UEBAPEAEXZ |

### 0x145207738 - manager[0x1f]

Slots: **18** (index 0..17, byte offsets 0x00..0x88)

| slot | offset | target | inferred name |
|---:|---:|---|---|
| 0 | 0x0 | 0x141e7c590 | FUN_141e7c590 |
| 1 | 0x8 | 0x14006b010 | FUN_14006b010 |
| 2 | 0x10 | 0x14006b010 | FUN_14006b010 |
| 3 | 0x18 | 0x141e7c5e0 | FUN_141e7c5e0 |
| 4 | 0x20 | 0x141e7c670 | FUN_141e7c670 |
| 5 | 0x28 | 0x14006b010 | FUN_14006b010 |
| 6 | 0x30 | 0x14004ee00 | _guard_check_icall |
| 7 | 0x38 | 0x14004ee00 | _guard_check_icall |
| 8 | 0x40 | 0x141e7c6a0 | FUN_141e7c6a0 |
| 9 | 0x48 | 0x14004ee00 | _guard_check_icall |
| 10 | 0x50 | 0x14004ee00 | _guard_check_icall |
| 11 | 0x58 | 0x140068c00 | ?Bytes@WriteBytesCount@AK@@UEBAPEAEXZ |
| 12 | 0x60 | 0x14004ee00 | _guard_check_icall |
| 13 | 0x68 | 0x14004ee00 | _guard_check_icall |
| 14 | 0x70 | 0x14004ee00 | _guard_check_icall |
| 15 | 0x78 | 0x140068c00 | ?Bytes@WriteBytesCount@AK@@UEBAPEAEXZ |
| 16 | 0x80 | 0x140068c00 | ?Bytes@WriteBytesCount@AK@@UEBAPEAEXZ |
| 17 | 0x88 | 0x140068c00 | ?Bytes@WriteBytesCount@AK@@UEBAPEAEXZ |

### 0x145206678 - manager[0x21]

Slots: **18** (index 0..17, byte offsets 0x00..0x88)

| slot | offset | target | inferred name |
|---:|---:|---|---|
| 0 | 0x0 | 0x141ec1df0 | FUN_141ec1df0 |
| 1 | 0x8 | 0x141da71d0 | ? |
| 2 | 0x10 | 0x14006b010 | FUN_14006b010 |
| 3 | 0x18 | 0x141ec1e50 | ? |
| 4 | 0x20 | 0x141ec1e70 | ? |
| 5 | 0x28 | 0x141e9e380 | ? |
| 6 | 0x30 | 0x14004ee00 | _guard_check_icall |
| 7 | 0x38 | 0x14004ee00 | _guard_check_icall |
| 8 | 0x40 | 0x141ec1e80 | FUN_141ec1e80 |
| 9 | 0x48 | 0x14004ee00 | _guard_check_icall |
| 10 | 0x50 | 0x14004ee00 | _guard_check_icall |
| 11 | 0x58 | 0x140068c00 | ?Bytes@WriteBytesCount@AK@@UEBAPEAEXZ |
| 12 | 0x60 | 0x14004ee00 | _guard_check_icall |
| 13 | 0x68 | 0x14004ee00 | _guard_check_icall |
| 14 | 0x70 | 0x14004ee00 | _guard_check_icall |
| 15 | 0x78 | 0x140068c00 | ?Bytes@WriteBytesCount@AK@@UEBAPEAEXZ |
| 16 | 0x80 | 0x140068c00 | ?Bytes@WriteBytesCount@AK@@UEBAPEAEXZ |
| 17 | 0x88 | 0x140068c00 | ?Bytes@WriteBytesCount@AK@@UEBAPEAEXZ |

### 0x145206730 - manager[0x22]

Slots: **18** (index 0..17, byte offsets 0x00..0x88)

| slot | offset | target | inferred name |
|---:|---:|---|---|
| 0 | 0x0 | 0x141ec1f10 | FUN_141ec1f10 |
| 1 | 0x8 | 0x141da8a00 | ? |
| 2 | 0x10 | 0x14006b010 | FUN_14006b010 |
| 3 | 0x18 | 0x141ec1fa0 | FUN_141ec1fa0 |
| 4 | 0x20 | 0x141ec2300 | FUN_141ec2300 |
| 5 | 0x28 | 0x14006b010 | FUN_14006b010 |
| 6 | 0x30 | 0x14004ee00 | _guard_check_icall |
| 7 | 0x38 | 0x14004ee00 | _guard_check_icall |
| 8 | 0x40 | 0x14004ee00 | _guard_check_icall |
| 9 | 0x48 | 0x14004ee00 | _guard_check_icall |
| 10 | 0x50 | 0x14004ee00 | _guard_check_icall |
| 11 | 0x58 | 0x140068c00 | ?Bytes@WriteBytesCount@AK@@UEBAPEAEXZ |
| 12 | 0x60 | 0x14004ee00 | _guard_check_icall |
| 13 | 0x68 | 0x14004ee00 | _guard_check_icall |
| 14 | 0x70 | 0x14004ee00 | _guard_check_icall |
| 15 | 0x78 | 0x140068c00 | ?Bytes@WriteBytesCount@AK@@UEBAPEAEXZ |
| 16 | 0x80 | 0x140068c00 | ?Bytes@WriteBytesCount@AK@@UEBAPEAEXZ |
| 17 | 0x88 | 0x140068c00 | ?Bytes@WriteBytesCount@AK@@UEBAPEAEXZ |

### 0x1452081e8 - manager[0x24]

Slots: **18** (index 0..17, byte offsets 0x00..0x88)

| slot | offset | target | inferred name |
|---:|---:|---|---|
| 0 | 0x0 | 0x141e68bc0 | FUN_141e68bc0 |
| 1 | 0x8 | 0x14006b010 | FUN_14006b010 |
| 2 | 0x10 | 0x14006b010 | FUN_14006b010 |
| 3 | 0x18 | 0x14006b010 | FUN_14006b010 |
| 4 | 0x20 | 0x141e68c30 | FUN_141e68c30 |
| 5 | 0x28 | 0x14006b010 | FUN_14006b010 |
| 6 | 0x30 | 0x14004ee00 | _guard_check_icall |
| 7 | 0x38 | 0x14004ee00 | _guard_check_icall |
| 8 | 0x40 | 0x14004ee00 | _guard_check_icall |
| 9 | 0x48 | 0x14004ee00 | _guard_check_icall |
| 10 | 0x50 | 0x14004ee00 | _guard_check_icall |
| 11 | 0x58 | 0x140068c00 | ?Bytes@WriteBytesCount@AK@@UEBAPEAEXZ |
| 12 | 0x60 | 0x14004ee00 | _guard_check_icall |
| 13 | 0x68 | 0x14004ee00 | _guard_check_icall |
| 14 | 0x70 | 0x14004ee00 | _guard_check_icall |
| 15 | 0x78 | 0x140068c00 | ?Bytes@WriteBytesCount@AK@@UEBAPEAEXZ |
| 16 | 0x80 | 0x140068c00 | ?Bytes@WriteBytesCount@AK@@UEBAPEAEXZ |
| 17 | 0x88 | 0x140068c00 | ?Bytes@WriteBytesCount@AK@@UEBAPEAEXZ |

### 0x1451f4830 - manager[0x26]

Slots: **22** (index 0..21, byte offsets 0x00..0xa8)

| slot | offset | target | inferred name |
|---:|---:|---|---|
| 0 | 0x0 | 0x141d2d470 | FUN_141d2d470 |
| 1 | 0x8 | 0x141d0b8f0 | ? |
| 2 | 0x10 | 0x14006b010 | FUN_14006b010 |
| 3 | 0x18 | 0x141e75ef0 | FUN_141e75ef0 |
| 4 | 0x20 | 0x141d2d4d0 | FUN_141d2d4d0 |
| 5 | 0x28 | 0x14006b010 | FUN_14006b010 |
| 6 | 0x30 | 0x14004ee00 | _guard_check_icall |
| 7 | 0x38 | 0x14004ee00 | _guard_check_icall |
| 8 | 0x40 | 0x14004ee00 | _guard_check_icall |
| 9 | 0x48 | 0x141d2d5b0 | FUN_141d2d5b0 |
| 10 | 0x50 | 0x14004ee00 | _guard_check_icall |
| 11 | 0x58 | 0x140068c00 | ?Bytes@WriteBytesCount@AK@@UEBAPEAEXZ |
| 12 | 0x60 | 0x141e760c0 | ? |
| 13 | 0x68 | 0x14004ee00 | _guard_check_icall |
| 14 | 0x70 | 0x141e76860 | ? |
| 15 | 0x78 | 0x140068c00 | ?Bytes@WriteBytesCount@AK@@UEBAPEAEXZ |
| 16 | 0x80 | 0x140068c00 | ?Bytes@WriteBytesCount@AK@@UEBAPEAEXZ |
| 17 | 0x88 | 0x140068c00 | ?Bytes@WriteBytesCount@AK@@UEBAPEAEXZ |
| 18 | 0x90 | 0x141d2d630 | ? |
| 19 | 0x98 | 0x141d2d640 | ? |
| 20 | 0xa0 | 0x141e76730 | FUN_141e76730 |
| 21 | 0xa8 | 0x141e76770 | FUN_141e76770 |



