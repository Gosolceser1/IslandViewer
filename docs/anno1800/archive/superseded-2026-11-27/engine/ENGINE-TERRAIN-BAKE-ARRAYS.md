# The baked terrain texture arrays — creation, slice pool, and the group descriptors

Game: 1800        Topic: engine
Status: current
Last verified: 2026-11-07 (mtime)
Supersedes: -        Superseded by: -

Status: **Q1, Q2 and Q3 of the bake-port hand-off answered at instruction level.** Q1 is answered by a
different create path than the one hypothesised (`group->vt[0x18]` is *not* the array creator). Read in
project `ghproj_bake` (a clone of `ghproj_quick`; sha256 `c323fd6b…`, image base `0x140000000`,
213,155 functions). Bodies are 1-byte stubs in this project, so every decompile below is a
`recover`-then-decompile; every claim carries the instruction that proves it.

**Depth answer (2026-11-07, second pass):** the four arrays are `Texture2DArray`s created by
`0x141eba720` with `DepthOrArraySize` = a memory-budget quotient, `1068` with the shipped
`CEngineSettings` defaults (`0x141c34f17` × `0x141c7210e` ÷ the four per-slice costs). The free-list at
`gpTerrainScene+0x70` is the *same* number: it is filled with `0 … 1067` at creation (§1.5) and
recycled by the page destructor. It is **not** derived from any shipped page table, and it is not a
fixed depth typed anywhere.

> **Operational note for other agents:** `ghproj_anim` is **empty** (`ghproj_anim.rep\idata\~index.dat`
> is 63 bytes, `info` fails with `"/Anno1800.exe" does not exist in the Project`). It must be re-cloned
> from a populated project. `ghproj_quick` is in use by another session; `ghproj_bake` is this one.

---

## 1. The four baked arrays are created by `FUN_141eba720`, not by the RTT group

### 1.1 The chain

```
TerrainMaterialSingletonCtor 0x141eb7040   vtable 0x145206ce0, singleton = DAT_1462bc758
  vt[3] = CreateTerrainMaterialGlobalBindings 0x141eb7590
      pass owner = HeapAllocate(0x228), vtable 0x1451fa2b8, stored at owner+0xc8
      InitTerrainBakingPass(pass)
      CreateTerrainBakingTargetGroups(pass)      -> the 4 bake RTT groups (§3)
      CreateTerrainCompressJob(owner+0xd0)
      FUN_141eba720(owner)                       -> the 4 *array* textures (§1.2)
  vt[0x11] = FUN_141eb8a00 0x141eb8a00           -> on a device-reset flag:
      InitTerrainBakingPass / FUN_141de9a60 / CreateTerrainBakingTargetGroups
      func_0x141eb9e90 / FUN_141ebab10 / FUN_141eba720
```

`FUN_141eba720(longlong singleton)` is the array (re)builder:

| step | instruction / decompiled line |
|---|---|
| free the four old arrays | `FUN_141e0ec20(param_1 + 0x50)` (`0x141eba720`+0x?) |
| clear the free-slice vector | `*(param_1+0x78) = *(param_1+0x70)` |
| 4 iterations | `lVar13 = 4`, loop `while (uVar12 < 4)` |
| per-array byte cost | `iVar6 = FUN_141ebc8b0(&desc); uVar14 += iVar6;` |
| slice count | `uVar4 = (u32)((float)*(u32*)(DAT_1462bc5e8+0x164) * *(float*)(DAT_1462bc5e8+0xb0)) / (u64)uVar14` |
| write it into the descriptor | **`0x141eba8d0  MOV word ptr [R14 + 0x12],R13W`** |
| create each texture | `0x141eba8d8 LEA RDX,[0x14520d8b8]` (name literal) → `FUN_141ebdc40(DAT_1462bc750, &desc, name, 0)` |
| store into the singleton | `*(longlong *)(param_1 + 0x50 + i*8) = texture` (decompiled as `param_1 + -0x1451fa240 + puVar11`, and `-0x1451fa240 + 0x1451fa290 = 0x50`) |
| fill the free-slice pool | `do { push(uVar10); uVar10++; } while (uVar10 < uVar12)` with `uVar12 = (uint)uVar4` |

### 1.2 The descriptor of a baked array — `FUN_141ebdc40` / `FUN_141ebc8b0`

`FUN_141eba720` builds one descriptor per array and both the cost estimator and the creator read it:

| descriptor offset | value written | written by | read by |
|---|---|---|---|
| `+0x00` | `3` | `MOV dword [puVar9],3` | `FUN_141ebc8b0` `switch (*param_2)` — 3 = 2D |
| `+0x04` | `0` | `MOV dword [puVar9+4],0` | `FUN_141ebdc40`: `if (*(int*)(desc+4) == 2)` binds the extra root slot |
| `+0x08` | `0x21` (Diff/Spec/Normal), `0x27` (Height) | `MOV [puVar9+8],uStack_100` | `FUN_141ebc8b0` final line: `* (&UNK_1451ebe70)[desc[2]]` = per-format size factor |
| `+0x0c` | `width \| height<<16`: `0x200_0200` (512²) for Diff/Spec, `0x100_0100` (256²) for Height/Normal | `MOV [puVar9+0xc],uStack_fc` | `FUN_141ebc8b0` case 3: `(v>>16) * (v&0xffff)` texels |
| `+0x10` | `0x00010001` (u16 1, u16 1) | `MOV [puVar9+2],0x10001` | — |
| `+0x12` | **array size** `(u16)uVar4` | **`0x141eba8d0`** | `FUN_141ebc8b0`: `* (u16*)(desc+0x12)` multiplies the cost |
| `+0x14` | `0x00ffff00` | `MOV [puVar9+0x14],uStack_f4` | — |
| `+0x18` | mip count in the low 10 bits (`3` for 512², `2` for 256²) | `MOV [puVar9+3],uStack_f0` | `FUN_141ebc8b0`: `param_2[6] & 0x3ff` |
| `+0x1c` | `… | 1` | `MOV [puVar9+0x1c],uStack_ec` | `FUN_141ebdc40` clears bit 0 before the create |

Creation: `FUN_141ebdc40` = `obj = mgr->vt[0xa0]()`, copy the name to `obj+0x60`, then
`obj->vt[0x78](obj, desc, flags)` — that class method is the one that turns `desc+0x12` into the D3D12
resource. Its vtable is reached only through the BSS-initialised manager `DAT_1462bc750`, so the
`DepthOrArraySize` field write itself is **not statically visible** (§1.4).

**The arrays are `Texture2DArray`.** Three independent proofs, none of them from a header:

1. `desc+0x12` is a u16 array size, multiplied into the byte cost, i.e. the descriptor is
   (width, height, …, arraySize, mips, format).
2. The copy/compose pass indexes them by slice:
   `FUN_141de7b60` (`0x141de7b60`) —
   `0x141de7cb8 MOVZX EAX,word ptr [RBP+0xb2]` / `0x141de7cbf CMP R15D,EAX` / `0x141de7cc2 JGE`
   = *the node's slice index must be `< *(u16*)(array+0xb2)`*, so `array+0xb2` is the slice count.
3. The subresource it binds/dispatches on is `mips * slice + mip`:
   `iVar6 = (*(uint*)(lVar2 + 0xb8) & 0x3ff) * iVar1 + param_3` (same function) — the D3D12
   `MipSlice + ArraySlice * MipLevels` formula, which exists only for an array.

### 1.3 `DepthOrArraySize` — a memory-budget quotient, **1068** with the shipped defaults

> Correction (2026-11-07, second pass). The first revision said `+0xb0` / `+0x164` "read 0 in the file
> image". That was wrong: it read the *singleton pointer* `DAT_1462bc5e8`, which is 0 in `.rdata`
> because it is assigned at run time (`0x141c34fa2 MOV [0x1462bc5e8],RDI`). The fields it points at are
> initialised by the settings constructor and **do** have static defaults.

```
N = (u32)(  (float32)*(u32*)(DAT_1462bc5e8 + 0x164) * (float32)*(float*)(DAT_1462bc5e8 + 0xb0)  )
        / ( Σ over the 4 arrays of FUN_141ebc8b0(&desc_i) )        ; 32-bit unsigned DIV
```

| element | instruction | value |
|---|---|---|
| singleton | `0x141c34fa2 MOV [0x1462bc5e8],RDI` (`CEngineSettingsCtor` `0x141c34cd0`) | — |
| budget `+0x164` | `0x141c34f17 MOV dword [RDI+0x164],0x13600000` | 325,058,560 B = **310 MiB** |
| factor `+0xb0` | `0x141c7210e MOV dword [RCX+0x20],0x3fb33333` with `RCX = RDI+0x90` (`0x141c34deb LEA RCX,[RDI+0x90]`, `0x141c34df2 CALL 0x141c720f0`) | **1.4f** |
| product | `0x141eba88c MOV RCX,[0x1462bc5e8]` / `0x141eba893 MOV EAX,[RCX+0x164]` / `0x141eba89c CVTSI2SS` / `0x141eba8a1 MULSS XMM0,[RCX+0xb0]` / `0x141eba8a9 CVTTSS2SI RAX,XMM0` | 455,081,984 |
| per-slice-set cost | `0x141eba86e LEA RDX,[desc_i]` … `0x141eba875 CALL 0x141ebc8b0` / `0x141eba87a ADD R14D,EAX` (i = 0…3) | **425,984 B** |
| quotient | `0x141eba8ae XOR EDX,EDX` / `0x141eba8b0 DIV R14D` / `0x141eba8b3 MOV R13D,EAX` | **1068** |
| into each of the 4 descriptors | `0x141eba8d0 MOV word ptr [R14+0x12],R13W` | 1068 |

`FUN_141ebc8b0(desc)` is the per-array byte cost for **one** slice: mip-summed texel count
(`1 + ¼ + 1/16` for 3 levels, `1 + ¼` for 2), `× ratio[format]` (bytes per texel), `+ 0.5`, then
`× (u16)desc+0x12` (array size, still 1 when the sum is taken).

| array | format | size | mips | ratio[fmt] | bytes / slice |
|---|---|---|---|---|---|
| Diffuse | `0x21` | 512² | 3 (512/256/128) | 0.5 (`0x1451ebef4`) | 172,032 |
| Height | `0x27` | 256² | 2 (256/128) | 0.5 (`0x1451ebf0c`) | 40,960 |
| Spec | `0x21` | 256² | 2 | 0.5 | 40,960 |
| Normal | `0x21` | 512² | 3 | 0.5 | 172,032 |
| | | | | **Σ** | **425,984** |

`455,081,984 / 425,984 = 1068.3… → N = 1068`; whole-array footprint
`1068 × 425,984 = 454,950,912 B = 433.9 MiB`, i.e. 1.4 × 310 MiB minus less than one slice — the
consistency check that the quotient is read correctly.

Status of the two inputs:
* `+0x164`: **PROVEN default**, and no other writer exists — a `capstone` sweep of all of `.text`
  found 155 stores with `disp 0x164`; only `0x141c34f17` targets `CEngineSettings`
  (`0x141c302b9/0x141c30579/0x141c30839` belong to a texture object that stores width/height at
  `+0x15c/+0x160` and a D3D12-desc field at `+0x164`; `0x141c47a95` is a stack frame).
* `+0xb0`: **PROVEN default 1.4f** from the constants block at `+0x90`; INFERRED that nothing
  overwrites it (the block is initialised wholesale by `0x141c720f0` and no writer of
  `CEngineSettings+0xb0` was found in the 146 functions that load `0x1462bc5e8`). A whole-struct
  copy from another displacement is not excluded.

Both are `CEngineSettings` fields. Do not confuse `CEngineSettings+0xb0` with `gpTerrainScene+0xb0`
(§1.5), which is a list head — same offset, different class.

The pool that `cTrnBakedTexArrayIndex` comes from is filled with exactly `0 … N-1` (§1.5).

### 1.4 What a viewer port needs to know, and the one residual gap

* Four arrays, per-array layout: `Diffuse` 512², `Height` 256², `Spec` 256², `Normal` 512², all with
  mips down to 128² (3 and 2 levels), formats `0x21 / 0x27`, array size `N` shared by all four.
* The slice index for a node is **assigned at bake time**, not derived from the node: it is popped from
  a global free list and kept until the node is evicted (`FUN_141eb9dc0` walks the node list and
  releases a node whose slice is assigned).
* Residual gap (INFERRED, not proven): that the object at `singleton+0x50` is the *same* object that
  `BindTerrainPassResources` (`0x141de41e0`) finds under the literal `"cBakedDiffTexArray"`
  (`0x141de4490 LEA RDX,[0x145201eb0]` → `pass+0x90`). The names match in order
  (`Diffuse/Height/Spec/Normal` vs `cBakedDiff/Height/Spec/NormalTexArray`), the slot order matches
  (`pass+0x90/0x98/0xa0/0xa8` vs `scene+0x50/0x58/0x60/0x68`, §1.5), and the slice-index identity
  (`cTrnBakedTexArrayIndex` = `pageset+0x2c`) is proven — but the registry link itself (name-keyed
  entry vs `singleton+0x50`) needs one live pointer comparison. The name string used at creation is
  the debug literal `L"BakedTerrainTexArray"` (`0x14520d8b8`, UTF-16) suffixed by
  `Diffuse/Height/Spec/Normal` (`0x1451fa290` → `0x145201ff8`, `0x145106430`, `0x145202074`,
  `0x1450c5780`), which is a resource *debug* name, not the shader binding name.

---

## 1.5 The free-slice pool at `gpTerrainScene+0x70` — a `vector<int>`, filled with `0 … N-1` once

`gpTerrainScene` is `DAT_1462bc758`, set by `TerrainMaterialSingletonCtor` (`0x141eb7040`, the same
class whose `vt[3]` is `CreateTerrainMaterialGlobalBindings`).

| offset | meaning | proof |
|---|---|---|
| `+0x50` | `BakedTerrainTexArrayDiffuse` | `0x141eba974 MOV [R12+RSI+0x50],RDI`, `R12+RSI = scene + i*8` |
| `+0x58` | `BakedTerrainTexArrayHeight` | same store, i=1 |
| `+0x60` | `BakedTerrainTexArraySpec` | i=2 |
| `+0x68` | `BakedTerrainTexArrayNormal` | i=3 |
| `+0x70` / `+0x78` / `+0x80` | `vector<int>` free slice indices: begin / end / capacity | pop `end -= 4` (`0x141de5c34 ADD RAX,-4`, `0x141de5c3a MOV [RBX+0x78],RAX`); push `*end = i; end += 4` (`0x141eba9ad`, `0x141eba9af`); grow when `end == cap` via `FUN_140090df0` (`0x141eba9a4 CMP RDX,[RAX+0x80]`, `0x141eba9be CALL`) |
| `+0x88`, `+0x98`, `+0x1e0`, `+0x1f0`, `+0x200`, `+0x210` | 0x30-byte circular-list sentinels | `0x141eb70a4 LEA RBX,[RDI+0x88]`, `0x141eb70d2 LEA RBX,[RDI+0x98]`, … each followed by `HeapAllocate(0x30)` + `{self,self,self,0x101}` |
| `+0xa8` / `+0xb0` | **inline** list sentinel / head of the page-node list (this `+0xb0` is the list, not the 1.4f factor) | `0x141eb7101 LEA RAX,[RDI+0xa8]`; `FUN_141eb9dc0` walks it (`param_1+0xa8`, `[param_1+0xb0] == sentinel` = empty) |
| `+0xc8` | the terrain baking pass owner (`vtable 0x1451fa2b8`) | ctor `0x141eb724c MOV [RDI+0xc8],RSI` (0); `CreateTerrainMaterialGlobalBindings` `0x141eb7965 MOV [RSI+0xc8],RDI` |

**Initial size: zero.** `0x141eb707b XOR ESI,ESI` then `0x141eb7095/99/9d MOV [RDI+0x70/+0x78/+0x80],RSI`
— the vector is empty, not pre-sized.

**Who fills it:** `CreateBakedTerrainTexArrays` (`0x141eba720`), in the same call that creates the four
arrays, immediately after the last `FUN_141ebdc40` returns:

```
0x141eba74d MOV [RBP+0x7f],R12      ; R12 = scene+0x70   (0x141eba749 LEA R12,[R15+0x70])
0x141eba751 MOV RAX,[R12]           ; begin
0x141eba755 MOV [R12+0x8],RAX       ; end = begin        (clear)
...
0x141eba9a0 MOV RDX,[RAX+0x78]      ; end
0x141eba9a4 CMP RDX,[RAX+0x80]      ; end == capacity ?
0x141eba9ad MOV dword ptr [RDX],EBX ; *end = i
0x141eba9af ADD qword [R12+0x8],0x4 ; end += 4
0x141eba9b7..9be                    ; else grow: FUN_140090df0(scene+0x70, end, &i)
0x141eba9ca INC EBX                 ; i++
0x141eba9cf CMP EBX,R13D            ; while i < N   (R13D = the quotient, §1.3)
```

So the pool starts as a stack of exactly `N = 1068` entries `{0 … 1067}` (4,272 B). Nothing else in
the binary writes `+0x70/+0x78/+0x80`: a sweep of `0x141eb0000..0x141ee0000` for those displacements
returns only the ctor zeros, the clear above and the fill.

**It is recycled, not one-shot.** The page destructor `FUN_141ddfdd0` pushes the index back:

```
141ddfdd8 MOV lVar16,[0x1462bc758]
   iVar2 = *(int*)(page + 0x2c)                     ; the slice index
   if (0 <= iVar2) {
     if (scene->diffuseArray != 0 &&
         iVar2 < (int)(u16)*(scene->diffuseArray + 0xb2))   ; <-- array depth, read from the object
       push iVar2 into scene+0x70 unless already present
     page->+0x2c = -1
   }
```

That `+0xb2` bound is a fourth, independent confirmation that `desc+0x12` becomes the created texture's
array size: the engine reads it back off the object to validate a slice index, and the pop side
(`0x141de5c47`) never stores an index the pool did not hand out.

---

## 2. `cTrnBakedTexArrayIndex` — the writer of `pageset+0x2c` is a bake-time pool pop

`FUN_141de5840(param_1 = bake pass owner, param_2 = node record, param_3 = quality)`:

```
141de5c30  MOV  RAX,qword ptr [RBX + 0x78]     ; free-list end      (RBX = DAT_1462bc758)
141de5c34  ADD  RAX,-0x4
141de5c38  MOV  ECX,dword ptr [RAX]            ; iVar2 = *(--end)
141de5c3a  MOV  qword ptr [RBX + 0x78],RAX     ; end -= 4
141de5c3e  CMP  ECX,-0x1
141de5c41  JZ   0x141de5f8e                    ; -1 = pool exhausted, abort the bake
141de5c47  MOV  dword ptr [R14 + 0x2c],ECX     ; <-- pageset->bakedTexArrayIndex = slice
```

`R14 = *(node+0x20)` = the page/texture-set object (`READER-CBTERRAINNODE.md` §5). The guard is
`if (*(int *)(pageset + 0x2c) < 0)` — negative (init `-1`) means "no slice yet". If the free list is
empty, the bake first calls `0x141eb9dc0` (evict a node so its slice returns to the pool) and gives up
only if that produces nothing.

**So the store address is `0x141de5c47`**, inside the per-node bake driver — neither a constructor nor a
"register bake target" call. There is no static handle on the value: it is a pool index assigned per
node at bake time, released on eviction, and consumed by
`DrawTerrainNode` at `0x141de53c4 MOV EAX,[RSI+0x2c]` / `0x141de53c7 MOV [RDI+0x108],EAX`
(`cTrnBakedTexArrayIndex` = `cbTerrainNode+0x38`, already documented).

---

## 3. The 512²/128² render-target group descriptors

`CreateTerrainBakingTargetGroups` (`0x141de8af0`) builds a template at `[RSP+0x40]` and copies it into
one object per target (name string at `+0x00..0x1f`, descriptor at `+0x20`).

Template writes (first target, `0x141de8b35..0x141de8bf5`, copied by `0x141de8e4e..0x141de8eb7`):

| template | value | instruction |
|---|---|---|
| `+0x40` / desc`+0x00` | `0x200` = 512 (width) | `141de8bd8` |
| `+0x44` / desc`+0x04` | `0x200` = 512 (height) | `141de8be0` |
| `+0x48` / desc`+0x08` | `1` | `141de8b5a` |
| `+0x4c` / desc`+0x0c` | `1` | `141de8b62` |
| `+0x50` / desc`+0x10` | `1` | `141de8b6a` |
| `+0x54` / desc`+0x14` | `2` | `141de8b72` |
| `+0x58` / desc`+0x18` | `6` (engine format id) | `141de8bf5` |
| `+0x5c` / desc`+0x1c` | `0` | `141de8b7b` |
| `+0x60` / desc`+0x20` | `0` (flags) | — |
| `+0x64` / desc`+0x24` | `1.0f` | `141de8b80` |
| `+0x68` / desc`+0x28` | `1.0f` | `141de8b88` |
| `+0x6c..` / desc`+0x2c.. | `0,0,0,0` (MOVUPS) | `141de8b35` block |

Per-target overrides (one dword each, `desc+0x18`):

| target | override | instruction |
|---|---|---|
| `TerrainBakingDiff0` | base `6` | template |
| `TerrainBakingHeight0` | `0xb` (R8_UNORM) | `141de8e02 MOV [RBP+0xa8],0xb` |
| `TerrainBakingGloss0` | `0xc` (R8G8_UNORM) | `141de8ee6 MOV [RBP+0x38],0xc` |
| `TerrainBakingNormal0` | `6` | `141de8fae MOV [RBP-0x38],0x6` |
| `TerrainBakingCompress` | `0x1c` (R16G16B16A16_UINT) + `flags |= 0x200` | `141de996f MOV [RBP-0x38],0x1c`, `141de9976 OR [RBP-0x30],0x200` |

The compress target is the same descriptor with `width >>= 2` and `height >>= 2`:
`141de9967 SHR [RBP-0x50],0x2` / `141de996b SHR [RBP-0x4c],0x2` → 128², i.e. 16×16 blocks of a 512²
surface at 16 B/texel (the `uint4` the BC1/BC4 compute shader writes).

### What `+0x28/+0x2c/+0x30` are — values proven, names not statically resolvable

The three fields are `1, 1, 1` in every target of every group (both 512² and 128²), followed by `2`
and the format id. Nothing in the binary names them, and the reason is concrete:

* the descriptor is consumed by `RegisterTextureGroup` (`0x141ebe620`) →
  `0x141ebe7.. (**(code**)(*grp + 0x18))(grp, descs, 0)` — the class's *create* method (`vt+0x18`
  returns bool; on false the caller destroys the object through `vt+0x20` / `vt+0x10(1)`);
* that class is produced by `(**(code**)(*DAT_1462bc750 + 0xb0))()`, and `DAT_1462bc750` is a
  BSS-initialised singleton pointer — **zero in the file image** — so the factory address, the class
  vtable and therefore the `vt+0x18` body are not reachable statically.

What *can* be excluded, and is worth recording:

* They are **not** the array size. The shader-visible arrays are created elsewhere with an explicit
  u16 array size at `desc+0x12` (§1), and each of these group members is bound as a *separate* texture
  (`FUN_141de5840` binds `group+0x08`, `+0x10`, `+0x18`, `+0x20` individually; the last one only when
  `DAT_1462bc5e8+0x175` is set).
* `desc+0x18` is the engine format id: `+0x08/+0x0c/+0x10` are ahead of it and `+0x14 = 2` sits
  immediately before it, so the block reads as `{…, a, b, c, 2, format}` — consistent with
  `{depth=1, arraySize=1, mipLevels=1, dimension=2 (2D), format}` (INFERRED: the ordering is the
  natural D3D12 one, and 512²/128² targets with one slice each is what the four separate bindings
  prove).

**Consequence for the port:** the bake writes four *single-slice* 512²/256² targets; the arrays the
surface samples are a separate, budget-sized `Texture2DArray` per channel. A viewer port therefore does
not have to reproduce a 512²-group-to-array mapping — it can bake the four targets and upload each as
slice `i` of an array whose size it chooses, because the engine's own size is a runtime memory
decision.

---

## 4. Island field producers — still open (bounded negatives)

`FUN_141de5840` reads the node's island object as: `+0xa4` island size X (cells), `+0xa8` island size
Y (cells), `+0xac` cell size, `+0xb0` unit scale (WS per cell), `+0xb4` a divisor, `+0x44..0x58` the
island matrix (`cTrnIslandMatrix0/1`), `+0xbc` a CB word. `+0x51c/+0x520/+0x528/+0x468..0x470` were not
reached in this session.

`CTerrainIslandSerializeBinary` (`0x141dd6890`, `recover` → 1,247 instructions) was scanned with a
P-code `stores` filter over `+0xa4/+0xa8/+0xac/+0xb0/+0xb4/+0x44..+0x58/+0x468..+0x470/+0x51c/+0x520/
+0x528`: **56 stores total, 0 matching**. So that function does not populate these fields in this build
(its name comes from a log string, and the island struct it serialises is not the runtime terrain
island the node points at). The producer is therefore elsewhere — next candidates, in order:
`FUN_141da57b0` (calls the chunk builder at `141da590c`), `FUN_141de1aa0` (node-record builder), and
the `CTerrainIsland` setup that `ProcessSessionCreateTerrain` (`FUN_140288620`) drives.


## Live correction (2026-11-07, `tools/annore/live_state.py`, `docs/anno1800/audit/LIVE-READ-2026-11-07.md`)

N = 1068 is only the value for the **constructor defaults**. A running game (RTX 4090, 3840x2160,
UltraHigh-equivalent Custom preset) holds **N = 763** in all four arrays:

- `settings+0x164` = 209,715,200 (200 MiB) live, not the 310 MiB constructor store. No literal
  `0x0C800000` store exists in the image (`searchbytes` over the whole image: 0 hits), it is in neither
  `enginesettings/default.xml` nor `extended.xml`, and the `.text` sweep found no other writer, so it
  is computed at run time (writer NOT FOUND; `.text1` unscanned).
- `settings+0xb0` = 1.55 live = the tier's shipped `TerrainCacheSizeFactor`
  (`enginesettings/default.xml`: 1.05 / 1.15 / 1.25 / 1.40 / 1.55 Low..UltraHigh; the constructor's
  1.4 is the VeryHigh value).
- trunc(209,715,200 x 1.55) / 425,984 = 763.08 -> **763**, matching the live array depth: the formula
  is confirmed, its inputs are run-time values.

For the viewer: take the factor from the quality tier it runs (already read) and the budget from the
live measurement (200 MiB, cited as measured), printed as a RenderOmission until its writer is found.
