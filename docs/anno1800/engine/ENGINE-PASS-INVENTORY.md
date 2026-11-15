# ENGINE-PASS-INVENTORY

Game: 1800        Topic: engine
Status: current
Last verified: 2026-11-08 (mtime)
Supersedes: -        Superseded by: -

The engine's complete render-pass registration **function** `CRenderEngine::RegisterPasses` at
`0x141c389b0` — **70 `RegisterPass` calls, not a static table** (see §1) — what each pass draws, and
which of them our viewer implements.

Written because passes were being discovered one at a time (the sky as "sub-pass 13 of 17", the ocean
as "0x10", the Z pre-pass as "11"). This file is the whole table once, in render order, so the next
pass is picked from a list instead of found by accident.

Scope: `docs/` only. Nothing under `src/` or `tools/` was modified.

---

## 0. How this was produced

```
project  ghproj_renderers   (%TEMP%\opencode\annore\ghproj_renderers, disposable, opened read-only)
program  Anno1800.exe       imagebase 0x140000000
corpus   %TEMP%\opencode\annore\corpus\{named.c, renderer.c, *.index.tsv}
         renderer.c:37049-37127 is the decompiled body of 0x141c389b0 — grepped first, as required
```

Commands actually run, in order:

```
# 1. corpus grep (no JVM)
rg "FUN_141c3d9f0\(" renderer.c           -> 71 hits = 1 definition + 70 call sites
rg "^141c39[3-9]" renderer.c.index.tsv    -> which callback thunks Ghidra had defined

# 2. PyGhidra, one session (ghidra.ps1 py-query, ANNO_PROJECT=ghproj_renderers)
passinv.py   xrefs to RegisterPass, full disassembly of 0x141c389b0, the 5 untyped name
             pointers, decompile of all 68 distinct callback addresses (creating the 59 Ghidra
             had no function for — in memory only, never saved)
passinv2.py  decompile of the 67 real targets behind those callbacks, plus FUN_141de4c10
             and FUN_141e3b250 (the two scene-walk helpers the callbacks call)
passinv3.py  read all 70 name strings (bytes + ASCII/UTF-16 test)
passinv4.py  confirm which pass ids actually get a pass object (FUN_141c37c30)
```

Evidence files: `passinv.dis` (516 instructions of `0x141c389b0`), `passinv.out`,
`passinv2.out`, `passinv3.out`, `passinv_callbacks.json`, `passinv_targets.json`.

---

## 1. What `0x141c389b0` actually is

`0x141c389b0` is `CRenderEngine::RegisterPasses`. It is **one function** that makes **70 calls** to
`CRenderEngine::RegisterPass` `0x141c3d9f0`:

```
PROVEN  xrefs_to(0x141c3d9f0) = 73
        70 x CALL from 0x141c389ea .. 0x141c392f4   (all inside 0x141c389b0)
         3 x DATA from 0x145b002bc, 0x145b002f8, 0x159b2b8b4   (exception/unwind records)
        disassembly of 0x141c389b0: 70 x "CALL 0x141c3d9f0"
```

So "70 entries" = **70 registration sites**. One of them sits in a `do/while` loop that runs **4
times**, so the engine holds **91 records** at runtime:

```
PROVEN  0x141c38bd5  MOV EDI,0x4        ; cascade 0
        0x141c38be1  MOV ESI,EDI        ; loop counter = 4
        0x141c38c00  LEA R9,[0x141c39400]
        0x141c38c0f  MOV EDX,EDI        ; passId = 4,5,6,7
        ...
        0x141c38cbd  INC EDI
        0x141c38cbf  SUB RSI,0x1
        0x141c38cc3  JNZ 0x141c38c00
        70 - 7 + 28 = 91
```

### 1.1 `RegisterPass` signature and record layout — PROVEN

```
0x141c3d9f0  RegisterPass(engine, int passId, byte rendererIdx, void *callback, char *name)
```

```c
if ((ulonglong)(*(longlong *)(engine + 0x350) - *(longlong *)(engine + 0x348) >> 3) <= passId) return;
...
lStack_28 = (**(code **)(**(longlong **)(engine + 0x230 + (ulonglong)rendererIdx * 8) + 0x80))();
if (lStack_28 == 0) return;
*(longlong *)(lStack_28 + 8) = *(longlong *)(*(longlong *)(engine + 0x348) + passId * 8);
*puVar4       = CONCAT71(.., rendererIdx);   // +0x00  u8  renderer index
puVar4[1]     = callback;                    // +0x08      callback
puVar4[2]     = lStack_28;                   // +0x10      per-renderer pass data (vtable+0x80)
puVar4[3]     = name;                        // +0x18      name
*(longlong *)(lVar3 + 8) += 0x20;            // 0x20-byte record, appended
```

Three consequences that matter for reading the table:

* **`rendererIdx` is an index into the 26 renderer slots at `engine+0x230..+0x300`** — the same
  arithmetic `engine + 0x230 + rendererIdx*8` proves it. It is not a "sub-id" in any other sense.
* **Registration order is within-pass order.** There is no sort and no priority field; the record
  vector is append-only. So the order of the 70 calls *is* the draw order inside each pass.
* **A registration can be silently dropped** if `passId >= passCount` or if the renderer's
  `vtable+0x80` returns null. Nothing in the table records that; it is a runtime fact.

### 1.2 The name strings are single-byte ASCII, not UTF-16 — PROVEN

An ASCII scan of `.rdata` finds all 70; a UTF-16 scan finds none. `passinv3.py` read all 70 pointers
and every one decoded as printable single-byte text with a `00` terminator:

```
1451e3940  ASCII  'Dynamic vegetation generation'
1451e3ee8  ASCII  'SSAO'
145075338  ASCII  'Terrain'
1451e3ff8  ASCII  'Underwater'
145059280  ASCII  'Debug'
14507b7ac  ASCII  'GUI'
1451e4060  ASCII  'Sky (after opaque)'
...
```

(The five that the decompiler rendered as `&DAT_…` are ordinary ASCII strings; they were untyped only
because Ghidra had no string defined at that address. Their text is in §2 and is a **new** result —
`ENGINE-ATMOSPHERE-IMPL.md` §4 lists them as unnamed `LAB_…`/`DAT_…`.)

### 1.3 All 70 records belong to a live pass — PROVEN

The 70 registrations use **15 distinct pass ids**: `1, 2, 3, 4, 5, 6, 7, 8, 9, 0xa, 0xb, 0xd, 0xe,
0x10, 0x12`. No registration uses `0` or `0xc`/`0xf`/`0x11` or any id `>= 0x13` — scan: the resolved
`passId` argument of all 70 call sites in `passinv.dis` (§1.1).

`ENGINE-PRIORITY.md` §3/§4 records that `FUN_141c37c30` creates pass objects for `0, 1, 2, 3, 4, 5, 6,
7, 8, 9, 0xa, 0xb, 0xd, 0xe, 0x10, 0x12` — every id the table uses. Three of those are the ones a
decompiler pass makes look absent, and they are proven here directly:

```
FUN_141c37c30  line 14   uStackX_8._0_4_ = 0xe;    // pass 14
FUN_141c37c30  line 129  uStackX_8._0_4_ = 0x12;   // pass 18  <-- compute / SSAO
FUN_141c37c30  line 295  uStackX_8 = CONCAT44(..,0x10);  // pass 16  <-- ocean
```

No registration uses `0xc`, `0xf`, `0x11`, `0x13` or any id above `0x12`. No record is orphaned.

---

## 2. The complete table — 70 entries in render order

Registration order == draw order. Grouped by pass, `#` is the continuous index 1..70.

Every "what it does" cell is either a fact taken from the decompiled body (identifiers are quoted) or
the pass name read literally — nothing beyond that is inferred, and the two places where a group
number is given a meaning are marked **inferred**. The callback and name-string addresses are always
literal.

Legend — **ours**: `MISSING` = not drawn by our viewer; `PARTIAL` = something is drawn but not the
engine's pass. (Two records, `#1` and `#67`, have a callback that is a bare `RET 0x0`; they are marked
`MISSING` because we draw nothing for them, and §5 notes that the engine draws nothing either.)

### 2.1 Pass `0xe` (14) — Dynamic vegetation generation — 1 record

| # | name | renderer | callback | name string | what it does | ours |
|---:|---|---:|---|---|---|---|
| 1 | Dynamic vegetation generation | 2 | `0x14004ee00` | `0x1451e3940` | Callback is the CFG-guard thunk `_guard_check_icall`, disassembled as a single `RET 0x0`. The pass exists but submits nothing. | MISSING |

`0x14004ee00: RET 0x0 [_guard_check_icall]` — verified by `ghidra.ps1 disasm 14004ee00 14004ee20`.

### 2.2 Pass `0xb` (11) — Z Pre-Pass — 6 records

| # | name | renderer | callback | name string | what it does | ours |
|---:|---|---:|---|---|---|---|
| 2 | Terrain (Z Pre-Pass) | 1 | `0x141c39320` → `0x141de4180` | `0x1451e3928` | If engine flag `+0x310` bit 15 is clear: three scene-group draws — `FUN_141de4c10(p,2,6)`, `(p,0,5)`, `(p,1,5)`. The group→renderer mapping (0 models, 1 terrain, 2 props) is **inferred**; the group and mode numbers are literal. | MISSING |
| 3 | Streets (Z Pre-Pass) | 3 | `0x141c39330` → `0x141dcb800(p, 1)` | `0x1451e3978` | Streets renderer, draw-mode 1; 1592-byte body walking street segments. | MISSING |
| 4 | Decals (Z Pre-Pass) | 4 | `0x141c39340` → `0x141ccdf00` | `0x1451e3960` | Decal renderer draw; reads a per-view flag word from `DAT_145202bb0[index]`. | MISSING |
| 5 | CutOut (Z Pre-Pass) | 0 | `0x141c39350` → `0x141ed5410` | `0x1451e39a8` | Model renderer, mode `(flags>>1)&1` — the alpha-test ("cut-out") variant of entry 6. | MISSING |
| 6 | Model (Z Pre-Pass) | 0 | `0x141c39360` → `0x141ed5e10` | `0x1451e3990` | Model renderer, mode 5, gated on `flags & 0x8000 == 0`. | MISSING |
| 7 | Props (Z Pre-Pass) | 2 | `0x141c39370` → `0x141f07ce0` | `0x1451e39e0` | Props renderer, mode 2, then `FUN_141f08710` flush. | MISSING |

### 2.3 Pass `0xd` (13) — SDSM Screen-Space Analysis — 1 record

| # | name | renderer | callback | name string | what it does | ours |
|---:|---|---:|---|---|---|---|
| 8 | SDSM Screen-Space Analysis | 24 | `0x141c39380` → `0x141dc1350` | `0x1451e39c0` | 2518-byte shadow analysis: picks/weights the cascades from the depth buffer before the cascade passes run. | MISSING |

### 2.4 Pass `9` — Wave Particles — 1 record

| # | name | renderer | callback | name string | what it does | ours |
|---:|---|---:|---|---|---|---|
| 9 | Wave Particles | 10 | `0x141c39390` → `0x141edfa10(p, 1)` | `0x1451e3a10` | Particle renderer, layer 1. The four particle records use layers 0/1/2/3, so the second argument is a layer index, not a technique. | MISSING |

### 2.5 Pass `0xa` (10) — Screen-Space Reflections — 3 records

| # | name | renderer | callback | name string | what it does | ours |
|---:|---|---:|---|---|---|---|
| 10 | Model SSR (Z Pre-Pass) | 0 | `0x141c393a0` → `0x141ed6170` | `0x1451e39f8` | Model renderer, draw-mode 3. Same renderer as entry 11; only the mode differs. | MISSING |
| 11 | Model SSR | 0 | `0x141c393b0` → `0x141ed5fd0` | `0x1451e3a38` | Model renderer, draw-mode 2. | MISSING |
| 12 | Inland Water SSR | 9 | `0x141c393c0` → `0x141e42360` | `0x1451e3a20` | Loops the 3 inland-water sets; `FUN_141e42910(p, set, 4)` per non-empty set. | MISSING |

### 2.6 Pass `0x12` (18) — Compute — 3 records

| # | name | renderer | callback | name string | what it does | ours |
|---:|---|---:|---|---|---|---|
| 13 | Water FFT simulation | 8 | `0x141c393d0` → `0x141d1a1b0` | `0x1451e3ec0` | Ocean spectrum → FFT dispatch; gated on the water work queue at `DAT_1462bc748+0x4658/+0x4660`. | MISSING |
| 14 | Physical waves simulation | 8 | `0x141c393e0` → `0x141ec5540(DAT_1462bc748)` | `0x1451e3ea0` | Boat/wake displacement simulation; requires the two buffers at `+0xd0/+0xd8`. | MISSING |
| 15 | **SSAO** | 7 | `0x141c393f0` → `0x141dc28d0` | `0x1451e3ee8` | Ambient occlusion, computed in the **compute** pass (1805-byte body, gated on `PTR_1462bc5e8->unknown_0E8[0x3c]`). | MISSING |

**New:** entry 15 is the string `"SSAO"` — the pass had been listed as "unnamed" in
`ENGINE-ARCHITECTURE.md`. SSAO is **not** a post pass in this engine; it is record 3 of the compute
pass, and its renderer index is 7.

### 2.7 Passes `4`, `5`, `6`, `7` — Shadow cascades — 7 records each, 28 at runtime

The same 7 registration sites, executed once per cascade with `passId = 4, 5, 6, 7`.

| # | name | renderer | callback | name string | what it does | ours |
|---:|---|---:|---|---|---|---|
| 16 | Terrain Shadow | 1 | `0x141c39400` | `0x1451e3ed8` | Gated on `DAT_1462bc5e8+0x119`; `FUN_141de4c10(p,6,4)` then `(p,5,3)` — two scene groups at modes 4 and 3. | PARTIAL |
| 17 | CutOut Shadow | 0 | `0x141c39450` → `0x141ed55c0` | `0x1451e3f00` | Model renderer, mode 2. | MISSING |
| 18 | Cloth Shadow | 5 | `0x141c39460` → `0x141c826d0` | `0x1451e3ef0` | Cloth renderer shadow draw. | MISSING |
| 19 | Physics Shadow | 18 | `0x141c39470` → `0x141ee2ea0` | `0x1451e3f20` | Physics-object renderer shadow draw. | MISSING |
| 20 | Ghost Shadows | 16 | `0x141c39480` | `0x1451e3f10` | Gated on `p+0x10`; `FUN_141e3b250(p,0xe)` then `(p,0x13)` — two groups from the ghost table at `DAT_1462bc6c0`. | MISSING |
| 21 | Model Shadow | 0 | `0x141c394c0` → `0x141ed5290` | `0x1451e3f40` | Model renderer shadow draw. | MISSING |
| 22 | Props Shadow | 2 | `0x141c394d0` → `0x141f07920` | `0x1451e3f30` | Props renderer shadow draw. | PARTIAL |

### 2.8 Pass `8` — Reflections — 5 records

| # | name | renderer | callback | name string | what it does | ours |
|---:|---|---:|---|---|---|---|
| 23 | Model Reflection | 0 | `0x141c394e0` → `0x141ed5910` | `0x1451e3f60` | Model renderer into the reflection target. | MISSING |
| 24 | Prop Reflection | 2 | `0x141c394f0` → `0x141f07c40` | `0x1451e3f50` | Props renderer into the reflection target. | MISSING |
| 25 | Terrain Reflection | 1 | `0x141c39500` | `0x1451e3f90` | `FUN_141de4c10(p,3,7)` then `(p,4,8)` — two scene groups into the reflection target. | MISSING |
| 26 | Cloth Reflection | 5 | `0x141c39530` → `0x141c82610` | `0x1451e3f78` | Cloth renderer into the reflection target. | MISSING |
| 27 | Particle Reflection | 10 | `0x141c39540` → `0x141edfa10(p, 0)` | `0x1451e3fc0` | Particle renderer, layer 0 (the reflection layer). | MISSING |

### 2.9 Pass `2` — Opaque — **17** records (the sky is #13 of 17)

| # | sub | name | renderer | callback | name string | what it does | ours |
|---:|---:|---|---:|---|---|---|---|
| 28 | 1 | **Terrain** | 1 | `0x141c39550` | `0x145075338` | The main opaque submission: `FUN_141de4c10(p,2,2)`, `(p,0,0)`, `(p,1,1)` — three scene groups at modes 2, 0, 1. Group identity **inferred** (props / models / terrain); the modes are literal. | PARTIAL |
| 29 | 2 | Decals before Streets | 4 | `0x141c39590` → `0x141ccdd80` | `0x1451e3fa8` | Decal renderer, pre-street layer. | MISSING |
| 30 | 3 | Streets | 3 | `0x141c395a0` → `0x141dcb800(p, 2)` | `0x145102b40` | Streets renderer, draw-mode 2 (the opaque variant of entry 3). | MISSING |
| 31 | 4 | Decals after Streets | 4 | `0x141c395b0` → `0x141ccde40` | `0x1451e3fe0` | Decal renderer, post-street layer. | MISSING |
| 32 | 5 | **Debug** | 15 | `0x141c395c0` | `0x145059280` | Debug renderer: `FUN_141ccc3e0(p,0)`, `FUN_141ccc760(p,0)` — opaque debug geometry group 0. | MISSING |
| 33 | 6 | Models | 0 | `0x141c395e0` → `0x141ed5760` | `0x1451e3fd4` | Model renderer, opaque draw. | MISSING |
| 34 | 7 | Props | 2 | `0x141c395f0` → `0x141f07a90` | `0x1451f18ac` | Props renderer, opaque draw. | PARTIAL |
| 35 | 8 | Cloth | 5 | `0x141c39600` → `0x141c82490` | `0x1451e3814` | Cloth renderer, opaque draw. | MISSING |
| 36 | 9 | Distance Cluster | 25 | `0x141c39610` → `0x141cd48a0` | `0x1451e4008` | The distance/LOD cluster renderer — the closest thing to an LOD pass in the table (see §7.10). | MISSING |
| 37 | 10 | **Underwater** | 22 | `0x141c39620` → `0x141def770` | `0x1451e3ff8` | Underwater renderer: draws the underwater volume/effects before the sky and the water surface. | MISSING |
| 38 | 11 | Physics | 18 | `0x141c39630` → `0x141ee2f10` | `0x1451e4038` | Physics-object renderer, opaque. | MISSING |
| 39 | 12 | Opaque Ghost Effects | 16 | `0x141c39640` | `0x1451e4020` | Gated on `p+0x10`; `FUN_141e3b250(p,0xd)` then `(p,2)` — two groups from the ghost table. | MISSING |
| 40 | 13 | **Sky (after opaque)** | 11 | `0x141c39680` → `0x141dc2670` | `0x1451e4060` | Sky renderer: bails when `FUN_141d894b0(DAT_1462bc6e8) == 4`, binds the two sky objects at `DAT_1462bc710+8/+0x10` via `vtable+0x50`, then draws. | PARTIAL |
| 41 | 14 | Transparent Models before Water | 0 | `0x141c39690` → `0x141ed5ab0` | `0x1451e4040` | Model renderer, mode `6` when `flags & 0x20`, else `0`; runs before the water surface. | MISSING |
| 42 | 15 | Early Particles | 10 | `0x141c396a0` → `0x141edfa10(p, 2)` | `0x1451e40a0` | Particle renderer, layer 2, before the water surface. | MISSING |
| 43 | 16 | Opaque Arrows (e.g. under-water) | 20 | `0x141c396b0` | `0x1451e4078` | Misc renderer: `FUN_141ed1380`, `FUN_141ed0cd0(p)`, `FUN_141ed1000(p)` — the arrow/route overlay, opaque. | MISSING |
| 44 | 17 | **Copy Default** | 12 | `0x141c396e0` → `0x141ee68f0` | `0x1451e40c8` | Copies the default (colour+depth) targets — the refraction/depth source the water pass reads. | MISSING |

The sky is **#13 of 17**, matching the earlier report; `ENGINE-ARCHITECTURE.md` §"pass graph" says
"opaque ─ 21" and "transparent ─ 19", which is wrong — the counts are 17 and 18 (§6).

### 2.10 Pass `0x10` (16) — Ocean — 1 record

| # | name | renderer | callback | name string | what it does | ours |
|---:|---|---:|---|---|---|---|
| 45 | Ocean water rendering | 8 | `0x141c396f0` → `0x141d1a460` | `0x1451e40b0` | 1449-byte ocean draw: bails when `FUN_141d894b0(...) == 4`, otherwise walks the water work queue at `DAT_1462bc748+0x4658` together with the view objects at `DAT_1462bc740+8` and `DAT_1462bc658+0x28`, then draws the surface. | PARTIAL |

### 2.11 Pass `3` — Transparent — 18 records

| # | sub | name | renderer | callback | name string | what it does | ours |
|---:|---:|---|---:|---|---|---|---|
| 46 | 1 | Render Inland Waters | 9 | `0x141c39700` → `0x141e42270` | `0x1451e40f0` | Inland-water surface (canals, rivers). | MISSING |
| 47 | 2 | Transparent Models | 0 | `0x141c39710` → `0x141ed5c60` | `0x1451e40d8` | Model renderer, transparent draw. | MISSING |
| 48 | 3 | Transparent Props | 2 | `0x141c39720` → `0x141f07b30` | `0x1451e4120` | Props renderer, transparent draw. | MISSING |
| 49 | 4 | Transparent Cloth | 5 | `0x141c39730` → `0x141c82550` | `0x1451e4108` | Cloth renderer, transparent draw. | MISSING |
| 50 | 5 | Transparent Physics | 18 | `0x141c39740` → `0x141ee2f80` | `0x1451e3be8` | Physics-object renderer, transparent. | MISSING |
| 51 | 6 | Transparent Light Volumes | 14 | `0x141c39750` → `0x141e49170` | `0x1451e3bc8` | Light-volume / god-ray volumes. | MISSING |
| 52 | 7 | Bind ReadOnly Depth | 12 | `0x141c39760` → `0x141ee6af0` | `0x1451e3c18` | Rebinds depth as a read-only DSV so the transparent draws can depth-test without writing. | MISSING |
| 53 | 8 | Render Water Effects | 8 | `0x141c39770` → `0x141d1ba30` | `0x1451e3c00` | Water renderer: binds the colour copy + two more targets and draws the effect layer (foam, shore, reflections) at `DAT_1462bc5e0+0x70 == 1`. | MISSING |
| 54 | 9 | Transparent Environment | 21 | `0x141c39780` → `0x141e32790` | `0x1451e3c50` | Environment renderer: sky dome / fog volumes, transparent. | MISSING |
| 55 | 10 | Particles After Transparent | 10 | `0x141c39790` → `0x141edfa10(p, 3)` | `0x1451e3c30` | Particle renderer, layer 3, after the transparent pass. | MISSING |
| 56 | 11 | Unbind ReadOnly Depth | 12 | `0x141c397a0` → `0x141d9ee30` | `0x1451e3c80` | Restores the writable DSV. | MISSING |
| 57 | 12 | Ghost Transparent | 16 | `0x141c397b0` → `0x141e3b140` | `0x1451e3c68` | Ghost-object renderer, transparent. | MISSING |
| 58 | 13 | Misc (Arrows etc.) | 20 | `0x141c397c0` → `0x141ecf6c0` | `0x1451e3cb0` | Misc renderer, transparent overlay. | MISSING |
| 59 | 14 | Transparent Debug | 15 | `0x141c397d0` | `0x1451e3c98` | Debug renderer group 1 + `FUN_141ccd200(p)`. | MISSING |
| 60 | 15 | BorderLine | 19 | `0x141c39800` → `0x141c74a10` | `0x1451e3cd8` | Build/session border outlines; iterates two lists at `DAT_1462bc6d0+0x98..+0xa8` and `+0xb0..+0xb8`. | MISSING |
| 61 | 16 | Undiscovered | 23 | `0x141c39810` → `0x141df23b0` | `0x1451e3cc8` | Fog-of-war / undiscovered-area overlay (`CUndiscoveredManager`). | MISSING |
| 62 | 17 | Light Lens-Flares | 14 | `0x141c39820` → `0x141e496a0` | `0x1451e3d08` | Screen-space lens flares for light sources. | MISSING |
| 63 | 18 | CloudLayer, Rain & Snow etc. | 21 | `0x141c39830` | `0x1451e3ce8` | Gated on `p+0x10` and `DAT_1462d7748+0x360`; `FUN_141e33860`, `FUN_141e33e60(p)`, `FUN_141e34290(p)`, `FUN_141e34820(p)` = cloud layer, rain, snow. | MISSING |

### 2.12 Pass `1` — Post — 7 records

| # | sub | name | renderer | callback | name string | what it does | ours |
|---:|---:|---|---:|---|---|---|---|
| 64 | 1 | Post Effects | 12 | `0x141c39880` → `0x141ee6030` | `0x1451e3d28` | 1634-byte post chain driven by the compiled `default.pfx` sequence (what that sequence contains: `ENGINE-RENDERER.md` §"Post-processing"). | PARTIAL |
| 65 | 2 | Phoenix | 17 | `0x141c39890` → `0x141ee0ae0` | `0x14504e730` | `CPhoenixRenderer` — the 2D UI/scene-graph renderer (2809 bytes). | MISSING |
| 66 | 3 | **GUI** | 13 | `0x141c398a0` → `0x141e3d590` | `0x14507b7ac` | GUI renderer, in-world GUI before the ImGui layer. | MISSING |
| 67 | 4 | ImGui | 13 | `0x14004ee00` | `0x1451e3d1c` | Callback is a bare `RET 0x0` in this build — nothing is submitted. | MISSING |
| 68 | 5 | Post-GUI Post Effects | 12 | `0x141c398b0` → `0x141ee66a0` | `0x1451e3d58` | Second post chain, run after the GUI records. | MISSING |
| 69 | 6 | Copy Depth After Transparent | 24 | `0x141c398c0` → `0x141dc1d30` | `0x1451e3d38` | Copies depth after the transparent pass (`shadow.fx:CopyDepthAfterTransparent` is the shader side); gated on `DAT_1462bc718+0x204 == 4`. | MISSING |
| 70 | 7 | Copy SSR Source Targets | 14 | `0x141c398d0` → `0x141e4aa90(*(DAT_1462bc798+0x70))` | `0x1451e3d98` | Copies the SSR input targets (`posteffect_ssr.fx` source side). | MISSING |

### 2.13 Per-pass totals

| pass id | pass name | registration sites | runtime records |
|---:|---|---:|---:|
| `0xe` | Dynamic vegetation generation | 1 | 1 |
| `0xb` | Z Pre-Pass | 6 | 6 |
| `0xd` | SDSM Screen-Space Analysis | 1 | 1 |
| `9` | Wave Particles | 1 | 1 |
| `0xa` | SSR | 3 | 3 |
| `0x12` | Compute (FFT / waves / SSAO) | 3 | 3 |
| `4..7` | Shadow cascades | 7 | 28 |
| `8` | Reflections | 5 | 5 |
| `2` | Opaque (sky = 13) | 17 | 17 |
| `0x10` | Ocean | 1 | 1 |
| `3` | Transparent | 18 | 18 |
| `1` | Post | 7 | 7 |
| | **total** | **70** | **91** |

---

## 3. Renderer index map (inferred from the pass names)

`rendererIdx` is proven to index the 26 renderer slots (`engine + 0x230 + idx*8` in `RegisterPass`).
What each slot *is* is **inferred** from the union of names registered against it, and corroborated
where the engine's own class list has a matching class. Slot 6 is never used.

| idx | inferred renderer | registered for | corroboration |
|---:|---|---|---|
| 0 | Models | Models, all Z-Pre/Shadow/Reflection/Transparent model draws | — |
| 1 | Terrain | Terrain (Z Pre-Pass), Terrain Shadow, Terrain Reflection, Terrain (opaque) | — |
| 2 | Props | Props (Z Pre-Pass / Shadow / Reflection / Opaque / Transparent) | — |
| 3 | Streets | Streets (Z Pre-Pass / opaque) | — |
| 4 | Decals | Decals (Z Pre-Pass / before / after Streets) | — |
| 5 | Cloth | Cloth (Z Pre-Pass / Shadow / Reflection / Opaque / Transparent) | `rd3d::CClothRenderer` |
| 6 | — | **nothing** | — |
| 7 | SSAO | SSAO | — |
| 8 | Water / Ocean | Water FFT, Physical waves, Ocean water rendering, Render Water Effects | `water_ocean.fx` |
| 9 | Inland water | Inland Water SSR, Render Inland Waters | — |
| 10 | Particles | Wave Particles, Particle Reflection, Early Particles, Particles After Transparent | `rd3d::CParticleRenderer` |
| 11 | Sky | Sky (after opaque) | `sky.fx` |
| 12 | Framebuffer copy / post | Copy Default, Bind/Unbind ReadOnly Depth, Post Effects, Post-GUI Post Effects | — |
| 13 | GUI | GUI, ImGui | — |
| 14 | Light volumes / flares | Transparent Light Volumes, Light Lens-Flares, Copy SSR Source Targets | — |
| 15 | Debug | Debug, Transparent Debug | — |
| 16 | Ghost objects | Ghost Shadows, Opaque Ghost Effects, Ghost Transparent | `rd3d::CGhostObject` |
| 17 | Phoenix (UI) | Phoenix | `rd3d::CPhoenixRenderer` |
| 18 | Physics objects | Physics (Shadow / Opaque / Transparent) | — |
| 19 | Border lines | BorderLine | — |
| 20 | Misc (arrows, routes) | Opaque Arrows, Misc (Arrows etc.) | `rd3d::CMiscRenderer` |
| 21 | Environment / weather | Transparent Environment, CloudLayer Rain & Snow | — |
| 22 | Underwater | Underwater | — |
| 23 | Undiscovered | Undiscovered | `rd3d::CUndiscoveredManager` |
| 24 | SDSM / depth copy | SDSM Screen-Space Analysis, Copy Depth After Transparent | — |
| 25 | Distance cluster (LOD) | Distance Cluster | — |

Six slots are corroborated by a class name the engine itself logs. The rest are inference and are
labelled as such; nothing here is used as a value anywhere.

---

## 4. Pass execution order

`RegisterPasses` registers in this order: `0xe → 0xb → 0xd → 9 → 0xa → 0x12 → 4,5,6,7 → 8 → 2 → 0x10
→ 3 → 1`.

That is also the serial execution order, because `FUN_141c37c30` builds the serial id vector as
`0, 14, 11, 13, 9, 10, 18, 4, 5, 6, 7, 8, 2, 16, 3, 1` (`ENGINE-PRIORITY.md` §4) — the same sequence
with the base pass `0` in front. So **registration order == render order**, and the table in §2 can be
read top to bottom as one frame.

In the parallel mode the passes are split across 5 contexts (`ENGINE-PRIORITY.md` §3):

| context | passes, in order |
|---|---|
| `ctx[0]` main thread | 10 (SSR), 8 (Reflections), 9 (Wave Particles), 1 (Post) |
| `ctx[2]` worker | 2 (Opaque) |
| `ctx[3]` worker | 14 (Veg), 18 (Compute), 16 (Ocean), 3 (Transparent) |
| `ctx[4]` worker | 13 (SDSM), 11 (Z Pre-Pass) |
| `ctx[5]` worker | 4, 5, 6, 7 (shadow cascades) |

Within a context the vector order holds. **Cross-context GPU ordering is UNKNOWN** — the four jobs are
submitted and waited on, but no fence order between them is documented, and `ctx[2]` (opaque) running
concurrently with `ctx[4]` (Z pre-pass) would be a depth-order violation if it were truly
unsynchronised. Not investigated here; recorded as open.

---

## 5. What our viewer implements today

`src/IslandEditor.Viewer/Rendering/Dx12Viewer.cs`: one command list, a 2048² shadow depth map, one colour
target plus a depth buffer, and **no scene prepass** — the main depth is written for the first time by
the terrain draw.

| viewer step | line | engine equivalent | status |
|---|---:|---|---|
| `DrawShadowPass` (terrain + props, one partition) | `6573` | passes 4-7 #16 `"Terrain Shadow"` / #22 `"Props Shadow"` | PARTIAL — one 2048² partition, depth-only; no cascades, no SDSM, no cloth/physics/ghost/model casters |
| terrain draw (chunked, frustum-culled) | `6748-6756` | pass 2 #1 `"Terrain"` | PARTIAL — terrain only; the engine's record also issues the props and models scene-group draws |
| `DrawProps` | `6768` | pass 2 #7 `"Props"` | PARTIAL — no AO, no reflection |
| `DrawFailureMarkers` | `6774` | pass 2 #5 `"Debug"` / #16 `"Opaque Arrows"` | viewer-only diagnostic, not an engine pass |
| `DrawSky` | `6780` | pass 2 #13 `"Sky (after opaque)"` | PARTIAL — `sky.fx` port with `cbScattering` and the sparse cloud box + night sky box; the dense cloud box has no shipped texture |
| water quad | `6795-6820` | pass `0x10` #1 `"Ocean water rendering"` | PARTIAL — flat quad, no FFT, no refraction, no reflection |
| `DrawPostEffects` (bright, 4 blurs, combine) | `6828` | pass 1 #1 `"Post Effects"` | PARTIAL — the six-draw bloom chain plus tone map, dither, gamma and LUT; no AA, no DOF, no SSR |
| `DrawTextOverlay` | `6833` | pass 1 #3/#4 (GUI/ImGui) | viewer-only |

Counts: **0 of 70 fully implemented, 7 partially (`#16`, `#22`, `#28`, `#34`, `#40`, `#45`, `#64`),
63 missing.**

Two records need no work at all: `#1 "Dynamic vegetation generation"` and `#67 "ImGui"` register the
callback `0x14004ee00`, which disassembles to a single `RET 0x0`. Whatever those two passes do in
another build, in this one they submit nothing.

---

## 6. Corrections this inventory makes to existing docs

| doc | claim | what the table says |
|---|---|---|
| `ENGINE-PRIORITY.md:99` | record layout `u8 rendererIdx @+0, callback @+8, arg @+0x10, name @+0x18` | confirmed (`0x141c3d9f0`), and `arg` is the per-renderer pass object from renderer `vtable+0x80` |
| `ENGINE-PRIORITY.md:93` | pass-list count from `engine+0x318..+0x320` | the *record* vectors are at `+0x318`; the *pass object* vector that bounds `passId` is at `+0x348..+0x350` (`0x141c3d9f0`) |

This file is the correction record.

---

## 7. The roadmap: highest-value missing passes, in render order

Each entry: what it is, the exact registration to read, and why the island viewer needs it.
"Doc" says whether a doc already covers the pass — so the work is implementation, not discovery.

### 7.1 `#2-#7` — Z Pre-Pass (pass `0xb`) — **first**

* Registration `0x141c389b0` entries 2-7; callbacks `0x141de4180`, `0x141dcb800(p,1)`, `0x141ccdf00`,
  `0x141ed5410`, `0x141ed5e10`, `0x141f07ce0`.
* Draws the same geometry as the opaque pass with **different draw-mode integers** — the opaque
  record uses 2/0/1, the prepass record uses 6/5/5 (literal in the disassembly; the mode→technique
  mapping is UNKNOWN, §8).
* Why: the pass name and the shipped `TerrainNormalsDepth` techniques say it is the depth/normal
  prepass that everything else reads. SSAO, SSR, the shadow analysis and every transparent sort need
  that buffer. Nothing in the viewer has a prepass today, so this unblocks three later passes at once.
  (What it actually binds is not dumped — §8 — so treat "depth+normal" as the shader-side reading.)
* Doc: **none**. `ENGINE-SHADOW-PASS.md` covers the shadow passes, not this one. The shipped
  `terrain.fxh` techniques `TerrainNormalsDepth` / `TerrainNormalsDepthDetailed` (`RTT_NORMALS`) are
  the shader side and are named in `ENGINE-RENDERER.md:215`, but no doc says what the pass writes.

### 7.2 `#16-#22` — shadow cascades (passes `4..7`) — partially implemented

* 7 records × 4 cascades; `0x141c39400` … `0x141c394d0`.
* Doc: `ENGINE-SHADOWS.md`, `ENGINE-SHADOW-PASS.md` (matrices, cascade splits, `cLastFrameBlend`).
* Why: the viewer draws one 2048² partition with terrain and props as depth-only casters
  (`Dx12Viewer.cs:6573`). The four cascades, SDSM and the cloth/physics/ghost/model casters are the
  gap.

### 7.3 `#23-#27` — Reflections (pass `8`) — **not covered**

* `0x141c394e0` … `0x141c39540`; renderer indices 0, 2, 1, 5, 10.
* Why: the ocean pass (`#45`) reads `cReflectionColorMap` / `cReflectionDepthMap`
  (`constants_water.fxh`, `ENGINE-WATER.md`); without pass 8 those maps do not exist and the water can
  only ever be a flat colour. Note it is not just the water plane: the five records are the model,
  props, terrain, cloth and particle renderers plus two scene-group draws — the whole scene is
  re-rendered into the reflection target.
* Doc: the water side is covered (`ENGINE-WATER.md`, `ENGINE-WATER-IMPL.md`); the **pass itself** —
  target format, the mirror plane, the oblique clip — has no doc.

### 7.4 `#15` — SSAO (record 3 of pass `0x12`) — **not covered**

* `0x141c393f0` → `0x141dc28d0` (1805 bytes), renderer index 7, string `"SSAO"` at `0x1451e3ee8`.
* Why: `DISABLE_SSAO_SAMPLING` and `cSunAO` are already in our prop/terrain shading docs
  (`ENGINE-PROP-SHADING.md:836`, `ENGINE-SHADOWS.md:485`) as terms we are forced to fake. This pass is
  what feeds them.
* Doc: **none** — SSAO appears only as a shader flag. The shader exists
  (`data/shaders/fx/ambient_ssao.fx`, `FORMAT-INVENTORY.md:46`) and is the reference.
* Note: it is a **compute** pass, so it also forces the viewer to gain a compute queue.

### 7.5 `#13`, `#14`, `#45`, `#46`, `#53` — the water passes — documented, not implemented

* FFT `0x141d1a1b0`, physical waves `0x141ec5540`, ocean `0x141d1a460`, inland `0x141e42270`,
  water effects `0x141d1ba30`.
* Doc: `ENGINE-WATER.md`, `ENGINE-WATER-IMPL.md`, `ENGINE-RENDERER.md` §"Water pipeline".
* Why: our water is a flat quad. Ordering matters: the FFT (compute, `#13`) runs before opaque, the
  surface (`#45`) after the sky, the effects (`#53`) inside transparent.

### 7.6 `#44` + `#69` — `Copy Default` / `Copy Depth After Transparent` — **not covered**

* `0x141c396e0` → `0x141ee68f0`; `0x141c398c0` → `0x141dc1d30`.
* Why: these are the copy passes whose targets the water refraction and the post chain read (the water
  side is in `ENGINE-WATER.md`). They are one-line passes in the engine and cheap for us, and without
  them the water pass has nothing to refract.

### 7.7 `#46-#63` — the transparent pass (`3`) — **not covered**

* 18 records, in the order listed in §2.11. The interesting structure is not the draws but the two
  bracket records `#52 Bind ReadOnly Depth` / `#56 Unbind ReadOnly Depth` (`0x141ee6af0` /
  `0x141d9ee30`) and the ordering constraint that `#41 "Transparent Models before Water"` sits in the
  **opaque** pass, before the sky.
* Why: sorting, depth-read-only semantics, and the fact that `#46 "Render Inland Waters"` precedes the
  ocean in a *different* pass are all things that will be re-derived wrongly if they are not written
  down. `ENGINE-WATER.md` covers inland water's shading, not the pass ordering.
* Doc: partial (water only).

### 7.8 `#64` + `#68` — Post Effects / Post-GUI Post Effects — partially covered

* `0x141c39880` → `0x141ee6030` (1634 bytes) and `0x141c398b0` → `0x141ee66a0`.
* The viewer implements the bloom chain — Bright + 4 blurs + BloomCombineAA, six draws
  (`Dx12Viewer.cs:1124-1133`) — and the combine's tone map, dither and LUT. Still missing inside the
  post sequence: AA, DOF, god rays, motion blur, vignette, colorize, CAS, SSR (`posteffect_ssr.fx`).
* Doc: `ENGINE-POST-CONSTANTS.md` covers the four constants and the pass order;
  `ENGINE-ATMOSPHERE.md` §4.1 covers the chain; **no doc maps each `default.pfx` line to a pass**.

### 7.9 `#8` — SDSM Screen-Space Analysis — documented, not implemented

* `0x141c39380` → `0x141dc1350` (2518 bytes), renderer 24, runs in the *same context as the Z
  pre-pass*, before the cascades.
* Doc: `ENGINE-SHADOWS.md` (SDSM), `ENGINE-SHADOW-PASS.md`.

### 7.10 Two things that are **not** passes — checked, so they stop being expected

* **LOD / culling.** There is no LOD or cull pass among the 70. Culling happens inside the per-renderer
  scene-graph walk (`FUN_141de4c10` walks the container at `DAT_1462bc670 + group*0x10` and calls
  `FUN_141de4da0` per node). The nearest thing to an LOD pass is `#36 "Distance Cluster"`
  (`0x141cd48a0`, renderer 25). Streaming/LOD *priority* is `ENGINE-PRIORITY.md` §7 and is not a pass.
  Scan: all 70 name strings were read (§1.2); none contains "LOD" or "cull", and "Cluster" occurs only
  in #36.
* **Terrain bake / splat.** There is no bake pass and no splat pass among the 70. The terrain is drawn
  by `#28 "Terrain"` (draw-mode 1) and the splat lives inside the shipped `terrain.fxh` technique
  (`ENGINE-TERRAIN-SURFACE.md`; `docs/anno1800/engine/TERRAIN-BAKE.md` is the CPU-side page bake). Scan: the same 70
  strings; none contains "bake" or "splat".

---

## 8. UNKNOWN — what this inventory did not settle

* **Which effect technique each draw-mode selects.** `mode` is a small integer passed to the renderer's
  draw (`FUN_141de4c10(p, group, mode)` → `FUN_141de4da0`). The integers are literal — the opaque
  record uses 2/0/1, the Z pre-pass records 6/5/5/1, the terrain-shadow record 4/3 — but the mapping
  `mode → effect technique` is not decoded, and the same integer means different things per renderer
  (2 is used by the props prepass, by the model SSR draw and by the cut-out shadow). The renderer's
  `vtable+0x80` pass object is where to look next.
* **What each pass binds as render targets.** No RT format or attachment list was dumped. This is the
  next step for §7.1 and §7.3 and is the reason those rows say "not covered" rather than "documented".
* **Cross-context GPU ordering** in the parallel path (§4).
* **Whether the 3 x DATA references to `RegisterPass` (`0x145b002bc`, `0x145b002f8`, `0x159b2b8b4`)
  are only unwind records.** They sit outside `.text` and were not decompiled; the claim rests on their
  addresses, not on their contents.
* **Renderer slot 6.** No pass record uses it. Whether it is created at all is not established.
