# ENGINE-RENDER-CONTRACT — Anno 1800: the five contracts a renderer must copy

Game: 1800        Topic: engine
Status: current
Last verified: 2026-11-14
Supersedes: -        Superseded by: -

**Date:** 2026-11-14. **Game:** Anno 1800, `Anno1800.exe` (image base `0x140000000`, sha256
`c323fd6b…50da1e7`). **Project:** `ghproj_anim`, `info` verdict `OK`, `instructions 0` (every function
recovered on demand via `recover`/`decomp --create`; nothing written back). **Nothing under `src\` or
`tools\` was modified.**

This file is the **implementation contract** for
[`docs/audit/ENGINE-PERFORMANCE-2026-11-13.md`](../../audit/ENGINE-PERFORMANCE-2026-11-13.md) §3-§6.
That document says *what the engine does better*; this one says *what to write down*: the exact data
layouts, the exact comparisons, and the exact order, each with the instruction that proves it. Where
this document and the performance audit disagree, §8 records the correction and the instruction that
settles it. Shape of the engine core is described once, so the code can be written against it without
re-reading the binary.

Labels follow `docs/RULES.md` rule 7: **CONFIRMED** (instruction, or instruction + shipped data,
agree), **INFERRED** (fits the proven parts, one link not observed), **NOT FOUND** (a named scan was
run; the scan is listed in §9).

---

## 0. The five contracts at a glance

| # | contract | what it fixes in the viewer | confidence | first address |
|---|---|---|---|---|
| **C1** | **Residency**: packed page bytes, 80 MiB signed budget, LOD-aware eviction from the LRU tail | W2: what to count, when to evict, what to keep | **CONFIRMED** (layout, budget, compare, eviction branch); byte-sum composition **CONFIRMED**; `node+0x8` byte write **UNKNOWN** | `0x14f993842` |
| **C2** | **Indirect submission**: 20-byte `DRAWINDEXED` argument record; 16-byte input args; per-frame input/output buffers; 512-thread cull groups; **shadow** cullers; the draw is issued past a **two-hop virtual dispatch** (§2.5) | W3: the argument layout and the pass that consumes it | layout **CONFIRMED** (shipped shaders); `Dispatch` **CONFIRMED**; draw path **CONFIRMED**; the `ExecuteIndirect` instruction itself **NOT FOUND**, bounded to `[pass+0x18]+0x1a8` → `vtable+0x70` (§2.5) | `0x141f093b3`, `0x141f079d4` |
| **C3** | **LOD inputs**: `P = (N/(2·tan·d))/K ≤ 1`, `K = 2^bias·512/hEff`, `hEff = min(h,1200)`, shipped `Min/MaxMeshLevel`, per-frame chunk cap | W4: feed the predicate from shipped bounds, add the cap | **CONFIRMED** (all four inputs); the numerator's *meaning* **UNKNOWN** (§3.1) | `0x141de2c96`, `0x141de3b60`, `0x141de224d`, `0x141da64d5` |
| **C4** | **Pass order + targets**: `passList+0x10..+0x18`, `pass+0x8` kind, `pass+0xD` enabled, `cmdlist->vtable[0x248]` bind, `pass->vtable[0x28]` execute, then the per-pass callback records at `engine+0x318` | W1/W5: the frame is a list of 91 records in 15 pass ids, not a monolith | executor **CONFIRMED**; order **ADOPTED** (spot-verified); `RTT_SHADOW` format **NOT FOUND** | `0x141c421b0` |
| **C5** | **Message queue**: 8-byte header `opcode \| len<<9 \| flag<<62`, `u32 len`+payload appends, non-destructive drain, 0..0x152 jump table | W5: how load and frame overlap | **CONFIRMED** | `0x141c36620`, `0x141c366e0`, `0x141c36720`, `0x141c4616f` |

Reading order for a renderer: **C1 → C3** (what to keep, what to draw), then **C4** (in what order),
then **C2** (how the shadow casters are submitted), then **C5** (how the load stops blocking the
frame).

---

## 1. C1 — Residency: what is counted, against what, and what is evicted

### 1.1 The cache object

The cache is `[[0x1462bc758] + 0xc0]`:

```
14f9937f6  MOV RAX,qword ptr [0x1462bc758]     ; the render-engine singleton
14f9937fd  MOV RDI,qword ptr [RAX + 0xc0]      ; RDI = the terrain chunk cache
```

`0x1462bc758` is a widely used render-engine global (40+ RIP-relative refs between `0x141c4c…` and
`0x141de…`); its `+0xc0` slot is the cache that owns page jobs, the LRU list and the byte counter.
**CONFIRMED** for the two loads; the class name is **UNKNOWN** (no log string). The same cache is read
by the LOD path — `0x141de21fc MOV RAX,[0x1462bc758]` / `0x141de2210 MOV RAX,[RAX+0xc0]` inside
`CreateTerrainQuadNode` — so culling and streaming share it (C1 and C3 are one subsystem).

| offset | type | meaning | evidence (instruction) |
|---|---|---|---|
| `+0x20` | `u8` | accounting + page-throttle **enable**; 0 = cache inert | `0x14f993838 CMP byte ptr [RDI+0x20],0x0` / `JZ`; `0x141dde077 CMP byte ptr [RBX+0x20],0x0` / `0x141dde07b JZ` |
| `+0x24` | `i32` | **resident packed bytes**, signed; the budget compares against this | `0x14f993842 CMP dword ptr [RDI+0x24],0x5000000`; `0x14f993926 CMP …` / `0x14f99392d JG` |
| `+0x28` | list | LRU sentinel (head = MRU, tail = LRU) | `0x14f993872 LEA RSI,[RDI+0x28]` |
| `+0x38` | `node*` | free-list head of recycled list nodes | `0x141ddc38c MOV RAX,[RDI+0x38]` / `0x141ddc393 MOV [RDI+0x38],RDX` (push) |
| `+0x48` | `node*` | **upper** slab bound (node ≥ this → `HeapFree`) | `0x141ddc386 CMP RDX,[RDI+0x48]` / `0x141ddc38a JNC 0x141ddc39d` |
| `+0x60` | `node*` | **lower** slab bound (node < this → `HeapFree`) | `0x141ddc380 CMP RDX,[RDI+0x60]` / `0x141ddc384 JC 0x141ddc39d` |
| `+0x68` | `i64` | live node count | `0x141ddc40d INC qword ptr [RDI+0x68]` / `0x141ddc4f8 DEC qword ptr [RDI+0x68]` |
| `+0x3088` | `i32` | **page jobs in flight** (0..3) | `0x14f993804 DEC dword ptr [RDI+0x3088]`; `0x141dde0c4 INC dword ptr [RBX+0x3088]`; `0x141dde07d CMP dword ptr [RBX+0x3088],0x3` / `0x141dde084 JGE` |

LRU node = `{next @+0x0, prev @+0x8, page @+0x10}`: the walk reads `+0x8` and `+0x10`
(`0x14f9938a0 MOV R8,qword ptr [R8+0x8]`, `0x14f9938a7 MOV RBX,qword ptr [R8+0x10]`), and the insert
in `FUN_141ddc310` links a recycled node in front of `[[cache+0x28]]` (i.e. at the head = MRU).

### 1.2 The page record, and the mesh object it points at

`R8` in the eviction loop is an LRU node; `RBX = [R8+0x10]` is the **page record**:

| page offset | type | meaning | evidence |
|---|---|---|---|
| `+0x00` | `mesh*` | the mesh object this page belongs to | `0x14f9938ab MOV R10,qword ptr [RBX]` |
| `+0x14` | `u32` | **LOD level** of this page | `0x14f9938ae MOV R11D,dword ptr [RBX+0x14]` |
| `+0x20` | `i32` | chunk count in the array at `+0x28` | `0x141ddc1af CMP dword ptr [RCX+0x20],EBX` |
| `+0x28` | array | chunk records, stride `0x60` | `0x141ddc1f0 MOV R8,[RBP+0x28]` / `0x141ddc1f4 ADD R8,RSI` |
| `+0x40` | `u8` | **resident** flag (1 = counted in `+0x24` and in the list) | `0x14f993813 MOVZX EAX,byte ptr [RDX+0x40]`; `0x141ddc310` sets it to 1, `0x141ddc430` to 0 |
| `+0x58` | `node*` | this page's LRU node | `0x14f99381f MOV RDX,qword ptr [RDX+0x58]` |

**UNKNOWN:** `0x14f99382f MOV byte ptr [RDX+0x8],0x0` clears one **byte** at `node+0x8`, while
`FUN_141ddc310` treats `node+0x8` as the `prev` pointer. Both are literal; the meaning of the byte
write is not established (it is the only conflicting observation in this struct).

The mesh object (`page+0x00`):

| mesh offset | type | meaning | evidence |
|---|---|---|---|
| `+0x40` | `island*` | the island whose LOD rule applies | `0x14f9938d0 MOV R10,qword ptr [R10+0x40]` |
| `+0x48`,`+0x50` | array | **level records**, stride `0x28` | `0x14f9938b2` / `0x14f9938b6 SUB RCX,[R10+0x50]` |
| island `+0xac` | `i32` | LOD resolution base (`baseRes`) | `0x14f9938da MOV EAX,dword ptr [R10+0xac]` |
| island `+0xb0` | `f32` | LOD scale | `0x14f9938e8 MULSS XMM0,dword ptr [R10+0xb0]` |

`baseRes`/`scale` field **names** remain **UNKNOWN** (carried from `ENGINE-STREAMING.md` UNKNOWN 2).

### 1.3 The level count is `(end − begin) / 40`, decoded from an obfuscated magic

```
14f993859  MOV RBP,qword ptr [0x1526aa0d8]     ; 8 bytes of *code* read as a constant
14f993860  MOV R8,0x2e6415376063ed2f
14f99386a  XOR RBP,R8                          ; RBP = 0x6666666666666667
...
14f9938ba  IMUL RCX                            ; RDX:RAX = magic * (end-begin)
14f9938bd  SAR RDX,0x4                         ; + sign fix at 0x14f9938c1..0x14f9938c8
```

The 8 bytes at `0x1526aa0d8` are `48 8b 05 06 51 73 02 48` (`MOV RAX,[rip+…]; CMOVBE RDI,RAX; JMP RDI`
— a thunk), i.e. the "constant" is opaque code bytes; XOR with `0x2e6415376063ed2f` yields
`0x6666666666666667`, the signed **divide-by-40** magic. Cross-check: the *same* magic is loaded
explicitly at `0x141ddcd93 MOV R13,0x6666666666666667` followed by `0x141ddcda0 IMUL RCX` /
`0x141ddcda3 SAR RDX,0x4` on `island+0x50 − island+0x48`, and the accessed record stride is 40
(`0x141ddce2c LEA RBP,[RAX+RAX*0x4]` = `5·level`, `0x141ddce33 CMP dword ptr [RSI+RBP*0x8+0x4],R12D`
= `level·40 + 4`). So:

```
levelCount = (island_LevelRecords_end − island_LevelRecords_begin) / 0x28   // CONFIRMED
levelRecord[L] = { u32 pagesX @+0x0, u32 pagesY @+0x4, … }                  // CONFIRMED (+0x0/+0x4 only)
```

### 1.4 What `0x5000000` is compared against — and the two counters that move

```
14f993838  CMP byte ptr [RDI + 0x20],0x0
14f99383c  JZ  return
14f993842  CMP dword ptr [RDI + 0x24],0x5000000     ; 0x5000000 = 83,886,080 B = 80 MiB
14f993849  JLE return                               ; signed compare, budget not reached
...
14f993926  CMP dword ptr [RDI + 0x24],0x5000000     ; after each eviction
14f99392d  JG  loop
```

- **Compared against:** `cache+0x24`, a **signed 32-bit byte counter**, not a page count and not a
  texel count. **CONFIRMED.**
- **Decremented:** `cache+0x24` inside the eviction helper
  (`FUN_141ddc430`: `[param_1+0x24] −= (sum of 5 slots)`), and `cache+0x3088` (in-flight jobs)
  **at the very top of the same completion callback** (`0x14f993804 DEC dword ptr [RDI+0x3088]`).
  The `0x3088` decrement is unconditional and happens *before* any residency work; the `0x24`
  decrement happens only for an evicted page inside `FUN_141ddc430`.
- **Incremented:** `cache+0x24` in the touch helper `FUN_141ddc310`; `cache+0x3088` at
  `0x141dde0c4 INC dword ptr [RBX+0x3088]` when a page job is launched.

### 1.5 The unit: packed chunk buffers, not "compressed payload"

`FUN_141ddc1a0(page, &out[8])` computes the byte figure; every term is an instruction:

```
141ddc1f0  MOV R8,qword ptr [RBP + 0x28]        ; chunk array
141ddc1f7  MOV RAX,qword ptr [R8 + 0x20]        ; index end
141ddc1fb  SUB RAX,qword ptr [R8 + 0x10]        ; index begin
141ddc1ff  SAR RAX,0x1
141ddc202  LEA R14,[R14 + RAX*0x2]              ; out[0] += count(u16) * 2
141ddc209  MOV RAX,qword ptr [R8 + 0x38]        ; vertex end
141ddc20d  SUB RAX,qword ptr [R8 + 0x28]        ; vertex begin
141ddc211  AND RAX,-0x10                        ; 16-byte units
141ddc215  ADD R15,RAX                          ; out[1] += vertex bytes
141ddc21f  MOV RCX,qword ptr [R8 + 0x58]        ; record cap end
141ddc223  SUB RCX,qword ptr [R8 + 0x48]        ; record begin
141ddc227  IMUL RCX                             ; magic 0x4924924924924925 = /0x70
141ddc238  IMUL RAX,RDX,0x70                    ; out[2] += records * 0x70
141ddc243  MOV RDI,qword ptr [R8 + 0x50]        ; live record end
141ddc247  MOV R11,qword ptr [R8 + 0x48]        ; live record begin
141ddc264  ADD R11,0x70                         ; 0x70-byte record stride
```

`0x141ddc2a1 ADD RSI,0x60` fixes the chunk stride at **0x60**; `0x141ddc2a5 CMP EBX,dword ptr
[RBP+0x20]` is the count loop. Per live record (`0x141ddc260..0x141ddc293`) three more sub-buffer
terms are added into `out[2]`, with `RAX = rec+0x50` (then `RAX += 0x70`):
`([rec+0x38] − [rec+0x28]) >> 3 · 8`, `([rec+0x50] − [rec+0x40])`, `([rec+0x68] − [rec+0x58])`.

So the counter is **the sum of the page's own CPU-side buffers**: `u16` indices, 16-byte-stride
vertices, and `0x70`-byte records (counted at vector *capacity*, plus live per-record sub-arrays).
**CONFIRMED** as arithmetic. It is **not** block-compressed and **not** deflated data — "compressed
payload" in the performance audit means *packed* (u16 not u32, 16-byte not 32-byte vertices).
`FUN_141ddc310` sums slots `[0]+[8]+[0x10]+[0x18]+[0x30]`, of which `[0x18]`/`[0x30]` are always 0
(the 8-slot scratch is zeroed), i.e. exactly the three terms above.

### 1.6 The eviction rule, instruction by instruction

`0x14f9937f0` is the **page-job completion** (two callers by byte scan: `FUN_141ddc8f0` at
`0x141ddca80`, `FUN_141dd5d20` at `0x141dd5d3c`):

```
14f9937f0  …                                    ; arg2 = the completed page
14f993804  DEC dword ptr [RDI + 0x3088]         ; in-flight--
14f993813  MOVZX EAX,byte ptr [RDX + 0x40]      ; page resident?
14f99381f  MOV RDX,qword ptr [RDX + 0x58]       ; page's LRU node
14f993833  CALL 0x141ddc310                     ; touch: MRU + bytes +=
14f993838  CMP byte ptr [RDI+0x20],0x0
14f993842  CMP dword ptr [RDI+0x24],0x5000000
14f993849  JLE return                           ; under budget -> done
14f993872  LEA RSI,[RDI + 0x28]                 ; sentinel
14f993890  MOV R9,qword ptr [RSI]               ; stop-stop = sentinel.next (MRU head)
14f9938a0  MOV R8,qword ptr [R8 + 0x8]          ; step PREV -> from the LRU tail
14f9938ab  MOV R10,qword ptr [RBX]              ; page->mesh
14f9938ae  MOV R11D,dword ptr [RBX + 0x14]      ; level
14f9938ba  IMUL RCX / SAR RDX,0x4               ; levelCount = (end-begin)/40
14f9938cb  CMP R11D,EDX
14f9938ce  JNC 0x14f993910                      ; (1) level >= levelCount -> EVICT
14f9938d7  MOV ECX,R11D
14f9938da  MOV EAX,dword ptr [R10 + 0xac]
14f9938e1  SHL EAX,CL                           ; baseRes << level
14f9938e3  CVTSI2SS XMM0,RAX
14f9938e8  MULSS XMM0,dword ptr [R10 + 0xb0]    ; * scale
14f9938f1  ADDSS XMM0,XMM6                      ; + 0.5   (XMM6 = [0x14550d700] = 0.5f)
14f9938f5  CVTTSS2SI RAX,XMM0
14f9938fa  CMP EAX,0x80
14f9938ff  JNC 0x14f993909                      ; pixelSize >= 128 -> required, KEEP and walk on
14f993901  LEA EAX,[RDX - 0x1]                  ; levelCount - 1
14f993904  CMP R11D,EAX
14f993907  JNZ 0x14f993910                      ; (2) not the last level -> EVICT
14f993909  CMP R8,R9 / JNZ 0x14f9938a0          ; else KEEP, next node
14f993910  MOV RDX,RBX / MOV RCX,RDI
14f993916  CALL 0x141ddc430                     ; unlink + bytes -=
14f993921  CALL 0x141dde190                     ; release page + chunks
14f993926  CMP dword ptr [RDI+0x24],0x5000000
14f99392d  JG 0x14f993890                       ; still over -> restart the walk at the LRU tail
```

Restated as the rule to implement:

```
on_page_job_complete(cache, page):
    cache.inflight -= 1
    if not page or not page.resident or not page.node: return
    touch_mru(cache, page)                       // cache.bytes += payload(page)
    while cache.enabled and cache.bytes > 0x5000000:          // signed
        for node in cache.lru.tail .. cache.lru.head:         // LRU first
            p = node.page; L = p.level; n = p.mesh.levelCount()
            if L >= n:                       break -> evict(p)
            px = trunc((float)(p.mesh.island.baseRes << L) * p.mesh.island.scale + 0.5)
            if px >= 128:                    continue          // required: keep
            if L != n - 1:                   break -> evict(p)
            // L == n-1 and px < 128: keep
        else: break                                            // nothing evictable
        evict(p): unlink(node); cache.bytes -= payload(p); release(p)
        if cache.bytes <= 0x5000000: return
```

**The pick order is "the first LOD-unnecessary entry encountered walking the LRU tail forward", not
plain LRU.** A plain LRU can evict a required page; this rule cannot, because the requirement test is
part of the scan. **CONFIRMED** (every branch above is an instruction).

Note the eviction is driven by **completion of a page job**, i.e. the cache only sheds bytes when a
load *completes* — not on a timer and not per frame.

---

## 2. C2 — Indirect submission (the shadow GPU cull)

### 2.1 The argument buffer layout — from the shipped shaders

`reference/shaders/1800/data/shaders/fx/prop_culler.fx:87-96`, identical in
`model_culler.fx:76-85`:

```hlsl
const uint stride     = 20;
const uint baseOffset = dtID.x * stride;
cDrawArgs.Store(baseOffset +  0, src.IndexCount);
cDrawArgs.Store(baseOffset +  4, 0);    // InstanceCount, incremented by csXxxCull
cDrawArgs.Store(baseOffset +  8, src.IndexOffset);
cDrawArgs.Store(baseOffset + 12, src.VertexOffset);
cDrawArgs.Store(baseOffset + 16, 0);    // InstanceOffset (unused)
```

So the **argument record is D3D12 `DRAWINDEXED`'s 5×`u32` = 20 bytes**, one per *batch*
(`DrawArgsIdx`), and the instance count is produced on the GPU by
`cDrawArgs.InterlockedAdd(obj.DrawArgsIdx * 20 + 4, 1, lastInstanceCount)`
(`prop_culler.fx:238-239`, `model_culler.fx:237-241`). **CONFIRMED** (shipped file + line).

| buffer | element | stride | evidence |
|---|---|---|---|
| `cInputDrawArgs` (`t1, space3`) | `{u32 IndexCount, u32 IndexOffset, u32 VertexOffset, u32 Padding}` | **16 B** | `prop_culler.fx:40-49` |
| `cDrawArgs` (`RWByteAddressBuffer`) | `{IndexCount, InstanceCount, IndexOffset, VertexOffset, InstanceOffset}` | **20 B** | `prop_culler.fx:53-62, 87-96` |
| `cOutputObjects` (prop) | `ProGPUCulledInstData` = 4×`float4` | **64 B** | `prop_culler.fx:67-75` |
| `cOutputObjects` (model) | `uint4` | **16 B** | `model_culler.fx:64` |
| `cInputObjects` (prop) | `PropCullObject` = 4·`float4` + 2·`float3` + 2·`u32` | **not stated** (the shader only reads fields; the HLSL packing is not proven) | `prop_culler.fx:24-34` |
| `cInputObjects` (model) | `ModelCullObject` = `uint4` + 2·`float3` + 2·`u32` | **not stated** (same reason) | `model_culler.fx:25-32` |

Output index = `obj.BatchOutputStartOffset + lastInstanceCount` — one object can be emitted **up to 4
times**, once per shadow partition (`prop_culler.fx:30-31, 161-257`).

**What the cullers actually cull:** the loop runs over `cUsedShadowPartitions` and the tests are (1)
the AABB against the partition's min/max **split plane** in view space and (2) the light-space AABB
against the clip volume (`prop_culler.fx:161-217`). There is **no camera-frustum test in either
shader**. The partition index is injected into the instance constants so the shadow shader can clip
it (`prop_culler.fx:241-243` → `data3.x |= i`; `model_culler.fx:229-230` → `params.x |= i << 30`), and
the consumer discards by clip distance (`prop_simple_pbr.fx:251-253, 298-323`). The define that turns
the path on is shipped *and* in the exe: `functions_prop.fxh:7 #define ENABLE_PROP_SHADOW_GPU_CULLING`
and `0x1452104d8 "ENABLE_PROP_SHADOW_GPU_CULLING"`, `0x1451eb688 "ENABLE_MODEL_SHADOW_GPU_CULLING"`.

### 2.2 The per-frame buffers and the CPU-side context

Four named buffers per frame in flight, created in one loop (`0x141c398e0`, four iterations `EDI=4`):

```
141c3b019  LEA R13,[0x1451e4588]   "modelGpuCullInputDrawArgs[i]"
141c3b00f  LEA R15,[0x1451e45a8]   "modelGpuCullInput[i]"
141c3b0b8  LEA RAX,[0x1451e45d8]   "modelGpuCullOutput[i]"
141c3b0fb  LEA RAX,[0x1451e45c0]   "modelGpuCullDrawArgs[i]"
141c3b14d  LEA R13,[0x1451e45f0]   "propGpuCullInputDrawArgs[i]"
141c3b143  LEA R15,[0x1451e4610]   "propGpuCullInput[i]"
141c3b1e8  LEA RAX,[0x1451e4640]   "propGpuCullOutput[i]"
141c3b22b  LEA RAX,[0x1451e4628]   "propGpuCullDrawArgs[i]"
```

The live pointers are read each frame from one global, `[0x1462bc688]`:

```
141f0889d  MOV RAX,qword ptr [0x1462bc688]     ; the shadow/cull context
141f088a4  MOV RCX,qword ptr [RAX + 0xb8]      ; sub-object
141f088b4  CMP byte ptr [RCX + 0x151],0x0      ; "cull path available"
141f088c1  CMP byte ptr [RBX + 0x8058],0x0     ; "all five named resources resolved"
141f088ce  MOV RSI,qword ptr [RAX + 0xc0]      ; cInputObjects
141f088d5  MOV R14,qword ptr [RAX + 0xc8]      ; cInputDrawArgs
141f088dc  MOV R12,qword ptr [RAX + 0xd0]      ; cDrawArgs        (the 20-byte records)
141f088e3  MOV R13,qword ptr [RAX + 0xd8]      ; cOutputObjects
```

The five names are resolved by `FUN_141f07fc0` (prop) / `FUN_141ed6720` (model) —
`0x14520e2a0 "cInputObjects"`, `0x14520e2b0 "cInputDrawArgs"`, `0x14520e2c0 "cOutputObjects"`,
`0x14520e330 "cDrawArgs"`, `0x145210518 "cbPropCull"` / `0x14520e340 "cbModelCull"`; the resolved
pointers land at `[this+0x8060..+0x8080]` and the all-found byte at `[this+0x8058]`
(`0x141f083d0..0x141f0840d`). `cbPropCull` is filled with exactly 8 bytes = `{u32
cPropCullNumObjects, u32 cPropCullingEnabled}` (`prop_culler.fx:16-20`; store sites
`0x141f08b14 MOV dword ptr [RSI],EBP` and `0x141f08b1d MOV dword ptr [RBX+0x808c],ECX` from
`[0x1462bc688]+0xa8`), bound as 8 root-constant bytes at `0x141f08b7f CALL qword ptr [RAX+0x48]`
with `R8D=8`.

### 2.3 The `Dispatch` — found

`FUN_141f09300(ctx, unused, count)` is the dispatch helper:

```
141f09363  MOV RAX,qword ptr GS:[0x58]        ; TLS
141f0936c  ADD EBX,0x1ff
141f09384  SHR EBX,0x9                        ; groups = (count + 511) >> 9
141f09381  MOV RDI,qword ptr [RAX]            ; the pass-record pointer for this thread
141f09397  MOV R9D,0x1
141f093a3  MOV R8D,R9D
141f093a6  MOV EDX,EBX
141f093a8  MOV RAX,qword ptr [R14 + RDI]      ; R14 = 0x1560: the per-pass context
141f093ac  MOV RCX,qword ptr [RAX + 0x28]     ; its command list
141f093b0  MOV RAX,qword ptr [RCX]
141f093b3  CALL qword ptr [RAX + 0xc8]        ; Dispatch(groupsX, 1, 1)
```

`512 = 0x200` is the shipped thread-group width, set at create:
`0x141da0638 MOV dword ptr [RBP+0x6f],0x200` → `0x141da0643 LEA R8,[0x1451ffa70]`
(`"PROP_CULLER_THREAD_GROUPS_X"`) → `0x141da0652 CALL 0x141e08cc0`; the model side is
`0x141d93b4b` with `0x1451fe090 "MODEL_CULLER_THREAD_GROUPS_X"`. **CONFIRMED.**

Two dispatches are issued per frame for props:

```
141f08bca  MOV R8D,R15D / XOR EDX,EDX / CALL 0x141f09300    ; R15 = ([0x80d0]-[0x80c8])>>4 = batches
141f08bd4  MOV R8D,EBP  / MOV EDX,0x2 / CALL 0x141f09300    ; EBP = object count
```

`R15` is `([this+0x80d0] − [this+0x80c8]) >> 4`, i.e. a count of **16-byte** records
(`0x141f08957 MOV R15,[RBX+0x80d0]`, `0x141f0895e SUB R15,[RBX+0x80c8]`, `0x141f08968 SAR R15,0x4`);
`EBP` is a second count derived from `[this+0x80b0..+0x80b8]` (`0x141f08946..0x141f0897a`). Both
counts and the `(n+511)>>9` group arithmetic are **CONFIRMED**. That the first is
`csPropCullInit` (its `InputDrawArgs` element is 16 B, `prop_culler.fx:40-49`) and the second is
`csPropCull` (one thread per object) is **INFERRED** — no instruction names the technique.
The UAV/SRV binds that feed them are `0x141f08c10 CALL qword ptr [RAX+0x1c0]` (`RDX = cDrawArgs`,
`R9D = 0x15`) and `0x141f08c3c CALL qword ptr [RAX+0x1b8]` (`RDX = cOutputObjects`, `R9D = 0xb`).

### 2.4 The draw path: recorded per batch — and where `ExecuteIndirect` must be

The **`Props Shadow` pass callback** (registration 22, `0x141f07920`) is the consumer of §2.3:

```
141f07938  MOV RAX,qword ptr [0x1462bc718]      ; the shadow manager
141f0794c  MOV EBP,0x14                          ; TLS byte offset, not the arg stride
141f07951  MOV R8,[RAX+0x550] / 0x141f07958 SUB R8,[RAX+0x548]
141f0795f  MOV RAX,-0x4de9bd37a6f4de9b / 0x141f07969 IMUL R8 / SAR RDX,0x6   ; /0x58 records
141f07989  DEC EBX / 0x141f0798d CMOVLE EBX,0    ; clamp
141f079b9  LEA EAX,[RBX+0x4]
141f079bc  CMP ECX,EAX / 0x141f079be JNZ return   ; this cascade's pass only (pass = cascade+4)
141f079c4  CMP byte ptr [RDI+0x8090],0x0
141f079cb  JZ 0x141f07a69                          ; GPU-cull path NOT ready -> flush, no draws
141f079d4  CALL 0x141f087a0                        ; === the §2.3 cull + Dispatch ===
141f079d9  TEST AL,AL / JZ 0x141f07a69             ; cull failed -> flush, no draws
141f079f3  MOV RBX,[RAX+0x220] / 0x141f079ff..a03 MOV RBX,[RBX+0x48]
141f07a07  MOV RBP,[RAX+0x28]                      ; the command list (same as 0x141f093ac)
141f07a0e  CALL 0x141c8b740                        ; begin command record
141f07a13  MOV R8D,dword ptr [RBX+0x54]            ; third dword of the record
141f07a1a  MOV EDX,dword ptr [RBX+0x50]            ; second dword
141f07a1d  CALL 0x141c8b860                        ; fill + consume the record
141f07a40..0x141f07a5f  per 0x58-byte record at [RDI+0x80e0..+0x80e8]:
141f07a53  CALL 0x141f20550(this, rec[0], rec[8], &rec[0x10])
141f07a64  CALL 0x141c8b7f0                        ; end command record
141f07a6c  CALL 0x141f08710                        ; flush/end technique
```

Two facts follow, and they bound the remaining unknown precisely:

* **There is no CPU fallback.** When the GPU-cull resources are not ready the pass draws **nothing**
  (`0x141f079cb JZ 0x141f07a69` → `FUN_141f08710` only clears `[this+0x8040]`, `[this+0x804c]` and
  `[cmdlist+0x128]`). This is consistent with the define being unconditional in
  `functions_prop.fxh:7` — props reach the shadow map **only** through the culled instance buffer.
* **The batch loop sets per-batch constants; it does not draw.** `0x141c8b740/860/7f0` are
  begin/fill/end around a **constant write**, not a command recorder. Proof: the slot they reach,
  `cmdlist->vtable[0x68]` = `0x141c899c0` (vtable `0x1451f0590`, RTTI `.?AVZDW`), stores the 0x18-byte
  record into the state (`[p+0x110]=rec[0..1]`, `[p+0x118]=rec[2..3]`, `[p+0x120]=rec[4]`), converts
  four dwords to floats at `[p+0x150..0x15c]`, then writes **0x14 bytes** of constants through the
  buffer object at `[p+0x148]` (`vtable[0x48](…,0x14)` → `vtable[0x38](…,0x14)` → `vtable[0x40]` →
  `vtable[0x50]`). That is exactly `cbPropFast.cPropBatchDataOffset` / `cbModelFast.cModelBatchDataOffset`
  from the shipped shaders (`prop_culler.fx:94-95`, `model_culler.fx:83-84`).

**The model caster is the same shape**, which is why this is a *contract* and not a prop quirk:
`FUN_141ed5290` (`Model Shadow`, registration 21) reads the same manager, the same `/0x58` record
count (`MOVABS` at `0x141ed52c8`, `IMUL R8` at `0x141ed52d2`, `SAR RDX,0x6`), the same `cascade + 4 == passId` test
(`0x141ed5322/0x141ed5325`), a "cull ready" byte at `[this+0x11a0]` instead of props' `+0x8090`
(`0x141ed532d CMP byte ptr [RDI+0x11a0],0`), then `CALL 0x141ed6e90` (the model cull) and the same
recorder at `0x141ed537b` / `0x141ed538a` with the same two dwords from
`[[0x1462bc718]+0x220]+0x48+0x50/+0x54`. One generic record type serves both casters, once per
partition, over the whole batch set — consistent with a single indirect draw per partition whose
counts live in that object. The model path then sets the partition count and walks its own batch
records: `0x141ed538f MOV dword ptr [RDI+0x1278],0x4` (**4 shadow partitions**, matching the shader's
`for (i < cUsedShadowPartitions)` and the "duplicated up to 4 times" comment at
`prop_culler.fx:30-31`), `0x141ed5399 MOV dword ptr [RDI+0x1280],0` and a loop over `0x58`-byte
records at `[RDI+0x1320..+0x1328]` calling `0x141f1e400` — the model twin of props' `0x141f20550`.

So the `ExecuteIndirect` that consumes the 20-byte records is **not** behind `+0x68` (that slot is the
constant write above). It sits past the dispatch chain of §2.5, on an object the per-pass command list holds at
`+0x1a8` — one virtual hop beyond every site inspected here. That is why it is not found: **the draw is
virtual on an engine object, not `[COM+disp]`**, and the class of that member is the one link still
open (§9).

### 2.5 The dispatch chain — two virtual hops, and where it dead-ends

**`pass+0x18` is the per-pass command list, created by the device.** `FUN_141dab710` is the pass
`init` (`vtable 0x1451fb6e0` slot 1, called from `RegisterPass`'s factory as `pass->vtable[8](pass,id,sub)`):

```
141dab716  MOV dword ptr [RCX + 0x8],EDX      ; pass+0x08 = pass id
141dab71c  MOV byte ptr [RCX + 0xc],R8B       ; pass+0x0c = sub id
141dab748  CMP qword ptr [RDI + 0x18],0x0     ; command list already created?
141dab74d  JNZ 0x141dab785
141dab74f  MOV RAX,qword ptr [0x1462bc820]    ; the DEVICE (its +0xb0 is Present, 0x141c41622)
141dab75b  MOV RCX,qword ptr [RAX]            ; device vtable
141dab75e  MOV RAX,qword ptr [RDI]            ; pass vtable
141dab761  MOV RBX,qword ptr [RCX + 0x90]     ; device->vtable[0x90]
141dab76b  CALL qword ptr [RAX + 0x40]        ; pass->vtable[0x40]() -> a class id
141dab775  XOR R8D,R8D
141dab77a  CALL RBX                           ; device->CreateCommandList(classId, 0)
141dab781  MOV qword ptr [RDI + 0x18],RAX     ; pass+0x18 = the command list
```

So `ExecutePassList`'s `cmdlist->vtable[0x248](cmdlist, kind)` and this section's `+0xc8`/`+0x68` slots are
all methods of **`rd3d::CCommandList12`** (the class name is the engine's own log string
`0x1451f8000 "rd3d::CCommandList12::Create"`, source `…\RenderEngine\DirectX12\Command\CommandList12.cpp`
at `0x1451f8020`). Reading the chain again with that identity:

```
141f09363  MOV RAX,qword ptr GS:[0x58]        ; TLS block
141f09381  MOV RDI,qword ptr [RAX]
141f093a8  MOV RAX,qword ptr [R14 + RDI]      ; R14 = 0x1560 -> [TLS+0x1560] = the pass-list container
141f093ac  MOV RCX,qword ptr [RAX + 0x28]     ; container+0x28 = the current pass's COMMAND LIST
141f093b0  MOV RAX,qword ptr [RCX]            ; its vtable
141f093b3  CALL qword ptr [RAX + 0xc8]        ; commandlist->vtable[0xc8](gx, 1, 1)
```

`[TLS+0x1560]` holds the pass-list container (`0x141c421ac`), and `container+0x28` is written by
`ExecutePassList` from `pass->+0x18` (`0x141c4220c MOV qword ptr [RBX+0x28],RCX`), i.e. the object
created above. That class's vtable is `0x1451f0590` (RTTI `.?AVZDW`, 82 slots), with derived vtables
`0x1451f3d10` (`.?AVZFN`) and `0x1451f53a0` (`.?AVZJI`) overriding `+0xc8`; the base's `+0xc8`/`+0xd0`
are the same forwarder `0x141c89b40` (`refs 0x141c89b40` → slots `0x1451f0658`, `0x1451f0660`,
`0x1451f3de0`, `0x1451f5470`).

The derived `+0xc8` (`0x141d3b7d0`) is itself a forwarder, and this is as far as static reading goes:

```
141d3b7d0  ; cmdlist->vtable[0xc8](cmdlist, gx, 1, 1)
141d3b7e4  MOV RAX,qword ptr [RCX]                  ; the state's vtable
141d3b7f2  CALL qword ptr [RAX + 0x288]             ; = 0x141d42e80, a per-state update
141d3b7f8  MOV RCX,qword ptr [RBX + 0x1a8]          ; <-- the member whose +0x70 dispatches
141d3b802  INC dword ptr [RBX + 0x1c0]              ; a dispatch counter
141d3b80d  MOV RAX,qword ptr [RCX]
141d3b824  JMP qword ptr [RAX + 0x70]               ; tail-call member->vtable[0x70](member, gx, 1, 1)
```

So the real `Dispatch` is `member->vtable[0x70]` where `member = [state+0x1a8]`; the draw family is
therefore *one slot family further out*, and the argument-buffer consumption sits past that.

The class family, from its constructors and vtable wiring:

| item | evidence |
|---|---|
| base class vtable `0x1451f0590` (RTTI `.?AVZDW`, 82 slots) | ctor `FUN_141c89420`: `0x141c8942f LEA` + `*p = &0x1451f0590`; it initialises `+0x110/+0x118/+0x120` (the record fields of §2.4), two list sentinels at `+0xc0`/`+0xe8` (0x10-byte `HeapAllocate` each), `dword +0xb0 = 0x12`, `qword +0xb8 = -1` |
| derived vtable `0x1451f3d10` (`.?AVZFN`) | ctor `FUN_141d388d0`: `0x141d388dd CALL 0x141c89420`, `0x141d388e3 LEA` + `*p = &0x1451f3d10`, then `*(u32*)(p+0x34) = 4` (`+0x1a0`), **`p[0x35] = 0` (`+0x1a8`)**, `*(u32*)(p+0x38) = 0` (`+0x1c0`), and a 16 × `0x4b8` sub-state block init |
| the `+0x288` hook | `hex 0x1451f3f98` → `0x141d42e80`; it walks the 16 sub-states at stride `0x4b8` (`+0x4d68`, `+0x5220`, `+0x56d8`, …) and ORs bit 1 into each one's flag byte |
| the bind slot `+0x248` in this class | `0x1451f3f58 → _guard_check_icall`; i.e. the bind is **pure** here and overridden in a further derived class |

So `[state+0x1a8]` is a lazily assigned pointer to the command-emitting object. What it is **was not
established**. What the scans do say:

* the *store forms* exist — whole-image `48/49/4C/4D 89 ?? A8 01 00 00` returns hits in the render
  block (`0x141c43693`, `0x141c45635`, `0x141d162c8`, `0x141d2d2cd`, **`0x141d388fa`**, `0x141d4fbd2`,
  `0x141d8ab52`, `0x141e8eb9c`, `0x141e97881`, `0x141ec23c5`, …), but the first one inside a function
  I could read is the derived ctor's **zero-init** (`0x141d388fa`, in `FUN_141d388d0`), and
  `FUN_141c434e0` (which contains `0x141c43693`) does **not** show a `+0x1a8` store in its decompiled
  body — these byte hits are not all real field stores (the same mid-instruction false-positive class
  `AGENTS.md` warns about);
* **tooling caveat:** `searchbytes` with `--start/--end` returned **0 hits** for those same four
  patterns over `0x141b00000..0x14230000` while the whole-image scan finds them inside that range. Do
  not trust a range-filtered scan for an absence claim; re-run it without `--start/--end` and filter
  the addresses yourself.
* **Do not** read `[state+0x1a8]` by *load* pattern either: `searchbytes "48 8B 81 A8 01 00 00"`
  returns 14 hits, but they belong to different classes (e.g. `FUN_141d4ef90` uses `+0x1a8` for a
  lazily created 0xa0-byte technique object, `0x141d4efd0 HeapAllocate(0xa0)` / `0x141d4f010
  FUN_141d63bc0`).

**The next method for this link is not another byte scan.** Two reproducible options: (a) read the
member live — attach `ReadProcessMemory` during a frame (method 10, read-only, never a breakpoint) and
dump `[[[TLS+0x1560]]+0x28]+0x1a8` plus its first qword, which names the class by its vtable; or
(b) take the class from a RenderDoc capture of an `ExecuteIndirect` record and read the parent pass
object, then match it to a vtable from `engine-vtables.tsv` by slot count and code block.

### 2.6 The `ExecuteIndirect` call site — NOT FOUND

**Searched, no hit** (all commands in §7):

1. every string that could name the call: `find ExecuteIndirect`, `find indirect`, `find
   DrawArgs`, `find CommandSignature`, `find ArgumentType` over the inventory (110,261 raw strings);
2. RIP-relative and qword-slot references to all 10 cull-buffer names
   (prop: `0x1451ffaf8 PropGPUCull_Input`, `0x1451ffb70 PropGPUCull_DrawArgs`,
   `0x1451ffb88 PropGPUCull_Output`, `0x1451ffba0 PropGPUCull_InputDrawArgs`,
   `0x1451ffb50 cPropGPUCulledInstanceData`; model: `0x1451fe0c8`, `0x1451fe150`, `0x1451fe168`,
   `0x1451fe180`, `0x1451fe1d0`). The **eight** `*GPUCull_*` names have **zero** references outside
   `.pdata` — the `RTT_*` pattern, i.e. an engine-side name map keyed numerically (see
   `RD3D-RTT-DEFINITIONS.md` §3 for the same effect); only the two `c…GPUCulledInstanceData` names
   are referenced, once each (`0x141da182e`, `0x141d958b1`), and both are the *instance* buffer, not
   the args buffer;
3. every access to the per-frame cull context fields (`0x8058`, `0x8060`, `0x8078`, `0x8090`, `0x80b0`,
   `0x80c8`) via byte patterns `80 ?? xx 80 00 00`: `+0x8058` → 1 site (`0x141f088c1`), `+0x8090` →
   2 sites (`0x141f079c4` read, `0x141f07f9c` write), `+0x8078` → 3 sites (`0x141f08222`,
   `0x141f083f3`, `0x141f08ac7`, all in the bind path);
4. `CALL qword ptr [reg+0x1c0]` / `[+0x1b8]` byte scans: the only hits inside the prop cull path are
   the two *bind* calls of §2.3, not a draw;
5. the command-signature literal: `searchbytes "14 00 00 00 01 00 00 00"` (ByteStride 20,
   NumArgumentDescs 1) → 3 hits, none a descriptor (`0x144fbd538`, `0x144fbd5c8` are inside hashed
   data, `0x1454e4d44` is a `{char[4],u32,u32,u32}` id table); `IMUL r,0x14` → 4 hits, all
   mid-instruction or unrelated (the prop one at `0x141f071b1` is inside the merge comparison
   `FUN_141f07120`).

So: the args buffer is proven to be **written** by the two compute shaders, proven to be **bound** as
a UAV at `0x141f08c10`, and proven to be **consumed as instance data** by the shadow vertex shader
(`prop_simple_pbr.fx:263-271`, `model_footer.fxh:55-58`) — but the CPU instruction that hands it to
`ExecuteIndirect` was not located. The dispatch of the *draw* is in the fixed-function pass path, not
in `CPropRenderContext.cpp` (`0x145210480` is that file's string), which is where the cull lives.
Implement against the layout in §2.1; do not claim a call-site address.

---

## 3. C3 — LOD predicate inputs

### 3.1 The quadtree predicate (`CreateTerrainQuadNode 0x141de21d0`)

```
141de2c04  MOVSS XMM0,dword ptr [RBX + 0x13c]   ; camera FOV
141de2c0c  MULSS XMM0,XMM1                      ; * 0.5      (XMM1 = [0x14550d700] = 0.5f)
141de2c18  CALL 0x144b9b450                     ; tanf  -> XMM0 = tan(fov/2)
141de2c25  MOVAPS XMM10,XMM0
141de2c80  MOVSS XMM1,dword ptr [0x14550d460]   ; 0.001
141de2c88  ADDSS XMM10,XMM10                    ; 2*tan(fov/2)
141de2c8d  MAXSS XMM1,XMM0                      ; max(0.001, distance)
141de2c91  MULSS XMM1,XMM10                     ; d * 2tan
141de2c96  DIVSS XMM2,XMM1                      ; error / (d * 2tan)
141de2ca0  CALL 0x141de3b60                     ; K
141de2cab  DIVSS XMM6,XMM0                      ; P = (error/(2tan*d)) / K
141de2caf  MOVSS XMM0,dword ptr [0x14550d868]   ; 1.0
141de2cb7  COMISS XMM0,XMM6
141de2cba  SETNC R15B                           ; accept when 1.0 >= P
```

**CONFIRMED**: `P = (N / (max(0.001, d) · 2·tan(fov/2))) / K`, accept `P ≤ 1.0`
(`0x14550d868` = `0x3f800000` = 1.0). The numerator `N` is **not a shipped error field** and not even
a plain per-level error — it is a scalar blended across the recursion:

```
141de2bdc  MOVSS XMM0,dword ptr [RBX + 0x3c]    ; a view/camera float
141de2be1  ANDPS XMM0,XMM1                      ; fabs (XMM1 = 0x7fffffff mask)
141de2be4  MOVSS XMM1,dword ptr [0x14550dbec]   ; 4.0  (the powf exponent)
141de2be5  … SUBSS XMM2,XMM0                    ; base = X - |view+0x3c|
141de2bf3  CALL 0x1443fe4c0                     ; powf(X - |view+0x3c|, 4.0)
141de2c00  SUBSS XMM6,XMM0 / 0x141de2c10 MULSS XMM6,XMM1(0.5) / 0x141de2c14 ADDSS XMM6,XMM1
141de2c1d  MOVSS XMM2,dword ptr [0x14550d868]   ; 1.0
141de2c2e  SUBSS XMM2,XMM6                      ; 1 - w
141de2c37  MULSS XMM0,XMM6                      ; X * w        (X = [RBP-0x8])
141de2c3b  MULSS XMM2,dword ptr [RSP + 0x30]    ; (1-w) * N_prev
141de2c46  ADDSS XMM2,XMM0                      ; N = (1-w)*N_prev + w*X
141de2c56  MOVSS dword ptr [RSP + 0x30],XMM2    ; <- the value 0x141de2c96 divides
```

i.e. **`w = 0.5 + 0.5·powf(X − |view+0x3c|, 4.0)` and `N = lerp(N_prev, X, w)`**, with `X =
[RBP-0x8]` and `N_prev = [RSP+0x30]` stack locals. What `X` is has **not** been established (its
writer is outside the windows traced: `0x141de21d0..0x141de2260` writes only `[RBP-0x4]`). The
performance audit calls this quantity `error`; the arithmetic above is what the code does, and the
**semantic name is UNKNOWN** — do not implement it as "the shipped geometric error".

The predicate's accept flag is then tested together with the split/descend gates:

```
141de2f3a  TEST R15B,R15B            ; the P <= 1.0 accept flag from 0x141de2cba
141de2f3d  JNZ 0x141de2fa4           ; -> accept this node
141de2f3f  TEST AL,AL                ; children ready?
141de2f41  JNZ 0x141de2fa4
141de2f43  TEST RCX,RCX
141de2f46  JNZ 0x141de2fa4
141de2f48  MOV R11,qword ptr [RDX + 0x10]
141de2f4c  TEST R11,R11 / JZ 0x141de2fa4
141de2f51  MOV ECX,dword ptr [R11 + 0xe0]   ; the page-grid divisor for this node
141de2f71  DIV ECX                          ; pageX = (cell & 0x7ff) / divisor
```

(`0x141de2f68 AND EAX,0x7ff`, `0x141de2f75 AND R10D,0x7ff`, `0x141de2f7f AND R9D,0xf` are the
node's cell/level unpacking. The performance audit cites `0x141de2fed..0x141de3007` for these gates;
the instructions in *this* recovery are at `0x141de2f3a..0x141de2f4f` — the accept/split *behaviour*
is the same, the addresses differ.)

### 3.2 `K = 2^bias · 512 / hEff` (`GetTerrainLodPixelScale 0x141de3b60`)

```
141de3b66  MOV RCX,qword ptr [0x1462bc5e0]      ; view  (width @+0x18, height @+0x1c)
141de3b70  MOV RBX,qword ptr [0x1462bc5e8]      ; settings
141de3b7f  MOV EAX,dword ptr [RCX + 0x18]       ; width
141de3b82  MOVSS XMM1,dword ptr [RBX + 0xb0]    ; TerrainCacheSizeFactor
141de3b8a  MULSS XMM1,dword ptr [0x14550e010]   ; * 2304000.0
141de3b97  MOV EAX,dword ptr [RCX + 0x1c]       ; height
141de3ba2  MULSS XMM2,XMM0                      ; area = h * w
141de3ba6  COMISS XMM2,XMM1
141de3ba9  JBE 0x141de3bcc                      ; area <= budget -> no scale-down
141de3bab  DIVSS XMM1,XMM2 / SQRTSS             ; h *= sqrt(budget / area)
141de3bcc  MOVSS XMM0,dword ptr [0x14550df24]   ; 1200.0
141de3bd4  COMISS XMM0,XMM6
141de3bd7  JA 0x141de3bdc                       ; 1200 > h -> keep h
141de3bd9  MOVAPS XMM6,XMM0                     ; else h = 1200      <-- a CEILING
141de3bdc  MOVSS XMM1,dword ptr [RBX + 0x16c]   ; LOD bias
141de3be4  MOVSS XMM0,dword ptr [0x14550da48]   ; 2.0
141de3bec  CALL 0x1443fe4c0                     ; powf(2.0, bias)
141de3bf1  MOVSS XMM1,dword ptr [0x14550ded0]   ; 512.0
141de3bf9  DIVSS XMM1,XMM6                      ; 512 / hEff
141de3c02  MULSS XMM0,XMM1                      ; K = 2^bias * 512 / hEff
```

Constants decoded with `const`: `0x14550e010 = 2304000.0`, `0x14550df24 = 1200.0`,
`0x14550ded0 = 512.0`, `0x14550da48 = 2.0`, `0x14550d700 = 0.5`, `0x14550d460 = 0.001`,
`0x14550d868 = 1.0`. **CONFIRMED.** `hEff = min(h, 1200)` — the clamp at `0x141de3bd4/0x141de3bd9`
is a **ceiling on h**, so `K` has a **floor** of `2^bias·512/1200`. See §8 (correction).

### 3.3 `MinMeshLevel` / `MaxMeshLevel` — shipped `.rd3d` fields reached through the node's owner

```
141de2206  MOV RBX,qword ptr [RCX]              ; RBX = [node+0x00]  <-- the owner object
141de2240  CMP byte ptr [RBX + 0xe4],0x0        ; "levels valid" flag
141de2247  JZ 0x141de224d
141de2249  XOR ECX,ECX                          ; else floor = 0
141de224d  MOV ECX,dword ptr [RBX + 0xd8]       ; floor   = MinMeshLevel
141de2253  MOV EAX,dword ptr [RBX + 0xdc]       ; ceiling = MaxMeshLevel
141de2260  MOV dword ptr [RBP + -0x4],EAX
141de2c04  MOVSS XMM0,dword ptr [RBX + 0x13c]   ; the SAME object's camera FOV
```

**CONFIRMED** as offsets `+0x13c`/`+0xd8`/`+0xdc`/`+0xe4` on `[node+0x00]`, with a `+0xe4` "use shipped
levels" flag that forces floor 0. **Correction to the audit's wording:** the base is not "`island`" —
it is the object the node points at, and that object *also* carries the camera FOV at `+0x13c`
(cross-check: `0x141eba193 MOVSS XMM0,dword ptr [RAX+0x13c]` with `RAX = [0x1462bc808]` is the FOV in
`GetTerrainLodRadius`). The level values are island-derived — the reader
`CTerrainIsland_ReadRd3dHeader 0x141c72510` loads the strings `0x1451e9a98 "MinMeshLevel"` /
`0x1451e9ac8 "MaxMeshLevel"` at `0x141c72b5d` / `0x141c72b76` — but whether `[node+0]` is the island,
the session or a per-view cache is **not established**. The viewer already reads both
(`src/IslandEditor.Viewer/Terrain/TerrainNodeSelection.cs` `HeightBounds`).

The level records `{pagesX, pagesY}` at `mesh+0x48/+0x50` are what the page requests iterate:
`0x141ddce33 CMP dword ptr [RSI+RBP*0x8+0x4],R12D` (skip a level with `pagesY == 0`),
`0x141ddce3a MOV EAX,dword ptr [RSI+RBP*0x8]` (pagesX), and the request per `(x,y,level)` is
`0x141ddce60 CALL 0x141dde030` with the 5th argument `1` (`0x141ddce50 MOV byte ptr [RSP+0x20],0x1`)
— which **bypasses the 3-in-flight throttle** (`0x141dde06d CMP byte ptr [RSP+0xd0],0x0` /
`0x141dde075 JNZ` jumps over the `0x141dde07d CMP dword ptr [RBX+0x3088],0x3` test).

### 3.4 The per-frame chunk cap (`SelectVisibleTerrainChunks 0x141da64b0`)

```
141da64c4  MOV RAX,qword ptr [0x1462bc5e8]      ; settings
141da64ce  CMP byte ptr [RCX + 0x1d8],0x0       ; "disable bake limit this frame"
141da64d5  MOV EDX,dword ptr [RAX + 0x170]      ; cap = settings+0x170
141da64db  MOV EAX,0x270f                       ; 9999
141da64e0  CMOVNZ EDX,EAX                       ; flag set -> 9999
141da64e3  MOV dword ptr [RCX + 0x1a8],EDX      ; scene+0x1a8 = this frame's cap
...
141da6795  MOV EAX,dword ptr [R13 + 0x1a8]
141da679c  CMP dword ptr [R13 + 0x1ac],EAX      ; accepted >= cap ?
141da67a3  JNC 0x141da690d                      ; yes -> stop accepting
141da67df  INC dword ptr [R13 + 0x1ac]          ; accepted++
```

**CONFIRMED**: cap = `settings+0x170`, per-frame accepted counter = `scene+0x1ac`, per-frame cap copy
= `scene+0x1a8`, and the escape hatch is the `scene+0x1d8` byte (→ 9999). The cap is an *accept count*,
not a byte count.

### 3.5 Inputs, summarised

| input | value / formula | source | confidence |
|---|---|---|---|
| `N` (the P numerator) | `lerp(N_prev, X, w)`, `w = 0.5 + 0.5·powf(X − \|view+0x3c\|, 4.0)` | **computed** (`0x141de2bdc..0x141de2c56`); `X` = `[RBP-0x8]` **UNKNOWN** | **CONFIRMED arithmetic / UNKNOWN meaning** |
| `d` | distance to the quad, floored at `0.001` | computed (`0x141de2c80/0x141de2c8d`) | **CONFIRMED** |
| `tan(fov/2)` | camera FOV `view+0x13c`, `×0.5`, `tanf` | camera state | **CONFIRMED** |
| `K` | `powf(2.0, settings+0x16c) · 512 / min(h,1200)` | settings + viewport | **CONFIRMED** |
| `MinMeshLevel` | island `+0xd8` (or `0` when `+0xe4` set) | **shipped `.rd3d` header** | **CONFIRMED** |
| `MaxMeshLevel` | island `+0xdc` | **shipped `.rd3d` header** | **CONFIRMED** |
| chunk cap | `settings+0x170` (or `9999`) | settings | **CONFIRMED** |
| accepted counter | `scene+0x1ac` vs `scene+0x1a8` | per-frame scene state | **CONFIRMED** |

---

## 4. C4 — Pass order and targets

### 4.1 The executor (`ExecutePassList 0x141c42170`)

```
141c421b0  MOV RDI,qword ptr [RBX + 0x10]       ; pass list begin
141c421b4  MOV RSI,qword ptr [RBX + 0x18]       ; pass list end
141c421e0  MOV R12,qword ptr [RDI]              ; the pass
141c421ec  CMP byte ptr [R12 + 0xd],0x0         ; pass enabled
141c42203  MOV RCX,qword ptr [R12 + 0x18]       ; pass+0x18 = its command list (§2.5)
141c4221f  MOV EDX,dword ptr [R12 + 0x8]         ; pass kind id
141c42224  CALL qword ptr [RAX + 0x248]         ; cmdlist->vtable[0x248](cmdlist, passKind) = bind
141c4222a  MOV RAX,qword ptr [R12]
141c42231  CALL qword ptr [RAX + 0x28]          ; pass->execute(pass) -> bool
141c42234  TEST AL,AL / JZ next
141c42247  MOV R8,qword ptr [RSP + 0x60]        ; the engine
141c4224c  MOV ECX,dword ptr [R12 + 0x8]        ; pass kind
141c42251  MOV RDX,qword ptr [R8 + 0x318]       ; vector<recordVector*>
141c42258  MOV RAX,qword ptr [R8 + 0x320]
141c4225f  SUB RAX,RDX / SAR RAX,0x3
141c42266  CMP ECX,EAX / JNC next
141c4226e  MOV R14,qword ptr [RDX + RCX*0x8]    ; this pass id's record vector
141c4227b  MOV RBP,qword ptr [R14 + 0x8]
141c42281  SUB RBP,qword ptr [R14] / SAR RBP,0x5    ; 0x20-byte records
141c422b7  MOVZX EAX,byte ptr [RSI + RDI]       ; record+0x00 = renderer index
141c422bb  MOV RCX,qword ptr [R8 + RAX*8 + 0x230]   ; the renderer object
141c422cb  CALL qword ptr [RAX + 0x8]           ; renderer->vtable[8] gate
141c422e1  MOV RAX,qword ptr [RSI + RDI + 0x10] ; record+0x10 = per-renderer pass data
141c422f8  CALL qword ptr [RSI + RDI + 0x8]     ; record+0x08 = the callback
```

**CONFIRMED.** The render pass is therefore **not** a self-contained draw: it is a *bind + state
transition*, and the draws are issued by the 0x20-byte callback records registered per pass id
(`RegisterPass 0x141c3d9f0`: `{u8 rendererIdx @+0x00, fn @+0x08, this @+0x10, name @+0x18}`,
appended to `[[engine+0x348]…]`). The executor's `+0x318` vector is indexed by the pass kind, so
**a pass can own many callbacks and one pass id can own several passes' worth of records**.

### 4.2 The pass order

Registration is append-only and there is no sort field
([`ENGINE-PASS-INVENTORY.md`](ENGINE-PASS-INVENTORY.md) §1.1, **ADOPTED**: 70 `CALL 0x141c3d9f0`
sites, one of them in a 4-iteration loop = 91 records, 15 distinct pass ids `1,2,3,4,5,6,7,8,9,0xa,
0xb,0xd,0xe,0x10,0x12`). Spot-verified here at instruction level:

```
141c389cc  LEA RAX,[0x1451e3940] "Dynamic vegetation generation"
141c389d6  LEA R9,[0x14004ee00]                 ; callback = _guard_check_icall thunk
141c389e2  MOV EDX,0xe                          ; pass id 14
141c389ea  CALL 0x141c3d9f0
141c389ef  LEA RAX,[0x1451e3928] "Terrain (Z Pre-Pass)"
141c389f9  LEA R9,[0x141c39320]
141c38a05  MOV EDX,0xb                          ; pass id 11
141c38a0d  CALL 0x141c3d9f0
141c38a12  LEA RAX,[0x1451e3978] "Streets (Z Pre-Pass)"
141c38a1c  LEA R9,[0x141c39330]
141c38a28  MOV EDX,0xb                          ; pass id 11 (same pass, next record)
141c38a2d  MOV RCX,RBX
141c38a30  CALL 0x141c3d9f0
```

The order the *frame* sees is the order of `passList+0x10..+0x18`. **The pass objects are stored in an
array indexed by pass id**, at `engine+0x348`, and the builder `FUN_141c37c30` writes each slot by id
(not by append order):

```
141c37c30  FUN_141c37c30(engine) – 805 instructions, one block per pass id
  alloc 0xf8; *pass = &UNK_1451fb6e0; pass->vtable[8](pass, id, subId)
  MOV [ [engine+0x348] + 0x70 ], pass     ; id 0x0e, sub 0x0e
  MOV [ [engine+0x348] + 0x58 ], pass     ; id 0x0b, sub 0x25
  MOV [ [engine+0x348] + 0x68 ], pass     ; id 0x0d, sub 0x14   (+0x48/+0x50 aliased to it)
  MOV [ [engine+0x348] + 0x90 ], pass     ; id 0x12, sub 0x25   (compute / SSAO)
  MOV [ [engine+0x348] + 0x10/0x18/0x20/0x28/0x30/0x38/0x40/0x80 ], …   ; ids 2..8, 0x10
```

so id `k` is at `[engine+0x348] + 8k` (0x70 = 14·8, 0x58 = 11·8, 0x68 = 13·8, 0x90 = 18·8), and the
**creation order (14, 11, 13, 18, …) is not the frame order** — the frame order is the array index.
`ExecutePassList` does not sort; it walks the list it is given. Ascending-id order is therefore
**INFERRED from an id-indexed array whose entries are created out of order**, not read from a
comparator. The 91-row ordered table is
[`ENGINE-PASS-INVENTORY.md`](ENGINE-PASS-INVENTORY.md) §2 — do not duplicate it here; the **registration
ordinals** that matter for this contract (the audit's numbering, *not* pass ids) are: **2-7** the Z
pre-pass group (terrain/streets/decals/models/props), **8** SDSM screen-space analysis, **16-22** the
shadow casters (`Terrain Shadow` … `Props Shadow`), **23-27** reflection, **28** the main group's
15 sub-steps (Terrain, decals, Streets, Debug, Models, Props, Cloth, Distance Cluster, Underwater,
Physics, Ghost effects, Sky, transparent models, early particles, …), then SSAO, particles, water and
post. Within one pass id the registration order *is* the draw order.

### 4.3 Render targets: the `RTT_*` enum and the formats that are proven

A technique names its targets symbolically (`prop_simple_pbr.fx:447-459`
`technique PropShadow { RenderTarget = RTT_SHADOW; … }`, `:461-467`
`technique PropDefault { RenderTarget[0..2] = RTT_DEFAULT; … }`, `:479-491` `RTT_NORMALS`,
`:514-526` `RTT_REFLECTION`). The `RTT_*` literals have **no code references** — the mapping is a
compile-time enum and the engine indexes `char*[29]` numerically.

The name table is `char*[29]` at **`0x145f04be0`** (read here as bytes; the same base is used by
[`RD3D-RTT-DEFINITIONS.md`](../reference/testings/RD3D-RTT-DEFINITIONS.md) §3-§4):

| idx | name | string | idx | name | string |
|---:|---|---|---:|---|---|
| 0 | `RTT_BACKBUFFER` | `0x1451e4828` | 15 | `RTT_WATER_PARTICLES` | `0x1451e4e10` |
| 1 | `RTT_DEFAULT` | `0x1451e4818` | 16 | `RTT_FOAM_PARTICLES` | `0x1451e4e58` |
| 2 | `RTT_DEFAULT_WITHOUT_DEPTH` | `0x1451e4848` | 17 | `RTT_TERRAIN_BAKE` | `0x1451e4e40` |
| 3 | `RTT_NORMALS` | `0x1451e4838` | 18 | `RTT_TERRAIN_GRIT_BAKE` | `0x1451e4e90` |
| 4 | `RTT_SHADOW` | `0x1451e4d58` | 19 | `RTT_TERRAIN_BAKE_COMPRESS` | `0x1451e4e70` |
| 5 | `RTT_REFLECTION` | `0x1451e4d48` | 20 | `RTT_PROP_VISIBILITY_MAP_BLURRED` | `0x1451e4ec0` |
| 6 | `RTT_SSR` | `0x1451e4d78` | 21 | `RTT_PROP_DENSITY_MAP` | `0x1451e4ea8` |
| 7 | `RTT_OVERDRAW` | `0x1451e4d68` | 22 | `RTT_PROP_DENSITY_MAP_BLURRED` | `0x1451e4ef8` |
| 8 | `RTT_DEFAULT_DEPTH_COPY` | `0x1451e4d98` | 23 | `RTT_SCATTERING_VOLUMES` | `0x1451e4ee0` |
| 9 | `RTT_POST_INTERMEDIATE` | `0x1451e4d80` | 24 | `RTT_SCATTERING_VOLUMES_DEPTH` | `0x1451e4f30` |
| 10 | `RTT_SSR_BLUR` | `0x1451e4dc0` | 25 | `RTT_UNDERWATER_BUILDER` | `0x1451e4f18` |
| 11 | `RTT_SKY_CUBEMAP` | `0x1451e4db0` | 26 | `RTT_EQUIRECTANGULAR_COLOR` | `0x1451e4f60` |
| 12 | `RTT_PHYSICAL_WAVES_COLOR_0` | `0x1451e4df0` | 27 | `RTT_GI_SAMPLE` | `0x1451e4f50` |
| 13 | `RTT_PHYSICAL_WAVES_COLOR_1` | `0x1451e4dd0` | 28 | `RTT_UNKNOWN` | `0x1451e4f90` |
| 14 | `RTT_WATER_REFLECTION` | `0x1451e4e28` | | terminator | 0 at `0x145f04cc8` |

Formats, as **RF_* ids** (`ANNO1800-RENDER-FORMAT-IDS.md`; RF id → DXGI number in
`RD3D-RTT-DEFINITIONS.md` §5) — only the ones a 1800 forward renderer needs:

| target | colour | depth | evidence / confidence |
|---|---|---|---|
| `RTT_DEFAULT` (1) | `RF_R8G8B8A8_SRGB` (8) → DXGI 29; HDR `RF_R16G16B16A16F` (27) → 10 | `RF_D32FS8` (3) → 20 | `RD3D-RTT-DEFINITIONS.md` §5 row 1, **CONFIRMED** there |
| `RTT_DEFAULT_WITHOUT_DEPTH` (2) | as 1 | none | §5 row 2, **CONFIRMED** |
| `RTT_NORMALS` (3) | `RF_R11G11B10F` (32) → 26 | none | §5 row 3, **CONFIRMED**; created by `FUN_141e86360` |
| `RTT_SHADOW` (4) | **none** (colour slot not written → 0) | **`RF_D32FS8` (3)** | `FUN_141ea05d0`: `0x141ea0604 MOV EAX,[R14+0x1e4]` / `0x141ea060b MOV [RBP-0x49],EAX` (size, **from the shadow object**, not the backbuffer), `0x141ea060e/0x141ea0615` (height, `+0x1e8`), `0x141ea0618 MOV dword ptr [RBP-0x35],0x2`, `0x141ea061f MOV dword ptr [RBP-0x29],0x1`, `0x141ea0651 MOV dword ptr [RBP-0x2d],0x3`; the slot between kind and `0x2d` is never written → 0. **CONFIRMED values, INFERRED field mapping** (the `3` is `RF_D32FS8` and the target is depth-only per `prop_terrain.fx:774-778`, so 3 is the depth format). This supersedes `RD3D-RTT-DEFINITIONS.md` §6's NOT FOUND for this target. |
| `RTT_REFLECTION` (5) | **NOT FOUND** (colour slice) | `RF_D32FS8` (3) → 20 (depth slice) | §5 row 5 / §6 |
| `RTT_OVERDRAW` (7), `RTT_FOAM_PARTICLES` (16), `RTT_UNDERWATER_BUILDER` (25), `RTT_EQUIRECTANGULAR_COLOR` (26), `RTT_GI_SAMPLE` (27) | **never registered** (a pass that names one gets `SetupRenderTargetFormats → 0`) | — | §6 |

**1800 is forward-shaded**: there is no deferred G-buffer. The nearest equivalent is `RTT_NORMALS`
(a depth+normal prepass written by `TerrainNormalsDepth` / `PropNormalsDepth`, consumed by SSAO) —
`prop_simple_pbr.fx:479-491`, `terrain.fxh` techniques per
[`ENGINE-PASS-INVENTORY.md`](ENGINE-PASS-INVENTORY.md) §7. A contract must not model 1800 as
deferred; that split belongs to Anno 117 (`psTerrainDeferred`, per `AGENTS.md`).

Edges: `RenderTarget = RTT_SHADOW` is a **single** target and the pass writes **depth only** —
`prop_terrain.fx:774-778 renderstateblock sbPropShadow { ColorWriteEnable = 0x0; }`. Multi-target
passes declare `RenderTarget[0..2]` (`prop_simple_pbr.fx:463-465`). Passes declare
`Topology = TriList`, a `renderstateblock`, and a VS/PS pair; there is no explicit viewport or edge
constant in the technique block.

---

## 5. C5 — The per-thread message queue

### 5.1 The object and the three slots

The queue is `[[0x1462d6d58]+0x70] + threadSlot*8` — a per-thread `rd3d::CMessageQueue`, `0x88` bytes,
vtable `0x1451f1a60` (12 slots dumped here). The three protocol slots are **vtable offsets, not
opcodes**:

| slot | function | effect |
|---|---|---|
| `+0x30` (slot 6) | `0x141c36620` | **begin(opcode)** |
| `+0x38` (slot 7) | `0x141c36680` | **append(size, data)** |
| `+0x40` (slot 8) | `0x141c366e0` | **submit(flag)** — rewrites the header word only |

### 5.2 `begin` writes a bare opcode; `submit` packs the length into the same word

```
141c36620  ; begin(queue, opcode)
  if (queue->cap < 8)       queue->reserve(8)           ; [queue+0x18] < 8, via vtable+0x28
  queue->reserve(queue->write + 8)                      ; vtable+0x28
  *(u32*)(queue+0x24) = *(u32*)(queue+0x20)             ; message start = write offset
  *(u64*)(queue->buf + queue->write) = opcode           ; [queue+0x10] = buffer
  queue->write += 8                                     ; [queue+0x20]
  queue->count += 1                                     ; [queue+0x08]
```

```
141c366e0  ; submit(queue, flag)
  u32 start = *(u32*)(queue+0x24);
  u64 hdr   = *(u64*)(queue->buf + start);
  if (flag) hdr |= 0x4000000000000000;                 ; bit 62
  *(u64*)(queue->buf + start) = hdr | ((u64)(queue->write - start) << 9);
```

So a record is:

```
+0x00 : u64  header = opcode(bits 0..8) | totalBytes(bits 9..61) | flag(bit 62) | claimed(bit 63)
+0x08 : payload, as a sequence of { u32 byteCount; byte[byteCount]; } written by append()
```

```
141c36680  ; append(queue, size, data)
  if (queue->cap < queue->write + 4 + size) queue->grow(...)
  *(u32*)(queue->buf + queue->write) = size
  queue->write += 4
  memcpy(queue->buf + queue->write, data, size)
  queue->write += size
```

`totalBytes` **includes** the 8-byte header, because `submit` computes it as `write − start` after the
header was written. **CONFIRMED** (all three bodies at instruction level).

### 5.3 The reader unpacks the same word

```
141c36720  ; next(queue, u32* opcode) -> bool
  if (queue->cap == 0) return false                       ; [queue+0x18]
  for (;;) {
    if (queue->count == 0) return false                   ; [queue+0x08]
    *(u32*)(queue+0x24) = *(u32*)(queue+0x20);             ; message start
    u64 hdr = *(u64*)(queue->buf + queue->read);           ; [queue+0x10] + [queue+0x20]
    *opcode = (u32)hdr & 0x1ff;                            ; <-- 9-bit opcode
    queue->read += 8;
    queue->count -= 1;
    if (hdr >= 0) return true;                             ; bit 63 clear -> deliver
    if ((hdr >> 0x3e) & 1) {                               ; bit 62 set
        *(u64*)(queue->buf + messageStart) = hdr | 0x8000000000000000;
        return true;
    }
    queue->read = messageStart + (u32)(hdr >> 9);          ; skip this record's payload
  }
```

**CONFIRMED**: opcode = 9 bits (`& 0x1FF`), length = `hdr >> 9`, bit 62 = the `submit` flag, bit 63 =
the claim/skip marker written by the reader.

### 5.4 Drain → handler dispatch

`DrainRenderMessageQueue 0x141c45f30(manager, queue, threadSlot, last)`:

```
  saved = manager->{+0xa0, +0xa8, +0x140};
  manager->+0xa8 = queue; manager->+0xa0 = threadSlot;
  manager->+0x140 = [[manager+0x110] + slot*8];      ; save the current per-slot object
  if (queue) {
     *(u64*)(queue + 0x20) = 0;                 ; read offset reset
     count = *(u64*)(queue + 0x8);              ; snapshot
     while (queue->next(&opcode))                 ; slot +0x48 => 0x141c36720
         ProcessRenderMessage(manager, opcode);  ; 0x141c46150
     *(u32*)(queue + 0x8) = count;              ; count restored (drain is not destructive)
  }
  restore the three saved fields;
  if (last) [[manager+0xb0] + slot*4] += 1;
```

One branch is elided: when the drained queue *is* the manager's `+0x158` object, the loop iterates
through `FUN_141c36aa0` with `FUN_141e965f0` between messages instead of `queue->vtable[0x48]`; the
opcode extraction and the handler call are identical in both arms.

`ProcessRenderMessage 0x141c46150` is the opcode switch:

```
141c4616f  CMP EDX,0x152
141c46175  JA 0x141c53638                          ; out of range -> default
141c4617d  LEA RCX,[0x140000000]
141c46184  MOV EDX,dword ptr [RCX + RAX*0x4 + 0x1c53648]   ; jump table, 0x153 entries
141c4618b  ADD RDX,RCX
141c4618e  JMP RDX
```

**CONFIRMED**: the opcode table is `0x141c53648`, **0x153 entries**, opcodes `0x00..0x152`, each a
32-bit RVA relative to the image base. Handlers are `rd3d::CRenderInterface::Process*` (recorded in
[`READER-COMMAND-STREAM.md`](../readers/READER-COMMAND-STREAM.md) §5-§7; known opcodes: `0x81`
session-create-terrain with 3×`u32`, `0x83` session-load-island, `0x76` cut-tree).

---

## 6. Implementation checklist

Each item names the contract it satisfies and the file it touches. Order = the order that pays (C1/C3
before C2/C5), matching the audit's W1→W2→W3→W5.

1. **C1** — Replace `TerrainHeightPages.Cache.cs:10 SynthesizedCacheLimit => int.MaxValue` with a
   byte budget on the *same unit the engine counts*: `u16` index bytes + 16-byte-unit vertex bytes +
   `0x70`-byte record bytes (§1.5). Keep `int.MaxValue` only behind an explicit `--no-evict` flag, and
   print `RenderOmission` when the budget is disabled.
2. **C1** — Implement `on_page_complete` exactly as §1.6: decrement the in-flight counter, touch to
   MRU, then while `bytes > 0x5000000` walk the LRU **tail** and evict the first entry that fails the
   keep test. Keep an entry iff `level < levelCount` **and**
   (`trunc((baseRes << level) · scale + 0.5) >= 128` **or** `level == levelCount - 1`); everything else
   is evictable. The test must use the island's own `+0xac`/`+0xb0`, not a viewer constant.
3. **C1** — Make the 3-in-flight page throttle a real counter (`cache+0x3088` equivalent) and give the
   explicit level-request path the engine's bypass (`141dde06d`), so a forced prefetch is not
   throttled while a visibility-driven request is.
4. **C1** — In `Dx12Viewer.cs:46 EngineResidencyBudget` / `Dx12Viewer.Terrain.cs:58`, stop dividing
   80 MiB by a 512² RGBA8 page. The 80 MiB is a *CPU packed-page* budget (§1.5); the normal-page
   array is a separate GPU resource with its own rule and must not be sized from `0x5000000`.
5. **C3** — Feed `TerrainNodeSelection.Select` from the shipped per-node bounds (`MinYArray`/
   `MaxYArray`, already read) instead of `BuildBounds(terrain)`, so it runs before the mesh exists.
6. **C3** — In `TerrainNodeSelection.PixelScale` (`:110`), implement `hEff = min(h, 1200)` — the
   engine's constant is a **ceiling**, and `K` therefore has a floor (§3.2, §8). Assert the value in
   the log with the `0x141de3b60` reference.
7. **C3** — Keep `MinMeshLevel`/`MaxMeshLevel` sourced from the `.rd3d` header (`island+0xd8/+0xdc`)
   and honour the `+0xe4` "levels invalid → floor 0" flag; never substitute a default ladder.
8. **C3** — Add the per-frame chunk cap: `cap = settings+0x170` (from the quality tier, not a literal),
   `accepted` counter per frame, hard stop at `accepted >= cap`, escape flag for the debug/bake path
   (`scene+0x1d8` → 9999).
9. **C4** — Model the frame as the engine does: a list of passes, each with `enabled`, a state bind,
   and an execute that returns bool, followed by per-pass callback records. The viewer's current
   `Dx12Viewer.Frame.cs` linear sequence is the equivalent of the callback list, not of the pass list;
   when refactoring, keep the observable order from `ENGINE-PASS-INVENTORY.md` §2 and log the pass ids.
10. **C4** — Bind `RTT_SHADOW` as **depth-only `RF_D32FS8` → `DXGI_FORMAT_D32_FLOAT_S8X24_UINT` (20)**,
    sized from the engine's own shadow object (`FUN_141ea05d0`: `[this+0x1e4]` × `[this+0x1e8]`,
    1 mip), and print that source in the log. The engine's value is now established (§4.3), so a
    different viewer format must be labelled a **viewer rendering rule**, not left silent.
11. **C2** — Instance props/plants by `(mesh, material id)` first (`Dx12Viewer.Props.cs:1270` is the
    per-instance `DrawIndexedInstanced(indexCount, 1, …)`; `Dx12Viewer.ShippedPlants.cs:924` is the
    only instanced path today). This is the ~2× the audit measured, not 10×.
12. **C2** — If GPU culling is implemented, copy the *shadow* contract, not a camera cull: the
    engine's cullers test the shadow partition split planes and the light-space clip volume, write a
    20-byte `DRAWINDEXED` record per batch with `InterlockedAdd` on the instance count, and the VS/PS
    clip per partition. Do **not** describe this as the main-camera cull — §2.1.
13. **C2** — Size the argument buffer as `batchCount * 20` and the input-args buffer as
    `batchCount * 16`, and keep the `cXXXCullNumObjects` / `cXXXCullingEnabled` pair as the only
    root constants (8 bytes).
14. **C5** — Only if load/frame overlap is attempted: implement the 8-byte header
    (`opcode | len<<9 | flag<<62`), `u32`-length appends, and a non-destructive drain that restores the
    count (§5.4). Do not invent an opcode table; reuse `0x141c53648`'s range and log unknown opcodes.

---

## 7. Reproduce

```
# C1 residency
ghidra.ps1 recover 14f9937f0
ghidra.ps1 disasm 0x14f9937f0 0x14f993956
ghidra.ps1 disasm 0x141ddcd00 0x141ddcec6          # levelCount magic + page requests
ghidra.ps1 verify 141ddc1a0                        # the byte sum
ghidra.ps1 decomp 141ddc310 141ddc430
ghidra.ps1 hex 0x1526aa0d8 0x10                    # the 8 code bytes XORed with 0x2e6415376063ed2f
ghidra.ps1 disasm 0x141dde030 0x141dde0d0          # 3-in-flight throttle
ghidra.ps1 hex 0x14550d700 0x8                     # 0.5f

# C2 indirect / cull
ghidra.ps1 recover 141f087a0 && ghidra.ps1 disasm 0x141f08880 0x141f08c6b
ghidra.ps1 recover 141f07920 && ghidra.ps1 disasm 0x141f07920 0x141f07a89   # the Props Shadow pass callback
ghidra.ps1 verify 141c8b860                                                  # {0,a,b,q} -> cmdlist->vtable[0x68]
ghidra.ps1 decomp 141c8b740 141c8b7f0
ghidra.ps1 vtable 0x1451f0590 84                                             # the CCommandList12 vtable family
ghidra.ps1 refs 0x141c89b40                                                  # 4 slots = base + 2 derived vtables
ghidra.ps1 decomp 0x141c899c0 --create                                       # vtable+0x68 = per-batch constant write
ghidra.ps1 decomp 0x141d3b7d0 --create                                       # vtable+0xc8 -> [cmdlist+0x1a8]+0x70
ghidra.ps1 verify 141dab710                                                  # pass+0x18 = device->vtable[0x90](id,0)
ghidra.ps1 decomp 141c89420 141d388d0                                        # base / derived ctors
ghidra.ps1 vtable 0x1451fb6e0 10                                             # the pass class; slot 1 = init
ghidra.ps1 disasm 0x141f09300 0x141f09400          # Dispatch at +0xc8, groups = (n+511)>>9
ghidra.ps1 disasm 0x141da0540 0x141da074e          # PROP_CULLER_THREAD_GROUPS_X = 0x200
ghidra.ps1 disasm 0x141c3b000 0x141c3b270          # per-frame cull buffer names
ghidra.ps1 decomp 141f07fc0 141ed6720              # the 5 named-resource lookups
ghidra.ps1 recover 141ed5290                       # Model Shadow, the same shape
reference\shaders\1800\data\shaders\fx\prop_culler.fx:87-96, 238-239
reference\shaders\1800\data\shaders\fx\model_culler.fx:76-85
# vtable filter used to find the family (no JVM):
#   Import-Csv docs\anno1800\engine\engine-vtables.tsv -Delimiter "`t" |
#     ? { $_.first_slot -match '^0x141[cdef]' -and [int]$_.slots -ge 74 }

# C3 LOD
ghidra.ps1 disasm 0x141de2bf0 0x141de2cd0          # P, K call, accept at 1.0
ghidra.ps1 disasm 0x141de3b60 0x141de3c10          # K = 2^bias*512/min(h,1200)
ghidra.ps1 disasm 0x141de2240 0x141de2268          # Min/MaxMeshLevel + 0xe4 flag
ghidra.ps1 disasm 0x141da64c0 0x141da64f0          # cap = settings+0x170
ghidra.ps1 disasm 0x141da6780 0x141da67e8          # accepted vs cap
ghidra.ps1 const 0x14550d868 0x14550df24 0x14550e010 0x14550ded0 0x14550da48

# C4 passes / targets
ghidra.ps1 disasm 0x141c42170 0x141c42320          # executor
ghidra.ps1 disasm 0x141c389c0 0x141c38a30          # RegisterPass sites
ghidra.ps1 decomp 141c37c30                        # the id-indexed pass array at engine+0x348
ghidra.ps1 hex 0x145f04be0 0x100                   # the RTT_* name table
ghidra.ps1 disasm 0x141ea05d0 0x141ea0688          # RTT_SHADOW: size +0x1e4/+0x1e8, format 3

# C5 message queue
ghidra.ps1 decomp 141c36620 141c36680 141c366e0 141c36720
ghidra.ps1 decomp 141c45f30                        # drain
ghidra.ps1 disasm 0x141c46150 0x141c461c0          # opcode range + jump table
ghidra.ps1 vtable 0x1451f1a60 12
```

---

## 8. Corrections to `ENGINE-PERFORMANCE-2026-11-13.md`

| # | audit said | contract says | evidence |
|---:|---|---|---|
| 1 | `0x5000000` is the budget over **"compressed mesh payload"** (§3.2, W2) | the counter is **packed, not compressed** data: `u16` indices, 16-byte-unit vertices, `0x70`-byte records, counted at vector **capacity** plus per-record sub-arrays. No deflate/BC step exists in the sum. | `0x141ddc1f7..0x141ddc238`, `0x141ddc260..0x141ddc284` (§1.5) |
| 2 | the level-count term `uVar7` is **INFERRED** "computed through an obfuscated multiply in `.text1`" (§3.3) | **CONFIRMED, exact**: the obfuscation is 8 code bytes at `0x1526aa0d8` XOR `0x2e6415376063ed2f` = `0x6666666666666667` (÷40 magic); `levelCount = (end−begin)/0x28`, and the same magic is loaded literally at `0x141ddcd93`. | §1.3 |
| 3 | the eviction "walks the LRU list from the tail" | **CONFIRMED, and the direction matters**: touch inserts at the **head** (MRU); the scan steps `node+0x8` (`prev`) from the sentinel, so it starts at the **tail** (LRU) and stops at the MRU head. | `0x14f993872/0x14f9938a0`, `FUN_141ddc310` insert (§1.6) |
| 4 | `K` uses `hEff` "floored at **1200**" (§4.1) | it is **capped** at 1200: `COMISS 1200,h; JA keep; else h = 1200` → `hEff = min(h, 1200)`, so `K ≥ 2^bias·512/1200`. A floor of 1200 would have made `K` unbounded. | `0x141de3bcc..0x141de3bd9` (§3.2) |
| 5 | `prop_culler.fx` / `model_culler.fx` are **"GPU instance culling"** for the frame, feeding the bulk of the geometry (§5.2, W3, §6.2) | they are **shadow-partition cullers**: the tests are the SDSM split plane + light-space clip volume, one instance emitted **per partition** (up to 4), and the partition index is injected into the instance constants. The defines are `ENABLE_PROP_SHADOW_GPU_CULLING` / `ENABLE_MODEL_SHADOW_GPU_CULLING`. No camera-frustum test exists in either shader. | `prop_culler.fx:161-257`, `model_culler.fx:159-249`, `functions_prop.fxh:7`, `0x1452104d8`, `0x1451eb688` (§2.1) |
| 6 | the `Dispatch` **and** `ExecuteIndirect` pair was not decompiled; "capture proves they run, not where they are issued" (§9) | **`Dispatch` found and its receiver identified**: `0x141f093b3 CALL qword ptr [RAX+0xc8]` on the **per-pass command list** (`pass+0x18 = device->vtable[0x90](id,0)`, `0x141dab74f..781`), groups `(count+0x1ff)>>9`, 512 from `PROP_CULLER_THREAD_GROUPS_X`; that class's `+0xc8` tail-jumps to `[cmdlist+0x1a8]->vtable[0x70]` (`0x141d3b7d0`). The batch record `{0,a,b,q}` is a **per-batch constant write**, not a draw (§2.4). **`ExecuteIndirect` itself still NOT FOUND**, with five scans (§2.6) and bounded to that two-hop chain. | §2.3, §2.4, §2.5, §2.6 |
| 7 | `Dx12Viewer.Props.cs:1230` is the per-instance draw | line has moved: `src/IslandEditor.Viewer/Rendering/Dx12Viewer.Props.cs:1270` (`DrawIndexedInstanced(indexCount, 1, 0, 0, 0)`); the only instanced path is `Dx12Viewer.ShippedPlants.cs:924`. `ShadowPass.cs:258/333` are the other single-instance draws. | grep over `src/IslandEditor.Viewer` (§6 item 11) |
| 8 | residency counter unit "buys many more pages than 80 MiB of RGBA would" | true, but the ratio is **exact and computable**: the counted bytes are the *page's own buffers*, so a page's cost is `2·indexCount + 16·vertexCount + 0x70·recordCount`. Use that formula, not a page count. | same as #1 |
| 9 | the P numerator is called **"`error`"** (a geometric error) throughout §4.1 | it is a scalar **blended across the recursion**: `N = lerp(N_prev, X, w)` with `w = 0.5 + 0.5·powf(X − \|view+0x3c\|, 4.0)`; `X`'s origin is unestablished. Keep the formula, drop the name. | `0x141de2bdc..0x141de2c56` (§3.1) |
| 10 | `RTT_SHADOW`'s format was **NOT FOUND** (`RD3D-RTT-DEFINITIONS.md` §6, adopted by §4.3 of this contract's first revision) | **found**: `FUN_141ea05d0` builds the target with `[this+0x1e4]`×`[this+0x1e8]` size, kind `2`, mips `1`, depth format **`3` = `RF_D32FS8`**, colour slot unwritten. | `0x141ea0604..0x141ea0651` (§4.3) |
| 11 | the pass list was assumed to be an **append-only vector** built in id order (`ENGINE-PASS-INVENTORY.md` §1.1: "registration order is within-pass order") | both statements hold, but the pass *objects* are stored in an **id-indexed array at `engine+0x348`** and created out of id order (14, 11, 13, 18, …), so frame order comes from the index, not from creation time. | `0x141c37c30` (§4.2) |

Not a correction, but a scope note: the audit's §6.2 calls the engine's unit of submitted work "two
sides (CPU record, GPU indirect)". Contract C5 shows the CPU record and C2 the GPU record; the link
between *one island document record* and *one cull batch* is **not** established (no traced code path
from `opcode 0x83` to a cull batch).

---

## 9. What is not established, and what was searched

| item | status | search performed |
|---|---|---|
| the `ExecuteIndirect` call site (and the per-pass argument buffer it is given) | **NOT FOUND, bounded to a two-hop virtual chain on the per-pass command list**: `pass+0x18` = `device->vtable[0x90](classId,0)` (`0x141dab74f..0x141dab781`); that object's `+0xc8` (`0x141d3b7d0`) tail-jumps to `[cmdlist+0x1a8]->vtable[0x70]`. The class of `[cmdlist+0x1a8]`, and hence that slot's code, is the only missing link | `find` over `strings,named,imports,functions,sections` for `ExecuteIndirect`, `indirect`, `DrawArgs`, `CommandSignature`, `ArgumentType`, `Cull`; `refs` on all 10 cull-buffer strings (only `cPropGPUCulledInstanceData` @`0x141da182e` and `cModelGPUCulledInstanceData` @`0x141d958b1` have refs); byte scans `80 ?? 58/78/90 80 00 00`; `CALL [reg+0x1b8/0x1c0/0x1c8/0x1d0]` scans; command-signature literal `14 00 00 00 01 00 00 00` (3 hits, none a desc); `IMUL r,0x14` (4 hits, mid-instruction); forwarder thunks `48 8B 41 ?? 48 8B 00 FF A0` / `48 8B 49 ?? 48 8B 09 FF A1` (0 hits); 82-slot vtable filter (3 with 82 slots → the `0x1451f0590` family); `refs 0x141c89b40` (4 slots); `searchbytes "48 8B 81 A8 01 00 00"` (14 hits, different classes) |
| the class of `[cmdlist+0x1a8]` (the object whose `vtable+0x70` is the real `Dispatch`) | **UNKNOWN**, but the *command-list* class is pinned: base vtable `0x1451f0590` (ctor `FUN_141c89420`), derived `0x1451f3d10` (ctor `FUN_141d388d0`, zeroes `+0x1a8`); its `+0x248` bind is pure in that class (`_guard_check_icall`), so the concrete class created by `device->vtable[0x90]` is a further generation that overrides the bind and presumably assigns `+0x1a8` | searched: `refs` on both vtables (2 hits each, both inside their own ctors); `refs 0x141c899c0` (only the base `+0x68`) and `refs 0x141d3b7d0` (only `0x1451f3dd8`) — derived classes do not share slot values; whole-image `48/49/4C/4D 89 ?? A8 01 00 00` (hits, mostly zero-inits/unrelated); vtable-address immediates (0 hits — vtables are only RIP-relative); **`engine-vtables.tsv` cannot enumerate it**: of 113 RTTI vtables whose `+0x248` is not a stub, **none** has a render-block `+0x248` (filter `slots>=74` and `0x141b00000 <= q(vt+0x248) <= 0x14230000` → 0), so the concrete command-list vtable has no RTTI record. Next step: dynamic (§2.5, last paragraph) |
| `searchbytes --start/--end` reliability | **DEFECT (tooling), reproduced twice**: `searchbytes "4C 89 ?? A8 01 00 00" --start 0x141b00000 --end 0x14230000 --limit 30` → **0 hits**, while the same pattern without the range flags returns hits *inside* that range (`0x141d388fa`, …) and its hit list even begins below the requested start (`0x1402aa772`) — so the range is not applied as a VA filter. Every absence claim in this document that used `--start/--end` is **suspect** and is marked accordingly; re-run without the range flags and filter the addresses by hand | §2.5, §2.6 |
| the meaning of the byte store `0x14f99382f MOV byte ptr [RDX+0x8],0x0` on an LRU node | **UNKNOWN** | it conflicts with `FUN_141ddc310`'s use of `node+0x8` as `prev`; only the one site writes a byte there |
| cache fields `+0x38/+0x48/+0x60/+0x68` | **CONFIRMED** | instruction-verified in this revision (`verify 141ddc310`, `disasm 0x141ddc430`) — see §1.1 |
| the pass-list container's ordering | **INFERRED** | `ExecutePassList` does not sort; the pass objects are stored by id at `engine+0x348` (`0x141c37c30`), so index order = frame order; the loop that materialises `passList+0x10..+0x18` from that array was not located |
| the producer of the LOD numerator (`N`) | **UNKNOWN (semantics) / CONFIRMED (arithmetic)** | traced `0x141de2bdc..0x141de2c56`; `X = [RBP-0x8]` is a stack local whose writer is outside the traced window, `N_prev` is the recursion's own `[RSP+0x30]`; no shipped field is involved |
| `view+0x3c` (the float the numerator's weight depends on) | **UNKNOWN name** | read at `0x141de2bdc MOVSS XMM0,dword ptr [RBX + 0x3c]` with `RBX` = the same object whose `+0x13c` is the FOV (`0x141de2c04`) |
| the DXGI format of `RTT_SHADOW` | **RESOLVED** (was NOT FOUND): depth format `3 = RF_D32FS8`, colour slot unwritten, size `[shadow+0x1e4]×[shadow+0x1e8]`, 1 mip | `0x141ea05d0` at instruction level; field mapping INFERRED (§4.3) |
| what the `{0,dword,dword,qword}` record at `cmdlist->vtable[0x68]` is | **RESOLVED**: not a draw — it is the **per-batch constant write** (`0x141c899c0`: store to `state+0x110/+0x118/+0x120`, 4 floats at `+0x150`, then 0x14 bytes through `[state+0x148]->vtable[0x38/0x40/0x48/0x50]`), i.e. `cbXxxFast.cXxxBatchDataOffset` | `0x141c899c0` (§2.4) |
| whether `submit(flag=1)` (bit 62) has a second meaning beyond "re-deliver" | **INFERRED** | the reader's bit-62 arm sets bit 63 and returns true; no other consumer of bit 62 was found |
| which of the two prop dispatches is `PropCullInit` vs `PropCull` | **INFERRED** | counts are confirmed (16-byte records → batches; object count) and the shaders' `SV_DispatchThreadID` usage matches; no instruction names the technique |
