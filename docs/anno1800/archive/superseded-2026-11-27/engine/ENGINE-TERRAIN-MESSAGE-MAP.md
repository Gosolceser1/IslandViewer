# Anno 1800 — terrain / session message map (the engine's island reader interface)

Game: 1800        Topic: engine
Status: current
Last verified: 2026-11-08 (mtime)
Supersedes: -        Superseded by: -

Extracted from `Anno1800.exe` (image base `0x140000000`) by parsing the two dispatch tables, not by
guessing:

- **names**: pointer array at `0x1451f0d10`, index = opcode (`qword` → string);
- **handlers**: **4-byte RVA** array at `0x141c53648`, index = opcode (entry `i` at `+i*4`);
- drained by `FUN_141c45f30` → `FUN_141c46150` (jump table) → `rd3d::CRenderInterface::Process*`.

The jump table is 4-byte RVAs (an 8-byte read produces packed values and is wrong — verified: the RVA
`0x1c4bf6d` occurs exactly once, at index 143 = `0x8f`).

## 1. The table

| opcode | name | handler (case address) |
|---:|---|---|
| `0x7f` | `SESSION_CREATE` | `0x141c4b4f7` |
| `0x80` | `SESSION_DELETE` | `0x141c4b57b` |
| `0x81` | `SESSION_CREATE_TERRAIN` | `0x141c4b5cb` |
| `0x82` | `SESSION_DELETE_TERRAIN` | `0x141c4b689` |
| `0x83` | `SESSION_LOAD_ISLAND` | `0x141c4b6d9` |
| `0x84` | `SESSION_CREATE_EMPTY_ISLAND` | `0x141c4b808` |
| `0x85` | `SESSION_FINALIZE_LOADING` | `0x141c4b8c3` |
| `0x86` | `SESSION_SAVE` | `0x141c4b913` |
| `0x87` | `SESSION_LOADED` | `0x141c4bb0a` |
| `0x88` | `SESSION_ACTIVATE` | `0x141c4bb92` |
| `0x89` | `SESSION_SET_PLAYABLE_AREA` | `0x141c4bbe2` |
| `0x8a` | `TERRAIN_INTERSECT` | `0x141c4bc66` |
| `0x8b` | `TERRAIN_RAY_INTERSECT` | `0x141c4bd22` |
| `0x8c` | `TERRAIN_SET_MATERIAL_SET` | `0x141c4be17` |
| `0x8d` | `TERRAIN_SET_SHADING_PARAMS` | `0x141c4be9b` |
| `0x8e` | `TERRAIN_REFRESH` | `0x141c4bee6` |
| `0x8f` | `TERRAIN_SET_NODE_DATA` | `0x141c4bf6d` |
| `0x90` | `TERRAIN_SET_MATERIAL_DATA` | `0x141c4c14a` |
| `0x91` | `TERRAIN_SET_GRIT_DATA` | `0x141c4c363` |
| `0x92` | `TERRAIN_CLEAR_NODE_OBJECTS` | `0x141c4c493` |
| `0x93` | `TERRAIN_ADD_NODE_OBJECTS` | `0x141c4c58b` |
| `0x94` | `TERRAIN_SET_NORMAL_PAGE_DATA` | `0x141c4c70d` |
| `0x95` | `TERRAIN_SET_TINT_PAGE_DATA` | `0x141c4c87a` |
| `0x96` | `TERRAIN_UPDATE_TINT_BASE_MAP` | `0x141c4ca1f` |
| `0x97` | `TERRAIN_UPDATE_COARSE_HEIGHT_MAP` | `0x141c4cb16` |
| `0x98` | `TERRAIN_UPDATE_ACTIVE_MAP` | `0x141c4cc0d` |
| `0x99` | `TERRAIN_NOTIFY_HEIGHT_CHANGE` | `0x141c4cd02` |
| `0x9a` | `TERRAIN_SET_ISLAND_FLAGS` | `0x141c4cd87` |
| `0x9b` | `TERRAIN_DISABLE_BAKE_LIMIT_THIS_FRAME` | `0x141c4ce0e` |
| `0x9c` | `TERRAIN_ENABLE_MESH_CLUSTER_CACHE` | `0x141c4ce2c` |
| `0x9d` | `TERRAIN_SET_UNEVEN_PREVIEW` | `0x141c4ce86` |
| `0x9e` | `TERRAIN_VEGETATE_MASK_INITIALIZE` | `0x141c4cf46` |
| `0x9f` | `TERRAIN_VEGETATE_MASK_UPDATE` | `0x141c4cfca` |
| `0xe1` | `PHOENIX_BEGIN_EFFECT_ISLAND_SHADING` | `0x141c4f57e` |
| `0x12e` | `MISC_RENDER_TERRAIN_LINE` | `0x141c520f5` |
| `0x12f` | `MISC_RENDER_TERRAIN_LINE_INTERPOLATED` | `0x141c521ab` |

## 2. Posting: no direct `Begin` callers

An instruction-aligned scan of all **279,568** `.pdata` functions found **0** direct `call 0x141c36620`
(`CMessageQueue::Begin`). The engine posts through the queue vtable (`+0x30` begin, `+0x38` append,
`+0x40` submit), so a poster cannot be found by call target; it has to be found by the opcode value it
passes.

**Correction (2026-11-07, method 8):** the earlier statement here — "`0x8f` appears as an immediate
in only two instructions" — is wrong. A wildcard byte search for `MOV EDX,0x8f` returns **28** hits,
none of them a queue post; a further 4 "stack store" hits were mid-instruction false positives. The
conclusion is unchanged (the poster does not pass `0x8f` as an immediate to `begin`), but the count
must be quoted as 28, not 2. This is a data-flow question (method 3/4), not a wider byte search.

## 3. `0x8f` — the node-data handler, verified end to end

```
case 0x8f at 0x141c4bf6d: 8 payload reads through call [rax+0x50]
0x141c4bf99..0x141c4c0d4              slots 1..8 read into stack [rbp+0x594..+0x5b0]
0x141c4c130  mov edx,[rax]            node index = *slot1
0x141c4c135  call 0x141c648c0         handler (only real caller; the two DrainRenderMessageQueue
                                      byte-scan hits are CALL 0x141c46150, the dispatcher)
0x141c648c0  cmp edx,-1               no node
             node array [rcx+0x178]; flags [rcx+0x190]; test dl,0x20 / and dl,0x1f / cmp dl,0xc
0x141c64983  call 0x141dd9c60         node writer (only caller)
0x141dd9c60  node+0x28 = (short)f[0]; node+0x2a = (short)ceilf(f[1]) (0x14499c1dc); indices/vertices;
             bit 26 from f[3]
0x141c6498f  mov byte [gTerrainScene+0x1d8],1   (TERRAIN_DISABLE_BAKE_LIMIT_THIS_FRAME)
```

Payload slot map, read instruction by instruction (each slot is an 8-byte pointer into the message
buffer, dereferenced after the read):

| slot | stack | read site | passed as (handler param) | value the worker uses |
|---:|---|---|---|---|
| 1 | `0x594` | `0x141c4bf99` | `param_2` (EDX, `*ptr`) | node index |
| 2 | `0x598` | `0x141c4bfc6` | `param_3` (R8, `*ptr`) | packed node coordinate |
| 3 | `0x59c` | `0x141c4bff3` | `param_4` (R9D, `*ptr`) | page/level index |
| 4 | `0x5a0` | `0x141c4c020` | `param_5` | 16-byte-record array |
| 5 | `0x5a4` | `0x141c4c04d` | `param_6` | that array's count |
| 6 | `0x5a8` | `0x141c4c07a` | `param_7` | int16 array |
| 7 | `0x5ac` | `0x141c4c0a7` | `param_8` | that array's count |
| 8 | `0x5b0` | `0x141c4c0d4` | `param_9` | `float[4]` = minY, maxY, height, flags |

The slot→parameter mapping is the one thing a reader must get right; the `n` in "8 reads" is the number
of `call [rax+0x50]` sites (`0x141c4bf99`, `0x141c4bfc6`, `0x141c4bff3`, `0x141c4c020`,
`0x141c4c04d`, `0x141c4c07a`, `0x141c4c0a7`, `0x141c4c0d4`), and the handler's five stack arguments
land at `[rsp+0x20..0x40]`. The mapping was read from the instructions above, not from the decompiler's
parameter list.

## 4. Payload layout per handler

Reads = `call [reg+0x50]` payload reads in the dispatcher case; `handler` = the function the case calls.

| opcode | name | reads | handler |
|---:|---|---:|---|
| `0x8c` | `TERRAIN_SET_MATERIAL_SET` | 2 | `0x141c646c0` |
| `0x8d` | `TERRAIN_SET_SHADING_PARAMS` | 1 | `0x141c647c0` |
| `0x8e` | `TERRAIN_REFRESH` | 2 | `0x141c64810` |
| `0x8f` | `TERRAIN_SET_NODE_DATA` | **8** (node index + 7) | `0x141c648c0` |
| `0x90` | `TERRAIN_SET_MATERIAL_DATA` | 9 | `0x141c649a0` |
| `0x91` | `TERRAIN_SET_GRIT_DATA` | 5 | `0x141c64da0` |
| `0x92` | `TERRAIN_CLEAR_NODE_OBJECTS` | 4 | `0x141c64f90` |
| `0x93` | `TERRAIN_ADD_NODE_OBJECTS` | 6 | `0x141c650b0` |
| `0x94` | `TERRAIN_SET_NORMAL_PAGE_DATA` | 6 | `0x141c65170` |
| `0x95` | `TERRAIN_SET_TINT_PAGE_DATA` | 7 | `0x141c65220` |
| `0x96` | `TERRAIN_UPDATE_TINT_BASE_MAP` | 4 | `0x141c652e0` |
| `0x97` | `TERRAIN_UPDATE_COARSE_HEIGHT_MAP` | 4 | `0x141c65380` |
| `0x98` | `TERRAIN_UPDATE_ACTIVE_MAP` | 4 | `0x141c65420` |
| `0x99` | `TERRAIN_NOTIFY_HEIGHT_CHANGE` | 2 | `0x141c655c0` |
| `0x9a` | `TERRAIN_SET_ISLAND_FLAGS` | 2 | `0x141c65770` |
| `0x9b` | `TERRAIN_DISABLE_BAKE_LIMIT_THIS_FRAME` | 0 | inline (1 store) |
| `0x9c` | `TERRAIN_ENABLE_MESH_CLUSTER_CACHE` | 1 | inline (3 stores) |
| `0x9d` | `TERRAIN_SET_UNEVEN_PREVIEW` | 3 | `0x141c65800` |
| `0x9e` | `TERRAIN_VEGETATE_MASK_INITIALIZE` | 2 | `0x141c658d0` |
| `0x9f` | `TERRAIN_VEGETATE_MASK_UPDATE` | 4 | `0x141c65960` |

`0x8f`'s eight payload slots occupy stack `0x594…0x5b0`; the handler receives the node index in `edx`
(`*slot1`), the packed coordinate in `r8` (`*slot2`), the page/level index in `r9d` (`*slot3`), and the
other four values on the stack at `[rsp+0x20]`…`[rsp+0x40]` (see the slot map in §3).

## 5. Where each message writes (island offsets)

The handlers are thin: they check the node type (`cmp cl,0xc` / `cmp dl,0xc`) and call a worker. The
worker's `add rcx, <offset>` names the island field it writes:

| message | worker | island field |
|---|---|---|
| `0x94 SET_NORMAL_PAGE_DATA` | `0x141dda370` | `island+0x4c0` (normal-page array), accessor `0x141dcfa70`, page math `[rcx+0x28]`/`[rcx+0x38]` |
| `0x95 SET_TINT_PAGE_DATA` | `0x141dda5b0` | `island+0x5a0` (tint-page array), same accessor |
| `0x90 SET_MATERIAL_DATA` | `0x141dd8cd0` / `0x141dd9000` | `island+0x480`, result pointers at `+0x1b8` / `+0x1c0` |
| `0x8f SET_NODE_DATA` | `0x141dd9c60` | node `+0x28` / `+0x2a` (heights), indices/vertices, bit 26 from `f[3]` |
| `0x8c SET_MATERIAL_SET` | `0x141c646c0` | `island+0x2b8` (material set), clears `island+4`; call `0x141ddb400` |
| `0x8e REFRESH` | `0x141c64810` | `island+4` (dirty/refresh counter) |
| `0x96 UPDATE_TINT_BASE_MAP` | `0x141c652e0` | `island+0x5a0` (tint pages, base map) |
| `0x9a SET_ISLAND_FLAGS` | `0x141c65770` | `island+0xf0` = the flags word |
| `0x9d SET_UNEVEN_PREVIEW` | `0x141c65800` | `island+0xa0` (enable byte), `+0xa4`, `+0xa8` (preview params) |
| `0x92 CLEAR_NODE_OBJECTS` | `0x141c64f90` | node objects at `+0x50` |
| `0x93 ADD_NODE_OBJECTS` | `0x141c650b0` | call `0x141dd9e30` (object add) |

The node type is `0xc` for every handler examined; a node of another type is ignored.

## 6. What this gives the reader

Every island mutation the engine performs arrives through this table. For a complete reader the
payload layout of each handler is the next column: how many values it reads and where it stores them.
`0x8f` is done (8 values; two heights at `node+0x28/+0x2a`). `0x94`/`0x95` (normal/tint page data) and
`0x97` (coarse height map) are the ones a reader must match to the shipped pages.

## 7. Completion checklist for the `0x8f` poster (any order)

The poster is the function that calls `begin(0x8f)` on the per-thread `rd3d::CMessageQueue`. It is not
reachable by `call 0x141c36620` (nobody calls `Begin` directly), and `0x8f` is not an immediate at any
queue call site.

This table is a **checklist of questions a finished answer must close**, not a fixed order. Work from
whichever lead is cheapest — handler, payload, strings, shipped data, live values — and jump between
methods as the evidence dictates. The path this session actually took (handler → payload → senders) is
one route, not the method; the same rows can be filled from the producer side or from the data.

**Project facts that shape the workflow.** `ghidra.ps1 info` reports `analysis none`, `instructions 0`
for `ghproj_anim`: the listing holds no disassembly, so `xref`/`callers` are **exact PE byte scans**
(`E8 rel32`), `verify` disassembles on demand, and `decompile` is unaffected. Every byte-scan hit is a
candidate until `verify` shows the instruction at that address. Use a private clone
(`ghidra.ps1 clone ghproj_anim ghproj_<name>`), because the shared project is locked most of the time.

| # | question | how to close it | acceptance test |
|---:|---|---|---|
| 0 | Pin the binary and the tool state | `ghidra.ps1 --project <copy> info` | image base `0x140000000`, sha256 `c323fd6b…`, 1 program; record that analysis is empty so xref is a byte scan |
| 1 | Confirm the handler and its only entry | `disasm 0x141c4bf6d 0x141c4c148` (case), `callers 0x141c648c0` | the case loads the node index into `edx` and `call 0x141c648c0`; every byte-scan hit is listed and each one is disassembled |
| 2 | Read the payload, do not infer it | `disasm` the case from `0x141c4bf6d` to `0x141c4c14a` (next case) | count `call [reg+0x50]` reads and map each to `param_2…param_9`; the count must be **8** and must match the decompiled signature of `0x141c648c0` |
| 3 | Name the payload fields by their write sites | `decomp 0x141c648c0`, `decomp 0x141dd9c60` | each payload value is traced to a store: `f[0]→node+0x28`, `f[1]→node+0x2a`, `f[2]→node+0x40`, `f[3]→bit 26 of node+0x2c`, int16 array→`node+0x18+0x10`, 16-byte array→`node+0x18+0x28` |
| 4 | Prove those fields are read back as heights/mesh | `callers`/`xref` on the accessors of `node+0x28/+0x2a`; `decomp` the readers | a reader that consumes the int16 pair as terrain heights (e.g. the coarse-height or mesh builder) exists; otherwise the meaning stays INFERRED |
| 5 | Enumerate the senders | instruction-aligned scan of every `call [reg+0x30]` site, then `verify` each site | the list contains only verified `begin` call sites; classify each opcode argument as immediate, register, or computed. **Done 2026-11-07:** 550 begin+append sites in 467 functions; 325 have an immediate opcode; **0 pass `0x8f`**; only two fall in `0x8a`-`0x9f` (`0x9e` at `0x14f415151`, `0x9f` at `0x1407a6771`). The scan is `%TEMP%\opencode\posters3.py`, output in the shell log; it is a byte scan, so each row's begin/append instruction is still a candidate until disassembled |
| 6 | Filter by payload shape | `decomp` the candidates from step 5 | `append` may carry several values in one call, so the test is the **appended byte total**, not the call count: it must equal what the case reads (one node index + 7 values, 4/8 bytes each, including two buffer pointers and two counts). A candidate whose payload sizes cannot produce that is out |
| 7 | Evaluate the computed opcode | `dossier <candidate>`, `decomp`, `emu <candidate> REG=val` | the expression that reaches `rdx` at the `+0x30` call evaluates to `0x8f` for the terrain-node path, and the same expression evaluates to the other terrain opcodes for the sibling paths |
| 8 | Prove the producer end to end | `decomp` the candidate; `fields`/`stores` on it | the candidate produces the two arrays (16-byte vertex records, int16 index array) and the min/max pair, and passes their pointers/counts into the appends; the call chain candidate → `begin` is shown instruction by instruction |
| 9 | Cross-check with the resource names | `xref 0x14520d840` (`TerrainNodeVB`), `xref 0x14520d850` (`TerrainNodeIB`) | the two buffers the poster's data ends up in are the ones allocated at `0x141eb9400` / `0x141eb9650`; this ties the payload to the GPU buffers but does **not** identify the poster |
| 10 | Optional runtime confirmation | `ReadProcessMemory` / live read **not** inside the render loop; log at `0x141c648c0` | the captured `edx` (node index), `r8` (`*slot2`), `r9d` (`*slot3`) and the four stack values match the static model on a known island; the captured return address is `0x141c4c13a` |

Rule for every row: the result is written as `0xADDR — instruction / decompiled line`, and a row whose
test does not pass is `NOT FOUND`, never a plausible function name.

## 8. Confirmed facts vs hypotheses (state at this writing)

**Confirmed by decompilation in this session** (each line is in the decompiled text, not inferred):

1. `0x141c648c0` is the `0x8f` worker. `param_2` is the node index. `0xffffffff` takes the
   `DAT_1462bc740+0x10` path; otherwise `island+0x178` is the node-pointer array and `island+0x190`
   the per-node flag bytes (`&0x20` skips the node; `&0x1f == 0xc` selects it). It calls
   `0x141dd9c60` once and sets `*(DAT_1462bc670+0x1d8) = 1`.
2. `0x141dd9c60` writes: `node+0x28 = (short)f[0]`, `node+0x2a = (short)ceilf(f[1])`
   (`0x14499c1dc` is `ceilf`, not "round"), `node+0x40 = f[2]`, bit 26 of `node+0x2c` from `f[3]`;
   clears then fills `nodeData+0x10` with `param_7` int16 values and `nodeData+0x28` with `param_5`
   16-byte records; calls `RecycleTerrainBakeSlice()` when `node+0x20 != 0`.
3. The protocol is `begin(opcode)` → `append(4, &word)` repeated → `submit(1)`, shown literally by the
   known `0x81` poster `0x140288620` (`0x1402886a7` = `call [vtbl+0x30]`, three `+0x38`, one `+0x40`,
   fallback `ProcessSessionCreateTerrain`).
4. `0x141dde390` reads the node record: `node+0x28`/`+0x2a` are the int16 MinY/MaxY with default
   `0xfffffc19` (−999); `node+0x2c` is the packed field word (material/grit bits, bit 26); the field
   names are the `UNK_145201d34`, `UNK_145201d90`, `UNK_145201da0`, `UNK_145201da8`, `UNK_145201db0`
   string pointers.
5. `cbTerrainNode` = `0x145201a10`, `TerrainNodeVB` = `0x14520d840`, `TerrainNodeIB` = `0x14520d850`
   exist in `.xtext` (inventory `strings.tsv`).
6. String xrefs (byte scan, one hit each): `TerrainNodeVB` → `0x141eb959a` in `FUN_141eb9400`;
   `TerrainNodeIB` → `0x141eb9758` in `FUN_141eb9650`; `cbTerrainNode` → `0x141de4a91` in
   `BindTerrainPassResources`.
7. `FUN_141eb9400` is a cached, next-power-of-two buffer allocator: it keys a tree on
   `next_pow2(param_2)`, sets descriptor fields `0x10` and `0`, charges `size * 4` bytes, and creates
   the buffer named by `UNK_14520d840` (`TerrainNodeVB`) through `[DAT_1462bc810 vtbl+0x98]`.
   `0x10` is the same per-element stride as the `param_5 * 0x10` copy in `0x141dd9c60`.
8. `cbTerrainNode` sits in `BindTerrainPassResources`, i.e. the name is a **constant-buffer** binding,
   not a FileDB field name. It must not be quoted as a record schema.
9. Worker instructions (not the decompiler's phrasing): `0x141dd9df6 CVTTSS2SI EAX,[RBP]` →
   `0x141dd9dfb MOV word [RBX+0x28],AX` (**trunc**); `0x141dd9dff MOVSS XMM0,[RBP+4]` →
   `0x141dd9e04 CALL 0x14499c1dc` (`ceilf`) → `0x141dd9e0e CVTTSS2SI` → `0x141dd9e12 MOV word
   [RBX+0x2a],AX` (**ceilf then trunc**). This is the instruction-level form of the method-9
   cross-test (`MinY = trunc`, `MaxY = ceilf`).
10. `node+0x20` is the bake slice: the worker calls `0x141ddfdd0` (`RecycleTerrainBakeSlice`) when it
    is non-zero (`0x141dd9df1`), and `EvictTerrainBakeNode 0x141eb9dc0` recycles the same field
    (`plVar4[4]`, i.e. `node+0x20`) before returning the node data to its free list. `EvictTerrainBakeNode`
    has one caller, `0x141de5c1d`.
11. **Poster inventory (550 sites, 467 functions):** no `begin` passes `0x8f` as an immediate, and the
    terrain range `0x8a`-`0x9f` is almost absent (two hits, `0x9e` and `0x9f`). Either the `0x8f`
    producer computes the opcode, or the shipped game does not post this message on the render queue.
    Both remain open; the earlier assumption that a poster exists is now **not established**.

**Hypotheses — each one has the test that would settle it:**

| hypothesis | status | test |
|---|---|---|
| `param_4/param_5` are 16-byte vertex records | SUPPORTED: the `TerrainNodeVB` allocator (`0x141eb9400`) also uses stride `0x10`; not yet proven that the same buffer is the destination | read the consumer of `nodeData+0x28` and match the buffer handle |
| `param_6/param_7` are int16 indices (`TerrainNodeIB`) | INFERRED from the int16 copy and the separate `TerrainNodeIB` allocator `0x141eb9650` | decompile `0x141eb9650`, confirm the element type and which `nodeData` field receives it |
| `param_3` in the handler is a packed `x | y<<32` node coordinate | INFERRED from `(uint)param_2`, `param_2>>0x20` indexing a page | step 4: match against the page/node accessor used by the streamer |
| the poster is the terrain node builder that reads the node record | HYPOTHESIS — `cbTerrainNode` is a constant buffer, so it is **not** evidence of a record reader | steps 8–9: the poster must read the level arrays / `.tmc` page bytes; the string xrefs cannot identify it |
| the `0x8f` opcode is an enum expression (not a literal) | CONFIRMED that no `mov edx,0x8f` reaches a queue call; the *form* of the expression is UNKNOWN | step 7 (`emu` on the candidate, evaluate the argument) |
| `0x141c46070` / `0x141c460da` (`DrainRenderMessageQueue`, byte scan) are further call sites of `0x141c648c0` | **FALSIFIED**: both are `CALL 0x141c46150`, the jump-table dispatcher; the byte scan matched an overlapping `E8 rel32`, not a call to the handler | — |

**Disassembly closes the "only caller" question.** `0x141c46070: CALL 0x141c46150` and
`0x141c460da: CALL 0x141c46150` (both inside `DrainRenderMessageQueue`); the only real call to
`0x141c648c0` is `0x141c4c135`, in the `0x8f` case of `ProcessRenderMessage`. This is the recorded
example of method 5 overriding method 8: a byte-scan hit is a candidate, not a caller.

## 9. Report in the methodology format (`docs/process/ANNO1800-ANNO117-RE-METHODOLOGY.md` §8)

```text
Game: Anno 1800
Function: 0x141c648c0
Role: TERRAIN_SET_NODE_DATA handler (consumer side)
Evidence:
- 0x141c53648[0x8f] = 0x141c4bf6d                          (jump table, 4-byte RVA)
- 0x141c4bf99..0x141c4c0d4   8x CALL qword [rax+0x50]      (payload slots 1..8)
- 0x141c4c130 MOV EDX,[RAX]  with RAX=[rbp+0x17e0]         (node index = *slot1)
- 0x141c4c135 CALL 0x141c648c0                             (only real caller)
- 0x141c648c0 CMP EDX,-1; nodes [rcx+0x178]; flags [rcx+0x190]; AND DL,0x1f / CMP DL,0xc
- 0x141c64983 CALL 0x141dd9c60                             (only caller)
- 0x141dd9c60: node+0x28=(short)f[0]; node+0x2a=(short)ceilf(f[1]) via 0x14499c1dc;
              bit 26 of node+0x2c = f[3]; node+0x40=f[2]; int16 array -> nodeData+0x10;
              0x10-stride array -> nodeData+0x28
- 0x141c6498f MOV byte [[0x1462bc670]+0x1d8],1              (bake-limit flag)
Verification: instructions + jump table + decompilation + byte-scan call sites disassembled
Conclusion: consumer side CONFIRMED; producer side NOT FOUND (see §7 step 5-8)
```

Completeness checklist for this investigation (methodology §9):

| required item | state |
|---|---|
| boundaries | CONFIRMED — handler `.pdata` `1c648c0..1c6499b`, worker `141dd9c60` |
| callers / dispatch | CONFIRMED — case `0x8f` `0x141c4bf6d`; only real call `0x141c4c135` |
| execution conditions | CONFIRMED — node type `0xc`, flag bit 5 skips, `edx == -1` takes the global path |
| parameters / structures | CONFIRMED for the 8 slots (table in §3); meaning of `param_5/7` patterns INFERRED |
| input producer | **NOT FOUND after a stated scan** — 550 `begin` sites, 467 functions, 0 with `0x8f` immediate; computed opcode or unused message |
| original data source | UNKNOWN — level arrays vs `.tmc` page bytes |
| transformations | PARTIAL — copies and field writes known; upstream computation unknown |
| final consumers | CONFIRMED that `node+0x28/+0x2a` are written; who reads them is INFERRED (`BindTerrainPassResources` binds the constant buffer `cbTerrainNode`) |
| independent check | PARTIAL — instructions + jump table + string xrefs; shipped-data cross-test not done |
| open unknowns | the poster, the source of the vertex/index arrays, the `param_3` coordinate packing |

## 9. Producer pass, 2026-11-08 — still NOT FOUND, and the wire format is now exact

**Wire format (proven from the queue class).** The reader object at `[ctx+0xa8]` is the same
`CMessageQueue` (vtable `0x1451f1a60`) used in read mode:

- slot `+0x48` = `0x141c36720` — next message: `opcode = *(u64)header & 0x1ff`;
- slot `+0x50` = `0x141c367a0` — one argument: `size = *(u32*)cursor; cursor += 4; *out = cursor; cursor += size`.

Control: case `0x81` reads 3 arguments and its poster `0x140288620` appends 3 × 4 bytes, so
**read count == append count**. `0x8f` reads **8** arguments (`0x141c4bf99`…`0x141c4c0d4`).

**The 8 fields:** 1 node index (u32, `-1` = current); 2 node key `x | y<<32` (u64); 3 level index
(u32); 4 vertex-buffer pointer (u64); 5 vertex count (u32); 6 index-buffer pointer (u64); 7 index
count (u32); 8 **`float[4]` pointer**. The two heights are `f[0]` and `f[1]` of field 8:
`0x141dd9df6 CVTTSS2SI EAX,[RBP]` → `node+0x28` (trunc), `0x141dd9dff MOVSS XMM0,[RBP+4]` /
`0x141dd9e04 CALL 0x14499c1dc` (ceilf) → `node+0x2a`. `f[2]` is `UsedMaterialBits`
(`0x141ddf353`), `f[3]&1` sets `node+0x2c` bit 26.

**Producer: NOT FOUND after a wider scan.** 390 begin+append+submit functions (513 begin sites):
opcodes seen are `1…137` and `158…338` — **`0x8f` never occurs**. The terrain region
`0x141d00000–0x141f7ffff` references the queue root `0x1462d6d58` **zero** times. Also negative:
`mov rdx,0x8f` (1 site in `.text1` VM junk), opcode from memory (`mov edx,[rip+d]`, aligned dword/u64
`0x8f`, global stores, pre-built headers), 8-append messages (only `0xb2`/`0xb7` at `0x141b9c3b0`),
and forward traces from `MinYArray`/`MaxYArray` through `0x141dd6890`, `0x141dbdec0`, `0x141dbeeb0`,
`0x141dde390`, `0x141ddecd0`.

**Conclusion:** in this build `0x8f` is either dead (handler and writer live, reached only from the
dispatch table) or its opcode comes from runtime data not initialised in the image. No producer
address is claimed.

**Are the heights the arrays or the mesh? INFERRED.** The writer stores them where the `.rd3d` level
reader stores `MinYArray`/`MaxYArray` (`0x141de1889 MOV word [R9+0x28]`, `0x141de18a3 MOV word
[R9+0x2a]`) and quantises with the same rule (trunc/ceil), which is the identity on the shipped i16
arrays. A copy would show `CVTSI2SS` on `word [reg+0x28/+0x2a]`; a mesh derivation would show a
`MINSS/MAXSS` sweep over the 16-byte vertices. Neither was found. The resulting shorts are the same
either way, so the viewer's vertex binning and the engine's node heights agree in value.
