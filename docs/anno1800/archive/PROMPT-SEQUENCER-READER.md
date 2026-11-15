# Prompt for Claude — how to find the engine's real island *sequencer*

Game: 1800        Topic: archive
Status: historical
Last verified: 2026-11-07 (mtime)
Supersedes: -        Superseded by: -

Paste below the line. It states what is already proven (so you don't re-derive it), what is still
unknown, and the specific method question I want answered.

---

## Goal

I need the **complete, ordered load sequence** the engine uses to get an island from the shipped
archives onto the screen — the "sequencer": which function calls which, in what order, from the
moment a session asks for an island to the moment the terrain is drawable.

Then I need to prove that my reimplementation follows that same sequence, and to detect the stages it
silently skips.

## Environment

- Target: `Anno1800.exe`, ~430 MB PE, x64, no PDB, RTTI obfuscated to four-letter codes.
- Ghidra 12.2 + PyGhidra. A wrapper exists at `tools\annore\ghidra.ps1` with:
  `info decomp disasm xref funcs grep corpus vtable ptrstr hex const role callees callers fields verify py-query`
- A pre-decompiled text corpus (`named.c`, `renderer.c`) with `// ==== 0xADDR name` headers, for fast
  grepping before paying for a Ghidra run.
- 5,121 functions are named from 9,415 of the engine's own log strings
  (`namespace::Class::Method`); the rest are `FUN_xxxxxxxx`.

## What is already proven (do not re-derive)

1. **Container.** An island `.a7m` file begins with `Resource File V2.2` — it is an RDA archive
   holding exactly two entries: `rd3d.data` and `gamedata.data`.
2. **Direction predicate.** The FileDB archive object carries its direction in the byte at
   `doc+0x40`. Proven in the int accessor `0x1400997c0`:
   `1400997dd CMP byte ptr [RCX+0x40],0x0` → `!= 0` = LOAD (`140099825`), `== 0` = STORE
   (`14009983a CALL 0x140098e50`). The **setter of that byte is not traced.**
3. **Direction-polymorphic serializers.** `0x141dd6890`, `0x141de0c00` and `0x141dde390` each branch
   on `doc+0x40`. For `0x141dd6890` the tree build happens only on the parse arm (`141dd737d`).
4. **`rd3d.data` header** = parse arm of `0x141dd6890`. Settings block at `CTerrainIsland+0xa4`;
   `GridWidth +0x00`, `GridHeight +0x04`, `NodeSize +0x08`, `UnitScale +0x0c`, `PageSize +0x2c`,
   `TintPageSize +0x30`, `Min/MaxMeshLevel +0x34/+0x38`, `NodesPerMeshCluster +0x3c`,
   `HeightPageBorderTexels +0x44`; `Terrain/Version` must equal 2 or the read aborts
   (`0x141dd6f79`). Levels: `LevelSizeX/Z` at `level+0x18/+0x1c`, `NodeSizeWS` at `level+0x20`.
5. **Node record** 0x30 bytes: `+0x10` island*, `+0x18` cluster*, `+0x20` resource*,
   `+0x28` MinY int16, `+0x2a` MaxY int16, `+0x2c` packed x/z/level/HasMesh.
   `MinY`/`MaxY` are **bounds only** — four consumers, all box tests, none in vertex reconstruction.
6. **Height page** `.ctt` reader: `CHeightPage::DeserializeCTT` `0x141dd11e0`, single caller
   `0x141dcf9bd`. `_CTT` + u32 uncompressed size + zlib at +8.
7. **PropGrid lives in `rd3d.data`, not `gamedata.data`**: `FUN_141efe3b0` reads `"PropGrid"`
   (`0x141efe40c`), called from `rd3d::CSession::ProcessResource` `0x141dbe188`. Records are
   0x40 bytes each (Index/Position/Rotation/Scale/Color/AdaptTerrainHeight).
8. **Mesh `.tmc`** chain is mapped but **not direction-gated**:
   `0x141ddcbe0 → 0x141ddbe80 → 0x141e238b0 → 0x141ddecd0 → 0x141e0ed00`.
   Vertex is 16 bytes: uint16 xyz, uint16 u, unorm8 normal, byte v-lo, unorm8 tangent, byte v-hi;
   indices uint16.
9. **Vertex transform** proven from the shipped shader and confirmed on the CPU:
   `positionOS = PositionOS * (UnitScale, 1/256, UnitScale) + (0, -128, 0)` then
   `IslandPositionToWS` (2×2 XZ rotation + translation from `island+0x44..0x58`).
   CPU twin at `0x141dd84f5` / `0x141dccb50`. Final Y is overwritten by the height map
   (`terrain.fxh:735-755`), so stored Y never reaches world space.
10. **Terrain constants b0** (`cbTerrainRenderParams`) producer: `FUN_141de4da0`, 80 bytes at `+0x30`,
    uploaded verbatim (`141de50b9/50bd/50c6/50d8`). `cTrnUnitScale` = `island+0xb0` (`141de4f3e`).
    **b1 `cbTerrainNode` producer is UNKNOWN.**

## What the command stream settles

There is no dispatcher table. Commands are posted to a per-thread **`rd3d::CMessageQueue`**
(`0x88` bytes, vtable `0x1451f1a60`, `RenderEngine/Common/MessageQueue.cpp`) through three vtable
slots:

```
vtable+0x30  begin(opcode)         0x141c36620
vtable+0x38  append(size, data)    0x141c36680
vtable+0x40  submit                0x141c366e0
```

`submit` rewrites one header word in a plain memory buffer. The frame thread (slot 0) drains it in
`FUN_141c45f30` and dispatches through the jump table `0x141c53648` (opcodes `0..0x152`) to
`rd3d::CRenderInterface::Process*`; the island loader posts from slot 9. Drain order is FIFO inside
one queue; queues are indexed by thread slot, not by insertion order.

Known opcodes: **`0x81` = session-create-terrain** (`FUN_140288620`, **3 × u32** payload:
`WorldSizeX`, `WorldSizeY`, `sessionObjectId`, submit arg 1; reads
`141c4b66f`/`141c4b665`/`141c4b65b`) and `0x76` = a regrow/tree operation
(`rdgs::CRegrowManager::CutTree` `0x1408d59c0`). Full evidence:
`docs/anno1800/readers/READER-COMMAND-STREAM.md` §0-§7.

The ordered part inside one session is still the direct-call chain
**create → document hand-off → submit** (`FUN_1411762d0`), which is a partial order, not a full
sequencer.

## Status after the first probes (tested, not assumed)

Three structural hypotheses were tested and **all three were falsified**. Record them so they are not
re-tried:

1. *"`ProcessSessionCreateTerrain` `0x141c63620` is a vtable slot, so a dispatcher exists."*
   **False.** Its DATA ref is from the PE exception table: `RUNTIME_FUNCTION` #74,578 of 279,568,
   table RVA `0x19a52000` (data directory 3). The third field is `UNWIND_INFO`
   (`0x145b02778` starts `0x11` → version 1). Every function has one of these.
2. *"`0x159b2c7d4` is a message registration array with name descriptors."*
   **False.** Same table. `{Begin, End, UnwindInfo}` at 12-byte stride; `End` sits just below the next
   `Begin` (`0x1c633fd` then `0x1c63400`).
3. *"`FUN_1411762d0` is a scheduler hub (work list or state field)."*
   **False.** It is 53 lines / `0x10D` bytes with no loop, no switch on a state constant, no list.

### What is proven instead

The only real edges are **direct calls**, and they establish a total order inside one straight-line
section (`FUN_1411762d0`):

```
FUN_1402877a0                       get object
FUN_140288620(obj, ?, param_1+8, param_1+0xc)    terrain create
FUN_1411763e0(param_1)             document list -> render-job hand-off
thunk_FUN_14f8ed6a0(uVar3, uVar2, uVar6)         submit
```

So for a session's terrain the eager order is **create → document hand-off → submit**. That is a
PROVEN partial order from call edges, not from a table's appearance.

Callers of the two `ProcessSessionCreate*` handlers are plumbing, not dispatch: `FUN_140288620`
(250 B) is called both from the property setter `FUN_140288470` **and** from `FUN_1411762d0`;
`FUN_1403664f0` (868 B) has a single caller.

### What is still unknown

Not "where is the dispatcher" — that framing is unsupported. The open question is **what drives
`FUN_1411762d0`**: its single caller `FUN_14072f8c0` (three callers in the `0x14072xxxx`
session/resource layer, alongside the gamedata reader `FUN_14072f230`). Because `FUN_1411762d0` is
eager and unconditional once entered, eager-vs-streamed depends entirely on how often and under what
guard `FUN_14072f8c0` is called.

Also open: the `FUN_1400ea2a0` → `FUN_1402a84a0(*(lVar4+0x40), 5)` conditional job choice.
The terrain-create arguments are no longer open: `0x81` carries `WorldSizeX`, `WorldSizeY` and
`sessionObjectId` (three u32 reads at `141c4b66f`/`141c4b665`/`141c4b65b`).

## The original question

**How should I find that sequencer systematically, rather than by guessing at plausible call
graphs?**

I want a method, not a reading of the above. In particular:

1. **Where to anchor the search.** Is there a better root than `ProcessSessionCreateTerrain`? How do I
   distinguish the engine's *scheduler* (which drives stages) from the stages themselves, in a binary
   with almost no symbols? What structural signals identify a sequencer — a state machine, a stage
   enum, a task queue, a vtable of passes?

2. **How to establish order rather than mere reachability.** A call graph tells me who *can* call
   whom. What evidence establishes the *actual* order and the conditions? Consider: stage indices
   stored in an object, switch tables, vtable slot ordering, counters incremented per stage, log
   strings emitted at stage boundaries.

3. **How to prove a stage is mandatory.** If my viewer omits a stage, how would I detect that from the
   binary rather than from the visual result? What marks a stage as load-bearing?

4. **How to tell eager from lazy.** Terrain is streamed per node in this engine. What identifies the
   request/complete pattern, and how do I recover the request granularity (per page? per node? per
   LOD?) without watching the game run?

5. **Validation.** Given a proposed sequence, what is the cheapest binary evidence that it matches —
   short of a live capture? Is there a way to falsify a wrong order from static evidence alone?

6. **What to do when the chain crosses into GPU work.** Some stages are command-list submissions with
   no return value. How do I bound the CPU-side chain and know where it legitimately ends?

## Evidence standard I expect back

For any proposed sequence: function address, the instruction that establishes the ordering (not just
the call), the condition under which the stage runs, and PROVEN / INFERRED / UNKNOWN. A bounded
UNKNOWN with the searches performed is more useful than a plausible chain — this codebase has already
produced four functions mistaken for readers because a format string pointed at them, and two
documented "quirks" that were decompiler narrative rather than fact.

## Constraints

- Read-only analysis; the authoritative Ghidra project must not be modified.
- Interactive latency matters: a query should take seconds, not minutes, so a method that requires
  decompiling 272k functions is not viable.
- No live process capture is available (attaching a debugger inside the render loop has crashed the
  game before).
- The answer should be a method plus the concrete commands/steps, not a summary of the facts above.
