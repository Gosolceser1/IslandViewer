# Terrain effect defines — binary evidence

Game: 1800        Topic: engine
Status: current
Last verified: 2026-11-05 (mtime)
Supersedes: -        Superseded by: -

Scope: what defines `data/shaders/fx/terrain.fx` is compiled with, and whether
`USE_COMPLEX_LIGHTING` / `SHADER_QUALITY` reach it. Every claim below is an address plus the
instruction that proves it, taken from `ghproj_anim` / `Anno1800.exe` with
`tools\annore\ghidra.ps1 py-query` (PyGhidra session, project never written).

Inference is labelled **inferred**. Things I could not prove are in §7.

---

## 0. The define model (established by the instructions below)

Two levels of define list, one manager object.

**Shader manager** — global pointer `DAT_1462bc728`; written only by `FUN_141e97670` and
`FUN_141e97b50` (Ghidra lists exactly two WRITE refs):

```
0x141e9790b  MOV qword ptr [0x1462bc728],RAX      ; FUN_141e97670
0x141e97b74  MOV qword ptr [0x1462bc728],RAX      ; FUN_141e97b50
```

| manager field | meaning | proof |
|---|---|---|
| `+0x58` | pointer to a `std::vector` of 0x40-byte `{std::string name, std::string value}` pairs — the **global define list** | `0x141e78f3a MOV RAX,[0x1462bc728]` / `0x141e78f41 MOV RCX,[RAX+0x58]` / `0x141e78f53 SUB RDI,RSI` / `0x141e78f56 SAR RDI,0x6` (stride 0x40) |
| `+0x180` | "defines changed" byte, set before notifying | `0x141e7908c MOV byte ptr [R13+0x180],0x1` |
| `+0x188` | array of 3 effect pointers (one per terrain variant) | `0x141da5a0f MOV qword ptr [RDI+R12*0x8+0x188],R13` |

**Effect object** — 0x170 bytes, allocated and constructed by `FUN_141cdc110`:

```
0x141e9bbd1  MOV ECX,0x170
0x141e9bbd6  CALL 0x1443d5968          ; operator new
0x141e9bbe3  CALL 0x141cdc110          ; ctor
```

| effect field | meaning | proof |
|---|---|---|
| `+0x88` | copy of the **global** define list (manager `+0x58`) | `0x141e9bc11 MOV RDX,[RSI+0x58]` → `0x141e9bc2f CALL 0x141cfe320` (copy to temp) → `0x141e9bc8b LEA RCX,[RBX+0x88]` → `0x141e9bca6 CALL 0x141cfe320` (assign) |
| `+0xa0` | copy of the **per-effect** list handed to `FUN_141e9b9b0` | `0x141e9bc4c CALL 0x141f2a370` (from `param_4`) → `0x141e9bcab LEA RCX,[RBX+0xa0]` → `0x141e9bcc6 CALL 0x141cfe320` |
| `+0x8` | effect name string | `0x141e9bc64 LEA RCX,[RBX+0x8]` / `0x141e9bc83 CALL 0x14004eec0` |
| `+0x152` | byte from `FUN_141e9b9b0` arg 6 | `0x141e9bc54 MOVZX ECX,byte [RBP+0xb8]` / `0x141e9bc5b MOV [RAX+0x152],CL` |

The same two copies are made on the update path (`param_8 != 0`):
`0x141e9bfb0 MOV RDX,[RSI+0x58]` → `0x141e9bff3 LEA RCX,[RBX+0x88]` → `0x141e9c00e CALL 0x141cfe320`,
then `0x141e9c013 LEA RCX,[RBX+0xa0]` → `0x141e9c02e CALL 0x141cfe320`.

So: **anything placed in manager `+0x58` becomes a define of every effect that is created or
refreshed through `FUN_141e9b9b0`.** That is the mechanism by which a "global" define reaches
`fx/terrain.fx`.

Define-list primitives (all operate on that vector):

| function | behaviour | proof |
|---|---|---|
| `FUN_141db4800` | linear search of the vector by name, returns 1 if present | `0x141db4819 MOV RDI,qword ptr [RCX+0x8]` / `0x141db4823 SAR RDI,0x6` (stride 0x40); decompiled body: `in_EAX = FUN_14004e920(uVar3*0x40+lVar1,param_2); if (in_EAX == 0) return 1;` |
| `FUN_141db46f0` | **insert pair if absent** (append), 0 if already present | `0x141db470b CALL 0x141db4800` / `0x141db4710 TEST AL,AL` / `0x141db4712 JNZ 0x141db47e5` (present → return 0), else append via `FUN_141e0d800` / `0x141c37080` |
| `FUN_141e99930` | **erase pair by name**, then `(*vtable[0x10])(vec)` | `0x141e99930` body: `FUN_141e11700` (shift-down) then `(**(code **)(*plVar1 + 0x10))(plVar1)` |
| `FUN_141e997c0` | insert name = **decimal string** of a uint (`_itoa_s(v, buf, 50, 10)`) | `0x141e997c0` body: `FUN_1443f1e34(param_3,acStack_50,0x32,10,0)` |
| `FUN_141cf18f0` / `FUN_141cb03f0` | append one 0x40-byte element (name + empty value) | `0x141cf18f0` / `0x141cb03f0` bodies (`pppuVar1[3]=0xf`, `*(byte*)pppuVar1=0`, `param_1[1] += 0x40`) |

---

## 1. What is `FUN_141e78ef0`? — global settings→define sync, not per-effect

```
0x141e78ef0 — FUN_141e78ef0 (1384 bytes, body 0x141e78ef0..0x141e79457)
```

It is **not** a per-effect builder. It reads three bytes of `CEngineSettings` and adds/removes
three entries of the manager's **global** define list.

`CEngineSettings` = `DAT_1462bc5e8`:

```
0x141c34fa2  MOV qword ptr [0x1462bc5e8],RDI     ; ctor FUN_141c34cd0 stores the singleton
0x141e78f15  MOV RAX,qword ptr [0x1462bc5e8]     ; FUN_141e78ef0 reads it
```

Structure of one block (DISABLE_CLUSTERED_SHADING), decompiled and confirmed by disassembly:

```
0x141e78f23  CMP byte ptr [RAX + 0xe8],R14B     ; R14B = 0
0x141e78f2a  JZ 0x141e78fbe                     ; flag == 0 -> the "insert" path
...
0x141e78f89  JZ 0x141e790c9                     ; (not found -> skip)
0x141e78fab  CALL 0x141e99930                   ; found -> REMOVE
0x141e790a0  CALL 0x141db46f0                   ; not found -> INSERT (value = 0x14504cb43 = "")
```

**Callers: none.** The address has no code reference at all; the only reference is a data word:

```
0x145207e90 = 0x0000000141e78ef0   (.rdata, ref type DATA)
```

That slot sits in a dispatch table of shader-manager functions — the neighbouring slots are
`0x145207e58 FUN_141e78ed0`, `0x145207e78 FUN_141e794b0`, `0x145207ea0 FUN_141e79460`,
`0x145207eb0 FUN_141e76e80`. **Inferred:** it is invoked indirectly as a settings/state-change
callback; the exact table index that selects it was not determined (§7).

Which effects are affected: every effect registered or refreshed through `FUN_141e9b9b0`
(Ghidra lists ~65 call sites, including the terrain registrar at `0x141da62a5`). There is no
per-effect filter anywhere in `FUN_141e78ef0`.

---

## 2. Does `fx/terrain.fx` get `USE_COMPLEX_LIGHTING`? — yes, through the global list

### 2a. Callers of the terrain registrar

`FUN_141da5990` is called from exactly three places:

| call site | caller |
|---|---|
| `0x141c647e7` | `FUN_141c647c0` |
| `0x141da4ff5` | `FUN_141da4f80` |
| `0x141da5795` | `FUN_141da5770` |

All three loop the three terrain variants (`do { FUN_141da5990(obj, i); i++ } while (i < 3);`).

- `FUN_141c647c0` first writes the terrain object's config dwords, then re-registers:
  `*(undefined4*)(DAT_1462bc670+0x28) = *param_2; ... +0x2c = param_2[1]; +0x30 = param_2[2]; +0x34 = param_2[3];`
- `FUN_141da4f80` additionally registers the include `L"data/shaders/include/constants_terrain.fxh"`
  as its own effect (`0x141da4ff5` is the first of its two `FUN_141e9b9b0`/`FUN_141da5990` pairs).
- `FUN_141da5770` re-registers only when a settings dirty bit is set:
  `if ((*(byte *)(DAT_1462bc5e8 + 0x1b0) & 0x20) != 0)`.

### 2b. The path does **not** call `FUN_141e78ef0`

`FUN_141e78ef0` has zero call xrefs (§1), so no terrain path can call it. The connection is the
shared vector:

```
0x141da62a5  CALL 0x141e9b9b0        ; terrain registrar -> effect get/create, arg1 = DAT_1462bc728
0x141e9bc11  MOV RDX,qword ptr [RSI+0x58]   ; RSI = manager -> global define vector
0x141e9bc8b  LEA RCX,[RBX+0x88]             ; RBX = effect
0x141e9bca6  CALL 0x141cfe320               ; effect->defines := copy of manager global list
```

`FUN_141da5990` itself passes `DAT_1462bc728` as arg 1:

```
0x141da629e  MOV RCX,qword ptr [0x1462bc728]
0x141da62a5  CALL 0x141e9b9b0
```

(decompiled: `FUN_141e9b9b0(DAT_1462bc728, ...)`)

**Answer:** `fx/terrain.fx` inherits `USE_COMPLEX_LIGHTING` iff the global list contains it at the
moment the effect is created/refreshed, i.e. iff `CEngineSettings+0xea != 0` (§5). It is never
added by the terrain registrar itself.

Note: the string that `FUN_141e9b9b0` builds and hands to `FUN_141f78140` (decompiled line
`uVar26 = FUN_141f78140(DAT_1462da2d8,pplVar11,plVar22,uVar25,*plVar18,param_6 + 0x10 | 2,0);`,
built by `0x141e9ba4e CALL 0x141db4870`) contains only the effect name, an empty default and the
**per-effect** `KEY=VALUE` pairs joined by `;` (`0x1450ca1f8 = "|"`, `0x1451eb9d0 = ";"`,
`0x14506c774 = "="`). The global list is *not* part of that string — it stays on the effect object
at `+0x88`.

---

## 3. `FUN_141da5990` — defines in emission order

`param_1` (RDI) = terrain object, `param_2` (R12/lVar6) = variant index 0..2,
R14 = `CEngineSettings` (`0x141da5a17 MOV R14,qword ptr [0x1462bc5e8]`).

| # | define | value | condition | evidence |
|---|---|---|---|---|
| 1 | `TERRAIN_BAKED_TEX_SIZE` | `512` (decimal, from `dword 0x1451fd3c0 = 0x00000200`) | **unconditional** | `0x141da5a2a LEA R9,[0x1451fd3c0]` / `0x141da5a31 LEA R8,[0x145200718]` / `0x141da5a40 CALL 0x141e09d10`; value formatted by `FUN_141e09c60` → `FUN_140050d00(param_2+4,&DAT_1451e3b3c,"%u")` (`0x1451e3b3c = "%u"`) |
| 2 | `DIFFUSE_ENABLED` | empty | `terrain+0x29 != 0` **and** `feature != 0` | `0x141da5a5a CMP byte ptr [RDI+0x29],0x0` / `0x141da5a5e JZ` / `0x141da5a64 TEST AL,AL` / `0x141da5a66 JZ`; name `0x1451eac70` |
| 3 | `BUMP_ENABLED` | empty | `settings+0x174 != 0` **and** `feature != 0` | `0x141da5b07 CMP byte ptr [R14+0x174],0x0` / `0x141da5b0f JZ` / `0x141da5b15 TEST SIL,SIL`; name `0x145200778` |
| 4 | `NORMAL_ENABLED` | empty | `terrain+0x2a != 0` **and** `settings+0x175 != 0` **and** `feature != 0` | `0x141da5bb5 CMP [RDI+0x2a]` / `0x141da5bbf CMP [R14+0x175]` / `0x141da5bcd TEST SIL,SIL`; name `0x1451ec8f0` |
| 5 | `PARALLAX_ENABLED` | empty | `terrain+0x2b` **and** `settings+0x176` **and** `feature` | `0x141da5c6d CMP [RDI+0x2b]` / `0x141da5c77 CMP [R14+0x176]` / `0x141da5c85 TEST SIL,SIL`; name `0x145200760` |
| 6 | `SELF_SHADOWING_ENABLED` | empty | `terrain+0x2c` **and** `settings+0x177` **and** `feature` | `0x141da5d25 CMP [RDI+0x2c]` / `0x141da5d2f CMP [R14+0x177]` / `0x141da5d3d TEST SIL,SIL`; name `0x145200748` |
| 7 | `TINT_MAP_ENABLED` | empty | `terrain+0x2d != 0` only | `0x141da5ddd CMP byte ptr [RDI+0x2d],0x0` / `0x141da5de1 JZ`; name `0x145200730` |
| 8 | `GRIT_ENABLED` | empty | `terrain+0x2e != 0` only | `0x141da5e7e CMP byte ptr [RDI+0x2e],0x0` / `0x141da5e82 JZ`; name `0x1452007d0` |
| 9 | `CAVITY_MAP_ENBLED` (sic, engine spelling) | empty | `terrain+0x2f` **and** `settings+0x178` | `0x141da5f1f CMP [RDI+0x2f]` / `0x141da5f29 CMP [R14+0x178]`; name `0x1452007b8` |
| 10 | `DISABLE_CLUSTERED_SHADING` | empty | `terrain+0x30 == 0` (**inverted**) | `0x141da5fce CMP byte ptr [RDI+0x30],0x0` / `0x141da5fd2 JNZ 0x141da606f` (skips when non-zero); name `0x145200798` |
| 11 | `SHOW_WIREFRAME` | empty | `terrain+0x31 != 0` | `0x141da606f CMP byte ptr [RDI+0x31],0x0` / `0x141da6073 JZ`; name `0x145200788` |
| 12 | `SHOW_TERRAIN_SLOPES` | empty | `terrain+0x32 != 0` | `0x141da6110 CMP byte ptr [RDI+0x32],0x0` / `0x141da6114 JZ`; name `0x145200258` |
| 13 | `SHOW_TERRAIN_ELEVATION` | empty | `terrain+0x33 != 0` | `0x141da61b1 CMP byte ptr [RDI+0x33],0x0` / `0x141da61b5 JZ`; name `0x145200240` |
| 14 | `USE_FACE_NORMALS` | empty | `terrain+0x34 != 0` | `0x141da6247 CMP byte ptr [RDI+0x34],0x0` / `0x141da624b JZ` / `0x141da6258 CALL 0x141cb03f0`; name `0x145200228` |

`feature` = the result of one virtual call, made once before the list:

```
0x141da5a45  MOV RCX,qword ptr [0x1462bc5e0]    ; render-engine object
0x141da5a4c  MOV RAX,qword ptr [RCX]            ; vtable
0x141da5a51  CALL qword ptr [RAX + 0x80]        ; AL = feature flag
0x141da5a57  MOVZX ESI,AL
```

The vtable slot `+0x80` was **not** resolved to a concrete function (§7). The decompiler names it
`cVar3`; it gates exactly the five defines 2–6.

Then the effect name and the call:

```
0x141da625d  LEA RDX,[0x1451f56f0]              ; {terrain.fx, terrain_arctic.fx, terrain_africa.fx}
0x141da6264  MOV RDX,qword ptr [RDX + R12*0x8]  ; variant name
0x141da626c  CALL 0x140051850                   ; build string
0x141da62a5  CALL 0x141e9b9b0                   ; get/create effect + copy global defines
```

**No `SHADER_QUALITY`, no `USE_COMPLEX_LIGHTING`, no `HDR_ENABLED` is emitted by this function.**

Origin of the `terrain+0x29 .. +0x34` bytes: `FUN_141c647c0` copies four dwords from its argument
block into `+0x28/+0x2c/+0x30/+0x34`, so those twelve flags are bytes 1..12 of the sixteen bytes
supplied by `param_2[0..3]` (proof in §2a). Their individual meanings are not established (§7).

---

## 4. Global defines — `FUN_141e78ef0` (and the sibling that owns `SHADER_QUALITY`)

### 4a. `FUN_141e78ef0` — three defines, each toggled

All three insert with the **empty string** (`0x14504cb43`, a lone `00` byte — verified by hexdump
of `0x14504cb43`).

| define | literal | defined when | add / remove instructions |
|---|---|---|---|
| `DISABLE_CLUSTERED_SHADING` | `0x145200798` | `CEngineSettings+0xe8 == 0` | `0x141e78f23 CMP byte ptr [RAX+0xe8],R14B` / `0x141e78f2a JZ 0x141e78fbe`; insert `0x141e790a0 CALL 0x141db46f0`; remove `0x141e78fab CALL 0x141e99930` |
| `HDR_ENABLED` | `0x14520ade8` | `CEngineSettings+0xe9 != 0` | `0x141e790db CMP byte ptr [RAX+0xe9],0x0` / `0x141e790e2 JZ 0x141e791f0`; insert `0x141e791c0 CALL 0x141db46f0`; remove `0x141e7926b CALL 0x141e99930` |
| `USE_COMPLEX_LIGHTING` | `0x14520adf8` | `CEngineSettings+0xea != 0` | `0x141e7928f CMP byte ptr [RAX+0xea],0x0` / `0x141e79296 JZ 0x141e793a0`; insert `0x141e79370 CALL 0x141db46f0`; remove `0x141e79417 CALL 0x141e99930` |

Polarity is read off the branch targets, not the decompiler's `bVar`:

- `0xe8`: `JZ` → `0x141e78fbe`, where a *found* name leaves `BL=0` (`0x141e791e2 XOR BL,BL`) and a
  *missing* name leaves `BL=1` (`0x141e79010 MOV BL,0x1`); `0x141e7901d JZ 0x141e790c9` skips when
  found, so the insert at `0x141e790a0` runs when **missing** → *defined iff flag == 0*.
- `0xe9`: `JZ` → `0x141e791f0`, `0x141e79240 XOR BL,BL` on missing, `0x141e7924d JZ 0x141e7927d`
  skips when missing → the `FUN_141e99930` at `0x141e7926b` runs when **found** → *removed iff
  flag == 0*, i.e. *defined iff flag != 0*. The `else` arm inserts at `0x141e791c0` when missing.
- `0xea`: identical shape, `0x141e793ec XOR BL,BL` (missing) / `0x141e793f9 JZ 0x141e79429`
  (skip when missing) → `0x141e79417` removes when found → *defined iff flag != 0*; the `else` arm
  inserts at `0x141e79370`.

### 4b. `FUN_141e98260` — the sibling that owns `SHADER_QUALITY`

Same manager, same vector (`*(longlong*)(param_1+0x58)` at the head of the function), same
`+0x180` dirty byte. Its two call sites pass the manager instance:

- `0x141d2ea42 CALL 0x141e98260` with `RCX=R13`, and `R13` is the object whose `+0x180` is set at
  `0x141d2e9ff MOV byte ptr [R13+0x180],0x1` and whose `+0x58` vector is written at
  `0x141d2ea0f LEA RCX,[RSI+0x8]` / `0x141d2ea13 CALL 0x141db46f0`.
- `0x141d59ad2 CALL 0x141e98260` with `RCX=RBX`, `RBX=RCX` at entry (`0x141d58204 MOV RBX,RCX`);
  this function is the shader-version define builder (`DX_VERSION`, `VS_VERSION`, `HS_VERSION`,
  `DS_VERSION`, `GS_VERSION`, `PS_VERSION`, `FX_VERSION` — see the string refs at
  `0x141d5846c … 0x141d59a3f`).

| define | literal | value | evidence |
|---|---|---|---|
| `RD_FX_VERSION` | `0x14520be80` | `"0_131"` (`"%d_%d"` with 0, 0x83) | `0x141e9840c MOV R9D,0x83` / `0x141e98412 XOR R8D,R8D` / `0x141e98415 LEA RDX,[0x145076d14]("%d_%d")` / `0x141e98420 CALL 0x140050d00` / `0x141e98480 CALL 0x141db46f0` |
| `SHADER_QUALITY` | `0x14520be90` | decimal ASCII of `CEngineSettings+0x68` | `0x141e9871c MOV RAX,[0x1462bc5e8]` / `0x141e98723 MOV EBX,dword ptr [RAX+0x68]` / `0x141e98741 CALL 0x141e997c0` (→ `_itoa_s(v, buf, 0x32, 10)`) |
| `SHADER_AA_SAMPLES` | `0x14520b878` | `1 << min(q, 2)`, `q = CEngineSettings+0x68` | `0x141e98777 MOV ECX,0x2` / `0x141e9877c CMP EBX,ECX` / `0x141e9877e CMOVC ECX,EBX` / `0x141e98786 SHL EBX,CL` |
| `MSAA_ENABLED` | `0x14520b8a0` | empty | `0x141e989ad LEA RDX,[0x14520b8a0]`, then `FUN_141e99930` + `FUN_141e997c0` in the same block |
| `SHADER_LEAN` | `0x14520b820` | empty | `0x141e98c84 LEA RDX,[0x14520b820]` |
| `ENABLE_TOOL_DEBUG_SHADERS` | `0x14520b830` | empty | `0x141e98d40 LEA RDX,[0x14520b830]` |

`SHADER_QUALITY` is only re-added when it is absent or when the settings dirty bit `0x100` of
`CEngineSettings+0x1b0` is set — the same bit the config setter raises when the value changes:
`0x141c3590b OR dword ptr [RBX+0x1b0],0x100` (compare at `0x141c35905 CMP dword ptr [RBX+0x68],R8D`).

---

## 5. Plain answers

**Is `USE_COMPLEX_LIGHTING` defined for `fx/terrain.fx`?**

Not by the terrain registrar (§3). It is a **global** define, present in every effect's `+0x88`
list iff `CEngineSettings+0xea != 0` at creation/refresh time (§2b, §4a).

`CEngineSettings+0xea` is set from one integer, `CEngineSettings+0x50`:

```
0x141c35034  CALL 0x141c35c60            ; thunk -> FUN_14f8db900(CEngineSettings)
0x14f8db933  MOV ECX,dword ptr [RCX + 0x50]
0x14f8db954  TEST ECX,ECX
0x14f8db956  JZ 0x14f8dba1e              ; quality == 0
0x14f8db95c  MOV byte ptr [RDI + 0xea],0x1     ; quality != 0 -> USE_COMPLEX_LIGHTING ON
0x14f8db96c  MOV word ptr [RDI + 0xe8],0x101   ; quality >= 2 -> +0xe8=1, +0xe9=1
0x14f8db9d6  MOV word ptr [RDI + 0xe8],0x100   ; quality == 1 -> +0xe8=0, +0xe9=1
0x14f8dba1e  MOV word ptr [RDI + 0xe8],0x0     ; quality == 0
0x14f8dba27  MOV byte ptr [RDI + 0xea],0x0     ; quality == 0 -> OFF
```

| `CEngineSettings+0x50` | `+0xe8` | `+0xe9` | `+0xea` | `DISABLE_CLUSTERED_SHADING` | `HDR_ENABLED` | `USE_COMPLEX_LIGHTING` |
|---|---|---|---|---|---|---|
| 0 | 0 | 0 | 0 | defined | — | — |
| 1 | 0 | 1 | 1 | defined | defined | defined |
| ≥ 2 | 1 | 1 | 1 | — | defined | defined |

Constructor default: `+0x50 = 0x7fffffff` (`0x141c34d78 MOV dword ptr [RDI+0x50],0x7fffffff`),
therefore immediately after construction the state is the "≥ 2" row and `USE_COMPLEX_LIGHTING`
**is defined**. The config applier overwrites `+0x50` from its argument
(`0x141c35959 MOV dword ptr [RBX+0x50],EAX`, `EAX = [RDI+0x10]` at `0x141c35956`); only a value of
`0` removes the define.

So: **`USE_COMPLEX_LIGHTING` is defined for `fx/terrain.fx` unless the graphics-quality integer
`CEngineSettings+0x50` is 0.** Its value is the empty string, which matches the `.fxo`
`GlobalDefines` observation.

**Is `SHADER_QUALITY` defined, and to what value?**

Yes — by `FUN_141e98260`, globally, for the same reason (it is added to manager `+0x58`, which
every effect copies at `+0x88`). Value = the decimal ASCII of the 32-bit int at
`CEngineSettings+0x68` (`0x141e98723` → `0x141e98741`), not a fixed literal.

- Constructor default: `0x141c34da2 MOV dword ptr [RDI+0x68],0x7fffffff`.
- Config applier: `0x141c3597b MOV dword ptr [RBX+0x68],R8D`, where `R8D` was clamped at
  `0x141c358b3 CMOVLE R8D,dword ptr [RDI+0x28]` against `R8D = 2` (`0x141c35845 MOV R8D,0x2`) —
  i.e. **inferred** `min(config, 2)`, so the steady-state value is one of `0`, `1`, `2`.
  The re-add is triggered by `0x141c3590b OR dword ptr [RBX+0x1b0],0x100`.

I did not observe a runtime value, so the number cannot be stated for a given machine without a
live read; the *emission* is proven, the *value* is the settings field.

---

## 6. Summary table (define → value → evidence)

| define | scope | value | emitted at |
|---|---|---|---|
| `TERRAIN_BAKED_TEX_SIZE` | per-effect (terrain) | `512` | `0x141da5a40 CALL 0x141e09d10`, value `0x1451fd3c0` |
| `DIFFUSE_ENABLED` | per-effect | empty | `0x141da5a85 CALL 0x14004f950` (name `0x1451eac70`) |
| `BUMP_ENABLED` | per-effect | empty | `0x141da5b33` (name `0x145200778`) |
| `NORMAL_ENABLED` | per-effect | empty | `0x141da5beb` (name `0x1451ec8f0`) |
| `PARALLAX_ENABLED` | per-effect | empty | `0x141da5ca3` (name `0x145200760`) |
| `SELF_SHADOWING_ENABLED` | per-effect | empty | `0x141da5d5b` (name `0x145200748`) |
| `TINT_MAP_ENABLED` | per-effect | empty | `0x141da5dfc` (name `0x145200730`) |
| `GRIT_ENABLED` | per-effect | empty | `0x141da5e9d` (name `0x1452007d0`) |
| `CAVITY_MAP_ENBLED` | per-effect | empty | `0x141da5f4c` (name `0x1452007b8`) |
| `DISABLE_CLUSTERED_SHADING` | per-effect **and** global | empty | terrain `0x141da5fed`; global `0x141e78fab` / `0x141e790a0` |
| `SHOW_WIREFRAME` | per-effect | empty | `0x141da608e` (name `0x145200788`) |
| `SHOW_TERRAIN_SLOPES` | per-effect | empty | `0x141da612f` (name `0x145200258`) |
| `SHOW_TERRAIN_ELEVATION` | per-effect | empty | `0x141da61d0` (name `0x145200240`) |
| `USE_FACE_NORMALS` | per-effect | empty | `0x141da6258 CALL 0x141cb03f0` (name `0x145200228`) |
| `HDR_ENABLED` | global | empty | `0x141e7926b` / `0x141e791c0` (name `0x14520ade8`) |
| `USE_COMPLEX_LIGHTING` | global | empty | `0x141e79417` / `0x141e79370` (name `0x14520adf8`) |
| `RD_FX_VERSION` | global | `"0_131"` | `0x141e98420` → `0x141e98480` (name `0x14520be80`) |
| `SHADER_QUALITY` | global | decimal of `settings+0x68` | `0x141e98741 CALL 0x141e997c0` (name `0x14520be90`) |
| `SHADER_AA_SAMPLES` | global | `1 << min(q,2)` | `0x141e98786` (name `0x14520b878`) |
| `MSAA_ENABLED` | global | empty | `0x141e989ad`-region (name `0x14520b8a0`) |
| `SHADER_LEAN` | global | empty | `0x141e98c84` (name `0x14520b820`) |
| `ENABLE_TOOL_DEBUG_SHADERS` | global | empty | `0x141e98d40` (name `0x14520b830`) |

There is no `SHADER_QUALITY` or `USE_COMPLEX_LIGHTING` entry in the terrain registrar's list; both
arrive only through the `+0x88` copy.

---

## 7. Not established (with what was tried)

1. **`FUN_141e78ef0`'s call path.** Zero code xrefs. Its only reference is the data word at
   `0x145207e90`. The containing table's base is not referenced directly: I probed every 8-byte
   address in `0x145207c00..0x145207ef8` for code refs and only found bases at `0x145207c00`,
   `0x145207c98`, `0x145207cb0`, `0x145207cd8`, `0x145207d00`, `0x145207d68`, `0x145207d88`,
   `0x145207da8`, `0x145207dc0`, `0x145207de8`, `0x145207df0`, `0x145207e18`, `0x145207eb0` — none
   of them covers slot `0x145207e90` at an offset I could attribute. The callback's selector is
   therefore **not** identified.
2. **The virtual feature check at `0x141da5a51 CALL qword ptr [RAX+0x80]`.** The object is
   `DAT_1462bc5e0`, which is null in the static image (`MOV qword ptr [0x1462bc5e0]` happens in
   `FUN_141cd0d80` / `FUN_141cd0e30` / `FUN_141cd0ea0` / `FUN_141d1fcd0` / `FUN_141d445f0`), so the
   vtable slot target is a runtime value. I did **not** resolve it. Its effect is known (it gates
   defines 2–6); its semantics are not.
3. **Meaning of `terrain+0x29..+0x34`.** Proven only that `FUN_141c647c0` copies four dwords from
   its argument block into `+0x28/+0x2c/+0x30/+0x34`. Which island/config field feeds it was not
   traced.
4. **`CEngineSettings+0x50` / `+0x68` at the moment the terrain effects are registered.** No live
   read was taken. The state machine in §5 is proven; the instantaneous values are not.
5. **Identity of the manager instance passed to `FUN_141e98260` with `DAT_1462bc728`.** Both callers
   pass an object with the same layout (`+0x58` define vector, `+0x180` dirty byte, `+0x1f9`), and
   the manager is a singleton written once at `0x141e9790b`, but the register chain from that store
   to those two call sites was not followed. **Inferred** to be the same instance.
6. **Whether `settings+0x1b0 & 0x20` (the terrain re-register trigger in `FUN_141da5770`) is
   raised by `FUN_141e78ef0`.** `FUN_141e78ef0` only sets `+0x180`; the `0x20` bit's writer was not
   located. This matters only for *when* a changed global list is re-copied onto an existing
   terrain effect.
7. **`SHADER_QUALITY` appears nowhere in Ghidra's string table** (it is not a defined data item), so
   `xref` on the string returns nothing. It was found by a raw byte scan of every initialised block
   (`.text`, `.xtext`, `.rdata`, `.sdata`, `.text1`, `.data2`, `.data`, … — the full block list) for
   `b"SHADER_QUALITY"`; the single hit is `0x14520be90`. The three references to it are
   `0x141e98517`, `0x141e986f5`, `0x141e98726`, all inside `FUN_141e98260`.
