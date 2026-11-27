# How the engine prioritises — decompiled, not inferred

Game: 1800        Topic: engine
Status: current
Last verified: 2026-11-06 (mtime)
Supersedes: -        Superseded by: -

Status legend:

- **CONFIRMED** — read out of the decompiler at the cited address.
- **OPEN** — the data does not decide it; recorded as unknown rather than guessed.

This file replaces the earlier version. Several of its claims were inferred and are wrong; §0 lists them.

---

## 0. Retractions

| earlier claim | why it is wrong |
|---|---|
| `EndFrame` → `ExecutePassList` | `EndFrame` `0x141c412f0` never calls it. It calls `FUN_141c41f80` `0x141c41f80` in one branch and a single context flush in the other. `ExecutePassList` has **zero code xrefs**; it is only reachable through engine vtable slot `+0x10` (`0x1451f5648`). |
| "Pass order = registration order" | Registration order only orders the **records inside one pass**. Across passes, execution order is a hard-coded **pass → context assignment** in `FUN_141c37c30` `0x141c37c30`, plus a 4-thread split. |
| the 15-step linear chain (Z → SDSM → shadows → … → post) | There is no such chain. There are **5 contexts**, 4 of which run on worker jobs and one on the main thread. |
| `0x141c56340` = `FlushCommandLists` | **Refuted.** The binary contains no `FlushCommandLists` string at all. The body makes **zero calls**: it recomputes two float3 world points per node from a `(transform index, local offset)` pair, using `conjugate(q)/|q|²` then `position + rotate(q', scale*offset)`. It writes 6 floats (`+0x08..+0x1c`), not a 4×3 matrix. |
| `0x141c42b00` = `BeginFrameNoPass` / "pass-less path" | It clears two per-pass vectors (`pass+0x90 = pass+0x88`, `pass+0xc8 = pass+0xc0`) and then builds resource-dependency descriptors for the pass ids in `engine+0x360`. |

---

## 0.1 Where the GPU work is actually submitted — CONFIRMED

`CRenderInterface::EndFrame` `0x141c54c40` contains **no** `ExecuteCommandLists`. The submit path is one level down:

```
FUN_141d56480   per-frame command-manager executor (reached via vtable 0x1451f3590)
  ├ 0x141d56679, 0x141d566b6   cross-queue submits, then queue->Wait (+0x78)
  └ loop over the 4 queue types in table &DAT_1451f4150
        └ FUN_141d56a60(manager, queueIndex, vector<list*>*)
             0x141d56bf6  list->Close()                 [COM slot 9  = +0x48]
             0x141d56cc1  queue->ExecuteCommandLists()  [COM slot 10 = +0x50]
             0x141d56ce7  queue->Signal(fence, value)   [COM slot 14 = +0x70]
```

- The queue is `CCommandQueue12+0x8` (the raw `ID3D12CommandQueue*`), found via `manager+0xb8+index*8`.
- The submitted array is a **thread-local** `std::vector<ID3D12GraphicsCommandList*>` (`DAT_146421ad8`), filled from each wrapper's `+0x1a8` only when `wrapper+0x1c0 != 0`. A parallel TLS vector (`DAT_146421af8`) collects the matching allocators, and submit requires equal lengths (`0x141d56cb6`).
- So submission is **per queue type, in `DAT_1451f4150` order**, and within a queue it is the TLS append order — not a per-pass-context fixed order.

### `CRenderInterface::EndFrame` — authoritative call order (CONFIRMED)

| # | target | purpose |
|---:|---|---|
| 1 | `FUN_141dca050` | per-frame hook on the render-context object |
| 2 | `FUN_141d0f0f0` | hook when the job list is empty |
| 3 | `FUN_141efd4a0` | renderer pre-pass (skipped while `+0x388` pends) |
| 4,5 | `FUN_141c55b80` ×2 | flag-gated side passes (`+0x1cc` bits 0,1) |
| 6 | `(*DAT_1462bc670+0x8)()` | virtual query returning bool |
| 7 | `FUN_141da57b0` | conditional work gated by #6 |
| 8 | `slot->vtable[0x10](slot, 0)` | per frame-slot virtual, then `+0x4e30++` |
| 9 | `FUN_1400c9fe0` | 2-arg job helper |
| 10 | queued task `vtable[0]` per slot element | **drains deferred tasks** (the only flush-like step) |
| 11 | `FUN_141c56340` | link-endpoint recompute (§0) |
| 12 | `FUN_141c412f0` | `CRenderEngine::EndFrame` — draw lists + present |
| 13 | — | clears `+0x1d0` "frame running" |

---

## 1. Frame order — CONFIRMED

```
CRenderEngine::Create                0x141c3f7b0   (own log string "rd3d::CRenderEngine::Create", RenderEngine.cpp)
CRenderEngine::EndFrame              0x141c412f0
  ├ (engine+0x300 & 1) == 0  →  ctx->vtable[0x38]()                    one call, nothing else
  └ else                     →  FUN_141c42b00  0x141c42b00              reset per-pass RT lists + dependency descriptors
                                FUN_141db83c0 × 2
                                FUN_141c41f80  0x141c41f80              the real frame
```

`engine+0x300` bit 0 selects the path. The branch that does work is the `else` branch; the other branch issues a single context call.

### `CRenderEngine::Create` — what it builds (CONFIRMED)

| count | field | created by | stored at |
|---:|---|---|---|
| 40 | managers | engine vtable `+0x38` | `engine+0xf0` |
| 26 | renderers | engine vtable `+0x30` | `engine+0x230` |
| 6 | pass contexts | engine vtable `+0x40` → `FUN_141d1d480` | `engine+0x330` (vector) |
| 19 | pass-object slots | — | `engine+0x348` (vector) |
| — | pass record lists | — | `engine+0x318` (vector of vectors) |

Then, in this order: `FUN_141c37c30` (build pass objects and distribute them), `FUN_141c389b0` (`RegisterPasses`), managers `vtable+0x78`, managers `vtable+0x18` gate, `FUN_141c398e0` (register pass I/O), renderers `vtable+0x10` gate.

---

## 2. Registration is append-only — CONFIRMED

`CRenderEngine::RegisterPass` `0x141c3d9f0`:

```c
if (passId >= passListCount) return;              // count = (engine+0x320 - engine+0x318) >> 3
list = &engine->passList[passId];                 // vector<vector<record>> at engine+0x318
list->push_back({ rendererIdx, callback, arg, name });   // 0x20-byte record, appended
```

- **No sort, no priority field, no insertion position.**
- Record layout: `u8 rendererIdx` at `+0x00`, `void* callback` at `+0x08`, `void* arg` at `+0x10`, `char* name` at `+0x18` (0x20 stride).
- `RegisterPass` has **73 xrefs**: 70 calls, all inside `RegisterPasses` `0x141c389b0`, plus 3 data references (exception/unwind tables). So registration happens exactly once, from one function, in source order.

**Consequence:** registration order is the order of renderer callbacks *within* a pass. It says nothing about pass-to-pass order.

---

## 3. The real pass order: a hard-coded 5-context split — CONFIRMED

`FUN_141c37c30` creates the pass objects (`0xf8` bytes each, one vtable per pass type: `0x1451fb550`, `0x1451fb5f0`, `0x1451fbc28`, …) and then pushes them into specific pass contexts. Each push is literal code:

```c
uStackX_8 = passArray[10];
lVar2 = **(longlong **)(engine + 0x330);          // ctx[0]
lVar2->vec.push_back(uStackX_8);                  // vector<pass*> at ctx+0x10/+0x18/+0x20
```

`*(longlong*)(*(longlong*)(engine+0x330) + 0x10)` is `ctx[2]`, `+0x18` is `ctx[3]`, `+0x20` is `ctx[4]`, `+0x28` is `ctx[5]` — because `engine+0x330` is a *vector of context pointers*, so dereferencing it gives `ctx[0]` and offsetting the element array gives the others.

Result (extracted mechanically from the decompiled body, in push order):

| context | runs on | passes, in vector order |
|---|---|---|
| `ctx[0]` | main thread | 10 (SSR), 8 (Reflections), 9 (Wave Particles), 1 (Post) |
| `ctx[1]` | — | **unused** (no push, no job) |
| `ctx[2]` | worker job | 2 (Opaque) |
| `ctx[3]` | worker job | 14 (Vegetation), 18 (Compute), 16 (Ocean), 3 (Transparent) |
| `ctx[4]` | worker job | 13 (SDSM analysis), 11 (Z Pre-Pass) |
| `ctx[5]` | worker job | 4, 5, 6, 7 (shadow cascades) |

15 passes total. Pass **0** is pushed nowhere; it is executed directly (§4).

Pass context object: `0x48` bytes, vtable `0x1451f40b0`, `vector<pass*>` at `+0x10` (begin), `+0x18` (end), `+0x20` (capacity) — confirmed by the constructor `FUN_141d1d480`, which zeroes exactly those three fields.

---

## 4. Execution — CONFIRMED

`FUN_141c41f80` `0x141c41f80`:

```c
if (engine->jobIds[0] != -1 && !(engine->flags_e4 & 0x40)) {
    for (i = 0; i < 4; i++)                                   // ctx[2..5]
        JobManager::Run(engine->jobIds[i], engine, ctx[2+i], 0);
    engine->vtable[0x10](engine, ctx[0]);                     // ExecutePassList on main thread
    for (i = 0; i < 4; i++) JobManager::Wait(engine->jobIds[i]);
}
for (passId : engine->serialPassIds /* +0x360 .. +0x368 */) {
    pass = passArray[passId];
    if (pass && pass->id != 0) {
        pass->vtable[0x38](pass);                             // prepare
        if (pass->hasWork && (engine->jobIds[0] == -1 || (engine->flags_e4 & 0x40)))
            FUN_141c423d0(engine, pass);                      // execute one pass
    }
}
pass = passArray[0];
bind(pass); pass->vtable[0x28](pass);                         // pass 0 runs last, directly
```

The four job ids are created in `Create` by `FUN_1400c9920(jobMgr, 7, mask)` with `mask` = 1, 2, 4, 8 — i.e. **priority 7, one job per CPU-group bit**. They are only created when `(engine->deviceType - 1) < 2` and `(engine->flags_e4 & 0x40) == 0`.

So the "priority" is not a sort key. It is:

1. **which context a pass belongs to** (hard-coded, §3),
2. **whether it runs on a worker or the main thread** (the 4 jobs vs `ctx[0]`),
3. **whether it runs after the join** (the `engine+0x360` serial list),
4. **pass 0 always last**.

`engine+0x360` is a `vector<int>` of **every pass id that has a pass object**, in creation order:
`0, 14, 11, 13, 9, 10, 18, 4, 5, 6, 7, 8, 2, 16, 3, 1` (16 ids). The `if (N < count)` guards in
`FUN_141c37c30` are array-bounds checks against a vector `Create` resizes to 19, so they are always
true — every pass object below 19 is created unconditionally.

Two execution modes, **mutually exclusive**:

| mode | condition | what runs |
|---|---|---|
| parallel | `engine[0x6f] != -1 && (engine+0xe4 & 0x40) == 0` | 4 jobs (ctx 2..5) + `ExecutePassList(ctx[0])` on the main thread, then pass 0 |
| serial | `engine[0x6f] == -1 || (engine+0xe4 & 0x40) != 0` | the `+0x360` list in order (skipping id 0), then pass 0 |

The serial loop skips id 0 explicitly (`if ((int)pass->id != 0)`), which is why pass 0 is executed
separately at the end in both modes.

`engine+0x300` bit 0 is **"the render engine finished one-time init and may render"**. It is set
exactly once, by the first `CRenderEngine::BeginFrame` `0x141c40ce0` at `0x141c40efb`, after all 40
managers (`vtable+0x28`) and all 26 renderers (`vtable+0x20`) report ready. `EndFrame` branches on it.

---

## 5. Per-pass semantics — CONFIRMED (twice)

`ExecutePassList` `0x141c42170` and the single-pass `FUN_141c423d0` `0x141c423d0` contain **the same body**; `ExecutePassList` is the loop, `141c423d0` is one iteration.

```c
for (pass in context->vector /* ctx+0x10 .. ctx+0x18, in order */) {
    if (!pass || !pass->hasWork /* +0xd */) continue;
    bind(pass->context /* +0x18 */, pass->id /* u32 at +0x8 */);   // vtable+0x248
    if (!pass->vtable[0x28](pass)) continue;                       // Execute
    for (record in passList[pass->id]) {                           // 0x20-byte records, in order
        renderer = renderers[record->rendererIdx];                 // engine+0x230
        if (renderer && renderer->vtable[0x08]())                  // IsReady
            record->callback(record->arg);
    }
    if (pass->id == 1) { FUN_141db83c0(DAT_1462bc820[0xa0]); FUN_141db83c0(DAT_1462bc820[0xa8]); }
    if (pass->context) pass->context->vtable[0x30](pass->context);  // unbind
}
```

Three gates in sequence: `hasWork` → `pass->Execute` → per-renderer `IsReady`. A renderer that is not ready is skipped silently; the pass still counts as executed.

Pass object layout confirmed from `FUN_141c37c30` and `EndFrame`:

| offset | field |
|---|---|
| `+0x00` | vtable |
| `+0x08` | `u32` pass id |
| `+0x0c` | `u8` owning manager index |
| `+0x0d` | `u8` has-work flag (cleared for every pass at the end of `EndFrame`) |
| `+0x18` | bound render context |
| `+0x18..+0x38` | four sub-object pointers, each with a flag byte at `+0x18` |
| `+0x68`, `+0xa0`, `+0xd8..+0xe0` | per-pass vectors used by `FUN_141c42b00` |
| `+0xf0` | mip-generate effect (`data/shaders/fx/generate_mips.fx`) |

---

## 6. Pass ids — CONFIRMED from `RegisterPasses`

`RegisterPasses` `0x141c389b0` has 70 `RegisterPass` calls. The ids are literal except in three loops.

| id | name | records |
|---:|---|---:|
| 1 | Post (`Post Effects`, `Phoenix`, `ImGui`, `Post-GUI Post Effects`, `Copy Depth After Transparent`, `Copy SSR Source Targets`) | 6 |
| 2 | Opaque (`Models`, `Props`, `Cloth`, `Distance Cluster`, `Physics`, `Sky (after opaque)`, …) | 14 |
| 3 | Transparent (`Render Water Effects`, `Transparent Environment`, `Particles After Transparent`, `BorderLine`, …) | 12 |
| 4–7 | Shadow cascades (`Terrain/CutOut/Cloth/Physics/Ghost/Model/Props Shadow`) | 7 each |
| 8 | Reflections (`Model/Prop/Terrain/Cloth/Particle Reflection`) | 5 |
| 9 | Wave Particles | 1 |
| 10 | SSR (`Model SSR (Z Pre-Pass)`, `Model SSR`, `Inland Water SSR`) | 3 |
| 11 | Z Pre-Pass (`Terrain/Streets/Decals/CutOut/Model/Props`) | 6 |
| 13 | SDSM Screen-Space Analysis | 1 |
| 14 | Dynamic vegetation generation | 1 |
| 18 | Compute (`Water FFT simulation`, `Physical waves simulation`, +1 unnamed) | 3 |
| 12, 15, 17 | **no records, no pass object — dead enum values** | 0 |

Pass **16** is not recordless: it has exactly one record, `"Ocean water rendering"`, bound to
renderer index 8 (`RegisterPasses` 0x141c38f9f..0x141c38fbb, id computed as `RSI+0x10`). It is
created with id `0x10` and manager index `0x1b` (27) and is only activated on frames where the water
work queue at `DAT_1462bc748+0x4658/+0x4660` is non-empty.

Pass **0** is the base pass instance: id 0, manager index 0, no records at all (`RegisterPasses`
never uses id 0 and the record loop skips it explicitly at `0x141c420b6`). Its `Execute`
(`0x141dab7f0` → `0x141dacfc0`) submits its own command list at `+0x68`, notifies the engine object
at `+0x60`, and returns 1. It runs **last**, directly, and renders nothing itself.

Note: the earlier "vegetation pass is a 3-byte `ret`" observation still holds for its callback (`0x14004ee00`), which is why the pass exists but does nothing.

---

## 7. Streaming priority — CONFIRMED

`FUN_141dcfb40` is the terrain **`.ctt` page** requester (the format string is `L"%ls%d/%d%s%d%s"` with `.ctt`), not a generic texture loader.

| rule | value | evidence |
|---|---|---|
| re-request throttle | `this+0xd8 <= engineFrame(DAT_1462d7748+1000)` | the guard |
| after a request | `this+0xd8 = frame + 2` | **exactly 2 frames** |
| async job priority | `0x70` | `CONCAT44(1, 0x70)` argument to `FUN_141f78490` |
| requested flag | `this+0x18 = 1` under `LOCK`/`UNLOCK` | atomic, so the flag is cross-thread |
| sync path | taken when `this+0x65 == 0` | loads immediately via `FUN_141ebca50` |
| async path | `FUN_141f78490(DAT_1462da2d8, name, this, 0, entry, 0x70, 1, …)` | queue submission |

`FUN_141d5b340` is the **upload admission** step:

- budget `= *poolDesc` and used `= poolDesc[2]`, from `device+0x330 → +0x8 → +0x50`;
- it walks the pending lists **from the tail backwards** (`index = count-1 → 0`);
- admits an entry when `used + entry->size <= budget - 0x1400000` (**20 MiB reserve**);
- an entry that does not fit is **left in place and the loop continues**, so a large entry does not block smaller ones behind it — no head-of-line blocking;
- admitted entries are moved to the ready lists at `+0x4d8` (0x20-byte) and `+0x458` (0x10-byte), then `FUN_1400ca070` kicks the upload job.

There is no global sort and no size-based LRU eviction in either function.

---

## 8. What is still OPEN

- **Within-queue ordering.** Submission is per queue type in `DAT_1451f4150` order and within a queue in TLS append order, but which code appends each pass context's lists, and in what order, is not yet traced.
- **Whether the renderer callbacks record or execute.** Four contexts running concurrently on separate jobs plus a TLS command-list vector makes per-context recording almost certain, but the callbacks were not traced into the command layer.
- **Pass 0's identity.** It is created with id 0 and owning manager 0 (`CMiscRenderer`) and executed last; no `RegisterPass` record exists for it.
- **`engine+0x300` bit 0 semantics.** It selects the branch; the flag's name is unknown.
- **`LODDistances` selection — RESOLVED by live memory.** The rule is proven (`FUN_141e50380`,
  selector `0x141E503AA`: first `i` with `dist² < d[i]²`, `5` = not drawn). The selector reads the
  tier embedded at `settings+0x90`; reading a live process showed that tier is
  `30/60/100/200/600` with `viewDistance 750`, i.e. **exactly the `UltraHigh` values from
  `enginesettings/default.xml`**, not the compiled defaults `20/60/140/200/400`. So the XML table
  *is* copied into the selector's tier — the earlier "no copy found in `.text`" was a static gap,
  almost certainly in `.text1`. The XML tier vector at `+0x198` held 5 entries and the effective
  quality index at `+0x180` was `0`.
- **The texture LRU key** for the three lists at `+0x438/+0x450/+0x468`.
- **Identity of `*DAT_1462bc698`** (vtable `0x1451fc7c8`, 0x200 B) and the consumer of the two float3 it computes.
