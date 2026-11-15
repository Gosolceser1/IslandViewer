# AGENT PASS0 — pass object 0, engine+0x300 bit 0, +0x360 membership, dead pass ids, pass 16

Game: 1800        Topic: archive
Status: historical
Last verified: 2026-11-06 (mtime)
Supersedes: -        Superseded by: -

Program: `Anno1800.exe` (Ghidra project `ghproj_renderers`), read-only, no analysis.
All addresses are VA in the image base used by the project.

---

## 0. Two structural facts that everything below depends on

### 0.1 The pass-object class layout (9 virtual slots + COL)

A pass object is `malloc(0xf8)` (`FUN_1443d5968(0xf8)`), base ctor `FUN_141dace10`
(0x141dace10, installs vtable `0x1451fb4d8`), then the derived vtable is written over it.

Slot map, verified by the call sites listed on each line:

| off | pass-0 value | role | evidence |
|-----|--------------|------|----------|
| +0x00 | 0x141dabbd0 | deleting dtor (`free(this,0xf8)` if flag&1) | body 0x141dabbd0..0x141dabc31 |
| +0x08 | 0x141dab710 | `Init(id, managerIndex)` | 0x141c3fdb8 (`Init(0,0)`), 0x141c41bXX in factory |
| +0x10 | 0x141dab5a0 | Release (`+0x60` object) | body 0x141dab5a0..0x141dab5c9 |
| +0x18 | 0x141dabc40 | Activate (`+0xd = 1`, ctx `+0x18 \|= 1`) | EndFrame 0x141c412f0 calls `[pass+0x18]` |
| +0x20 | 0x14004ee00 | empty stub (PDB name `_guard_check_icall`) | see 0.3 |
| +0x28 | 0x141dab7f0 | **Execute**, returns bool | 0x141c423d0 (`[*pass+0x28]`), 0x141c3fe26, 0x141c42159 |
| +0x30 | 0x141dab810 | EndPass (flush `+0xa0` list, `+0x10 = 0`) | 0x141c423d0 (`[*pass+0x30]`) |
| +0x38 | 0x141dad040 | Prepare (bind 4 contexts) | 0x141c420c2 (`[RDI+0x38]`) |
| +0x40 | 0x140068c00 | context index, `return 0` | Init 0x141dab710 (`[+0x40]`) |

The 8-byte word at `vtable+0x48` is not a slot: it is the RTTI complete-object-locator of the
*next* vtable (`0x1451fb598 -> 0x145670030` for the pass-0 vtable, whose next vtable starts at
`0x1451fb5a0` = pass id 3). So each of these 0xf8-byte pass classes owns exactly 0x50 bytes of
vtable+COL.

`0x140068c00` is an ICF-folded stub; Ghidra's own comment lists the folded names
(`?Bytes@WriteBytesCount@AK@@…`, `?Detach@…`, `?GetTimeStamp@Monitor@AK@@…`, …) and the body is
`return 0` (decompiled at 0x140068c00).

### 0.2 `+0x08` = pass id, `+0x0c` = **manager index**, `+0x0d` = active flag

`Init` (0x141dab710) writes:
* `*(u32*)(this+8)  = id`            (base ctor pre-sets the sentinel `0x13`)
* `*(u8*)(this+0xc)  = 3rd ctor arg` (base ctor pre-sets the word at +0xc to `0x28`, i.e. `+0xc=0x28, +0xd=0`)
* `*(void**)(this+0x60) = (*(*DAT_1462d7748 + 0x48))()`  — engine getter
* `*(void**)(this+0xf0) = (*(*DAT_1462bc750 + 0x90))()`  — per-pass FX object; `CRenderEngine::Create`
  (0x141c3f7b0) later assigns the shader `data/shaders/fx/generate_mips.fx` into `+0xf0+8` for every
  pass in `+0x348`
* if `+0x18 == 0`: `+0x18 = (*(*DAT_1462bc820 + 0x90))(DAT_1462bc820, this->vtable[+0x40](), 0)`
  → the pass's primary context object

That `+0xc` is a **manager index into the 40 managers at engine+0xf0** is proven by EndFrame
(0x141c412f0), which walks `+0x360` and does

```
mgr = *(void**)(engine + 0xf0 + (u64)*(u8*)(pass + 0xc) * 8);
if (mgr && (*(*mgr + 8))())  (*(*pass + 0x18))(pass);      // Activate
```

So the 3rd ctor argument is not a flag — it is the owning manager. Per-pass values (see §3):
pass 0 → 0, pass 1/2/3/11/18 → 0x25 (37), pass 4..7/13 → 0x14 (20), pass 8/9/16 → 0x1b (27),
pass 10 → 8, pass 14 → 14.

### 0.3 `0x14004ee00` is an empty stub

The PDB name is `_guard_check_icall`, but the same address is passed as the *render callback* for
pass 14: `FUN_141c3d9f0(param_1, 0xe, 2, _guard_check_icall, "Dynamic vegetation generation")` in
RegisterPasses 0x141c389b0. It therefore behaves as a no-op in this binary (same ICF folding as
0x140068c00). Treat slot +0x20 as "no-op virtual".

---

## 1. What is pass object 0?

### 1.1 Vtable 0x1451fb550 (full dump)

```
[0] 1451fb550 -> 141dabbd0   dtor (free 0xf8)
[1] 1451fb558 -> 141dab710   Init(id, managerIdx)
[2] 1451fb560 -> 141dab5a0   Release
[3] 1451fb568 -> 141dabc40   Activate
[4] 1451fb570 -> 14004ee00   empty stub
[5] 1451fb578 -> 141dab7f0   Execute   (+0x28)
[6] 1451fb580 -> 141dab810   EndPass
[7] 1451fb588 -> 141dad040   Prepare
[8] 1451fb590 -> 140068c00   context index = 0
[9] 1451fb598 -> 145670030   (COL of the next vtable, not a slot)
```

### 1.2 Construction

Pass 0 is **not** built by the generic factory; it is created inline in
`CRenderEngine::Create` (0x141c3f7b0):

```
141c3fd85  malloc(0xf8)
141c3fd99  FUN_141dace10            base ctor
141c3fd9f  LEA RAX,[0x1451fb550]
141c3fda6  MOV [RCX],RAX            vptr = pass-0 vtable
141c3fdb3  XOR EDX,EDX              id = 0
141c3fdb0  XOR R8D,R8D              manager index = 0
141c3fdb8  CALL R9                  = vtable[+0x8] = Init(0, 0)
141c3fdbe  MOV [RAX],RBX            engine+0x348[0] = pass0
141c3fdcd  MOV [RDX],EAX (EAX=0)    push id 0 into engine+0x360
141c3fdcf  ADD [RDI+8],4
```

The creation is guarded only by "id 0 not already in +0x360" and "array +0x348 non-empty"
(0x141c3fd5x..0x141c3fd83).

### 1.3 Execute = vtable+0x28 = 0x141dab7f0

```
141dab7f0:  return FUN_141dacfc0(this) != 0;      (body 0x141dab7f0..0x141dab802)
```

`FUN_141dacfc0` (0x141dacfc0..0x141dad030) — the base-class ExecuteCommon, and for pass 0 the whole
Execute:

1. `*(u64*)(this+0x10) = (*DAT_144ec9458)()`  — an indirect call through a global function pointer
   (timestamp/query; target not resolved, see UNKNOWN).
2. `FUN_141db83c0(this+0x68)` — **submits the pass's own command list** at `+0x68`.
   `FUN_141db83c0` (0x141db83c0) walks two vectors at `+0x8`/`+0x10` of that struct and issues
   device calls `[dev+0x178] / [dev+0x180] / [dev+0x188] / [dev+0x190] / [dev+0x210]`.
3. `if (*(void**)(this+0x60)) (*(**(this+0x60) + 8))()` — one virtual call on the engine object
   obtained in Init from `DAT_1462d7748->vtable[+0x48]`.
4. TLS render context (`*(TLS+0x1560)`): `ctx = *(ctx+0x28)`; `if (*(u8*)(ctx+0x140)) *(u32*)(ctx+0x160) = 0;`
   — clears a state dword of the currently bound context.
5. `return 1` — pass 0's Execute **always succeeds**.

### 1.4 When it runs

* Once at creation, immediately after Init: `141c3fe02..141c3fe26` sets
  `TLS+0x28 = pass0->+0x18`, `TLS+0x30 = pass0`, `TLS+0x38 = 0`, calls `[ctx+0x248](ctx, pass0->id)`
  (0x141c3fe1a) and then `CALL [pass0+0x28]` (0x141c3fe26).
* Every frame, as the **last** thing in `FUN_141c41f80` (0x141c41f80): after the serial pass list and
  after all other passes, `141c4211b` binds `TLS+0x1560 = engine+0x330[0]` (ctx0), `141c42137..3f`
  binds the pass-0 context, `141c4214d` calls `[ctx+0x248](ctx, 0)`, `141c42159` calls
  `CALL [RAX+0x28]` on pass 0.

### 1.5 What it does **not** do

* It never gets draw records: RegisterPasses (0x141c389b0) never calls `FUN_141c3d9f0` with id 0, and
  the record-execution loop in `FUN_141c41f80` explicitly skips id 0 —
  `141c420b6: CMP dword ptr [RDI+0x8],0x0 / JZ skip` (RDI = the pass, `+0x8` = id).
* Its Activate (+0x18, 0x141dabc40) does not iterate anything: it reads `DAT_1462d7748+0x348/+0x350`,
  takes **element 0 only**, bails if `id == 0x13`, sets `pass0->+0xd = 1` (0x141dabc6e) and sets
  bit 0 of `+0x18` on each of the pass's 4 context pointers `+0x18..+0x30` (0x141dabc88).

**Conclusion (evidence-based, no name):** pass object 0 is the *default/base pass instance* of
`CRenderEngine`: id 0, manager index 0, primary context = `DAT_1462bc820` context 0
(`vtable[+0x40]` = 0x140068c00 = `return 0`), owning the fallback command list at `+0x68`, and it
terminates the frame's pass sequence. It renders nothing itself. There is **no string or symbol in
the binary that names pass 0** (RegisterPasses skips it), so any name is UNKNOWN.

---

## 2. `DAT_1462d7748 + 0x300` bit 0

### 2.1 The only write

`CRenderEngine::BeginFrame` (0x141c40ce0):

```
141c40efb:  OR byte ptr [RDI + 0x300], 0x1        (RDI = DAT_1462d7748)
```

Byte-level scan of every executable block (403,488,768 bytes) for the store encodings
`OR byte [reg+0x300],1` (rdi, rax), `AND byte [rdi+0x300],0xFE`, `mov dword [rdi+0x300],0`
found exactly **one** hit: 0x141c40efb. Nothing clears it in the scanned encodings.

### 2.2 What must happen before it is set

The `|= 1` is the last statement of a guarded block (0x141c40d0x..0x141c40efb) that only runs when
bit 0 was still 0, and it runs only after **all** of these return true:

* all 40 managers at `engine+0xf0` (`engine+0xf0 .. engine+0x230`): `(*(*mgr + 0x28))()`
* all 26 renderers at `engine+0x230` (`engine+0x230 .. engine+0x300`): `(*(*rndr + 0x20))()`

If any of them fails, the block is skipped (`goto LAB_141c40f02`) and the bit stays 0.

### 2.3 What it enables

`CRenderEngine::EndFrame` (0x141c412f0):

```
if ((*(u8*)(engine+0x300) & 1) == 0) {
      // only: flush current TLS context   -> (*(**(TLS+0x1560)+0x30) + 0x38)()      [~0x141c4134x]
} else {
      FUN_141c42b00(engine);      // reset per-pass command lists, collect draw records over +0x360
      FUN_141c41f80(engine);      // execute ctx0, then the serial pass ids, then pass 0
}
```

So bit 0 = **"the render engine finished its one-time initialisation and is allowed to render"**.
It is set by the first successful BeginFrame and (per the scan above) never cleared; the engine
therefore renders every frame after the first successful init, and renders nothing (just a context
flush) before it.

---

## 3. Full membership of `vector<int>` at `+0x360`

`+0x360/+0x368/+0x370` = begin/end/capacity of a `vector<int>` of **pass ids that have a pass object**.
`Create` reserves capacity 19 for it (0x141c3f7b0, `if ((cap) < 0x13) FUN_141cee1f0(&vec)`), and
resizes `vector<pass*> +0x348` to exactly 19 entries (0x141c3f7b0: `resize(0x13, 0)`; 0x98 bytes).

**The guards are not feature gates.** Every inline block in `FUN_141c37c30` is

```
if (N < (*(u64*)(engine+0x350) - *(u64*)(engine+0x348)) >> 3) {   // N < 19
    if (id N already present in +0x360) goto next;                 // de-dupe
    ...create, store at +0x348[N], push N...
}
```

Because `+0x348` always has 19 elements, `N < 19` is always true → **all passes below are created
unconditionally on every engine creation**.

| # | id | vtable | 3rd arg (manager idx) | creation site (block that loads `+0x360`) | created by |
|---|----|--------|----------------------|------------------------------------------|-----------|
| 1 | 0 | 0x1451fb550 | 0 | 0x141c3fdcd/0x141c3fdcf | `Create` 0x141c3f7b0 (inline) |
| 2 | 14 (0xe) | 0x1451fb6e0 | 0xe (14) | 0x141c37c65 (vtable LEA 0x141c37ca0) | `FUN_141c37c30` |
| 3 | 11 (0xb) | 0x1451fb730 | 0x25 (37) | 0x141c37d10 (LEA 0x141c37d4b) | `FUN_141c37c30` |
| 4 | 13 (0xd) | 0x1451fbd18 | 0x14 (20) | 0x141c37dbb (LEA 0x141c37df8) | `FUN_141c37c30` |
| 5 | 9 | 0x1451fbaa8 | 0x1b (27) | 0x141c37e68 (LEA 0x141c37ea8) | `FUN_141c37c30` |
| 6 | 10 | 0x1451fbcc8 | 8 | 0x141c37f18 (LEA 0x141c37f58) | `FUN_141c37c30` |
| 7 | 18 (0x12) | 0x1451fb780 | 0x25 (37) | 0x141c37fc8 (LEA 0x141c38008) | `FUN_141c37c30` |
| 8 | 4 | 0x141dad220-ctor (0x168) | 0x14 (20) | 0x141c3807b | `FUN_141c37c30` |
| 9 | 5 | 0x141dad220-ctor (0x168) | 0x14 (20) | 0x141c38122 | `FUN_141c37c30` |
| 10 | 6 | 0x141dad220-ctor (0x168) | 0x14 (20) | 0x141c381c7 | `FUN_141c37c30` |
| 11 | 7 | 0x141dad220-ctor (0x168) | 0x14 (20) | 0x141c38272 | `FUN_141c37c30` |
| 12 | 8 | 0x1451fb690 (0x4f8) | 0x1b (27) | 0x141c38317 (LEA 0x141c3835c) | `FUN_141c37c30` |
| 13 | 2 | 0x1451fb5f0 | 0x25 (37) | 0x141c3840a (LEA 0x141c38448) | `FUN_141c37c30` |
| 14 | 16 (0x10) | 0x1451fbc28 | 0x1b (27) | 0x141c384b8 (LEA 0x141c384f8) | `FUN_141c37c30` |
| 15 | 3 | 0x1451fb5a0 | 0x25 (37) | 0x141c3854d | `FUN_141c41ad0(engine,3,0x25)` |
| 16 | 1 | 0x1451fb640 | 0x25 (37) | 0x141c3855d | `FUN_141c41ad0(engine,1,0x25)` |

Final `+0x360` contents (execution order used by `FUN_141c42b00` and `FUN_141c41f80`):

```
0, 14, 11, 13, 9, 10, 18, 4, 5, 6, 7, 8, 2, 16, 3, 1        (16 ids)
```

Writers: `Create` (id 0), `FUN_141c37c30` (ids 2..18 above), and the generic factory
`FUN_141c41ad0` (used only at 0x141c3854d and 0x141c3855d — `xref 0x141c41ad0` returns exactly
those two calls plus two data refs). No erase/clear of `+0x360` was found in any of these; it is
only reserved (capacity 19) in `Create`.

`FUN_141c41ad0(engine, id, mgrIdx)` is the generic builder: bounds check `id < count(+0x348)`,
de-dupe against `+0x360`, `malloc(0xf8)`, `FUN_141dace10`, vtable from a 0..0x12 switch
(0x141c41b4f), `Init(id, mgrIdx)`, `+0x348[id] = obj`, push id. Its switch contains **all** ids
0x0..0x12 (0x141c41b4f..0x141c41cXX).

---

## 4. Passes 12 (0xc), 15 (0xf), 17 (0x11)

* They **do** have vtable cases in the factory `FUN_141c41ad0`:
  0xc → 0x1451fbb88, 0xf → 0x1451fbc78, 0x11 → 0x1451fbaf8.
* They are **never created**: the only two calls to `FUN_141c41ad0` are ids 3 and 1
  (0x141c3854d, 0x141c3855d), and no inline block in `FUN_141c37c30` / `Create` uses 0xc/0xf/0x11.
  → `+0x348[12]`, `+0x348[15]`, `+0x348[17]` stay NULL, and they never enter `+0x360`.
* They have **no registered records**: RegisterPasses 0x141c389b0 only calls `FUN_141c3d9f0` with
  ids 0xe, 0xb, 0xd, 9, 10, 0x12, 4, 5, 6, 7, 8, 2, 0x10, 3, 1.
  (`FUN_141c3d9f0` also silently does nothing when `+0x348[id] == 0`, 0x141c3d9f0 body.)

So 12/15/17 are dead enum values (present in the factory switch and in the vtable block, but
unreachable). They are referenced by no other code path I could find.

---

## 5. Pass 16 (0x10)

Created at 0x141c384f8 (vtable LEA 0x141c384f8 / block starting 0x141c38495), `Init(0x10, 0x1b)` —
id 16, manager index 27.

Vtable `0x1451fbc28`:

```
+0x00 0x1451fbc28 -> 141dae240   dtor
+0x08 0x1451fbc30 -> 141dab710   Init
+0x10 0x1451fbc38 -> 141dab5a0   Release
+0x18 0x1451fbc40 -> 141dae2b0   Activate
+0x20 0x1451fbc48 -> 14004ee00   empty stub
+0x28 0x1451fbc50 -> 141dabae0   Execute
+0x30 0x1451fbc58 -> 141dab980   EndPass
+0x38 0x1451fbc60 -> 141dad040   Prepare (shared)
+0x40 0x1451fbc68 -> 1407d3700   context index = 0x11 (17)
+0x48 0x1451fbc70 -> 145670558   (COL, not a slot)
```

### 5.1 Execute 0x141dabae0

```
c = FUN_141dacfc0(this);                    // base ExecuteCommon (same as pass 0), always 1
if (c != 0 && *(void**)(DAT_1462bc780 + 0x48) != 0)
        return FUN_141db3080(*(void**)(DAT_1462bc780 + 0x48), 0) != 0;
return 0;
```

i.e. base Execute (timestamp, submit `+0x68` command list, release/notify `+0x60`, reset context
state) and then a **submit/bind of the display render target** `*(DAT_1462bc780+0x48)` with flags 0.
`FUN_141db3080` (0x141db3080) calls `rt->vtable[+0x48](rt, …)`, then
`(*(*ctx+0x68))(ctx, &rect)` on the current TLS context, and only with non-zero flag bits does it
run the `[ctx+0x78]` per-layer loop (flags&1) and `[ctx+0x80]` (flags&6). It returns 1 on success,
0 on failure. `DAT_1462bc780+0x48` is the same target BeginFrame uses for width/height
(`+0x50`/`+0x54` at 0x141c411xx), i.e. the display/back-buffer target.

So pass 16's Execute returns true **only if** that target exists and the bind succeeds — that
boolean is what allows pass 16's records to be executed by `FUN_141c423d0` (0x141c423d0).

### 5.2 Activate 0x141dae2b0

```
141dae2b0: RCX = DAT_1462bc748
141dae2b7: RAX = [RCX+0x4660]
141dae2be: if ([RCX+0x4658] == RAX) return;     // queue empty -> pass stays inactive
141dae2c7: EDX = 0x10
141dae2cc: JMP 0x141c41f20                     // "ActivatePass(engine, id)" helper
```

`0x141c41f20` is the id-parameterised form of pass 0's Activate: bounds check
`id < count(+0x348)`, bail if `pass->id == 0x13`, `pass->+0xd = 1`, and set bit 0 of `+0x18` on each
of the pass's 4 context pointers. So **pass 16 is only activated (and therefore only executed) on
frames where the water work queue at `DAT_1462bc748+0x4658/+0x4660` is non-empty.**

### 5.3 Records — the premise in the task is wrong

Pass 16 has **exactly one** registered record, in RegisterPasses 0x141c389b0:

```
141c38f9f  LEA RAX,[0x1451e40b0]        "Ocean water rendering"
141c38fa6  MOV R8B,0x8                  renderer index 8
141c38fa9  LEA R9,[0x141c396f0]         callback
141c38fb5  LEA EDX,[RSI+0x10]           pass id = RSI+0x10 = 0x10 (16)
141c38fbb  CALL 0x141c3d9f0             register
```

(RSI = 0 at that point; cross-checked against the same register in the reflections block
`RSI+8 = 8`, the opaque block `RSI+2 = 2`, the transparent block `RSI+3 = 3` and the post block
`uVar2 = 1`.)

`FUN_141c3d9f0(engine, passId, rendererIndex, callback, name)` (0x141c3d9f0) grows
`vector<vector<record>> +0x318` to `passId+1` entries, gets
`record = renderers[rendererIndex]->vtable[+0x80]()`, and if `pass = +0x348[passId] != 0` and
`record != 0`, appends `{u8 rendererIndex, callback, record, name}` (stride 0x20) to `+0x318[passId]`.
`FUN_141c423d0` later iterates exactly that layout (0x141c423d0: `+0x230[record->byte0]`,
`(*(record+8))(record+0x10)`).

So pass 16 = "**Ocean water rendering**" pass: it renders one renderer-8 record into context 17,
gated by a water work queue and by a successful bind of the display target.

---

## 6. Corrections to earlier anchors

1. `(*pass0->vtable[8])(pass0, 0, 0)` is **not** a slot-8 call with a "manager" argument. Byte offset
   `+8` is slot 1 = `Init(id, managerIndex)`; the call at 0x141c3fdb8 is `Init(0, 0)`.
   `+0x28` really is Execute (slot 5), as the task states.
2. "Pass 16 has no RegisterPass records" is **false**: it has one, "Ocean water rendering"
   (0x141c38f9f..0x141c38fbb).
3. The `if (N < …)` guards in `FUN_141c37c30` are array-bounds checks against a vector that `Create`
   resizes to 19 — they are always true, so they gate nothing.
4. `+0x360` is not a hand-curated "serial list": it is the de-duplicated list of **created** pass
   ids, appended by the builders themselves, and its order is creation order, which becomes the
   per-frame pass execution order.

---

## 7. UNKNOWN

* **Name of pass 0.** No string/symbol names it; RegisterPasses never registers id 0. Only its
  structure is proven (base pass, manager 0, context 0, fallback command list, runs last).
* **Identity of manager 0** (the "CMiscRenderer" claim). `+0xc` is proven to be a manager index, and
  pass 0 uses 0, but no evidence tying index 0 to `CMiscRenderer` was gathered here.
* **Target of `(*DAT_144ec9458)()`** in 0x141dacfc0 step 1 (the timestamp/query function pointer).
* **What `DAT_1462bc820` is** — it hands out context objects via `vtable[+0x90](index, 0)`, takes
  `vtable[+0xa0](ctx)` per context in Prepare, and `vtable[+0xb0](…, toBackbuffer)` at the end of
  EndFrame. Class name not established.
* **Whether anything outside the scanned encodings clears `+0x300` bit 0.** Only `or byte [reg+0x300],1`
  (rdi, rax), `and byte [rdi+0x300],0xFE` and `mov dword [rdi+0x300],0` were scanned (403 MB of
  code, 1 hit). Other register/immediate encodings were not scanned.
* **Semantics of the device vtable calls** used by `FUN_141db83c0` (`+0x178/+0x180/+0x188/+0x190/+0x210`)
  and of `FUN_141db3080`'s extra stack parameters (rect/extra args are passed on the stack).
* **Renderer index 8** (used by pass 16's record) — one of the 26 renderers at `+0x230`, not named here.
* **Why 12/15/17 exist in the factory switch** (legacy/editor-only passes is a guess, not evidence).
* Exact per-push instruction address of each `+0x360` push: the addresses given in §3 are the blocks
  that load the `+0x360` vector; the push itself is 1–3 instructions later in the same block.
