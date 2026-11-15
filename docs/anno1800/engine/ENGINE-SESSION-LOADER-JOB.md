# The session-loader job — what drives `FUN_1411762d0`

Game: 1800        Topic: engine
Status: current
Last verified: 2026-11-08 (mtime)
Supersedes: -        Superseded by: -

The AGENTS notes left one question open: *what drives the session-create dispatcher
`FUN_1411762d0`?* It is the job system calling `rdgs::CSessionLoaderJob::Execute`. This note records
the chain with instruction-level evidence.

## The chain

```
rdgs::CSessionLoaderJob::Execute        0x140731c40   vtable 0x1450c5478, slot 2
  -> FUN_14072f620                      0x14072f620   helper -> LoadTemplate
  -> FUN_14072dc00                      0x14072dc00   helper -> LoadTemplate
  -> rdgs::CSessionLoaderJob::LoadTemplate  0x14072f8c0   direct call at 0x14073282c
       -> FUN_1411762d0                 0x1411762d0   call at 0x140730526
            FUN_1402877a0                get object
            FUN_140288620                terrain create (WorldSizeX, WorldSizeY)
            FUN_1411763e0                document list hand-off
            thunk 0x141c5a060 -> FUN_14f8ed6a0
                 begin(0x85)             SESSION_FINALIZE_LOADING
                 append(4, payload)      payload = session+0x10, or 0 when session+0x20 == 7
                 submit(1)
                 null-queue fallback: FUN_141c63f10(session, payload)
```

## The submit is opcode `0x85`

`func_0x141c5a060` is a jump thunk: at `0x141c5a060` the bytes are `E9 3B 36 C9 0D`, i.e.
`jmp 0x14f8ed6a0`. That target is an 89-byte function (`0x14f8ed6a0..0x14f8ed6f9`):

```
plVar1 = *(*(param_1 + 0x70) + param_2 * 8);       // per-thread message queue
auStack[0] = param_3;
if (plVar1 == null) { FUN_141c63f10(param_1, param_3); return; }
(*(*plVar1 + 0x30))(plVar1, 0x85);                 // begin(SESSION_FINALIZE_LOADING)
(*(*plVar1 + 0x38))(plVar1, 4, auStack);           // append(4, payload)
(*(*plVar1 + 0x40))(plVar1, 1);                    // submit(1)
```

This is the same begin/append/submit protocol documented in `../readers/READER-COMMAND-STREAM.md`
(slots `+0x30/+0x38/+0x40`), and `0x85` is named
`SESSION_FINALIZE_LOADING` in `ANNO1800-RENDER-MESSAGES.tsv`. The payload is one `u32`:
`session+0x10`, except `0` when the session state at `+0x20` is `7`.

The null-queue fallback calls `FUN_141c63f10(manager, payload)`, which is now decoded
(`decomp --create`): the payload is a **session-object index**.
- `0xffffffff` selects the default object at `*(0x1462bc740 + 0x10)`;
- otherwise it is an index into the render-session table at `manager+0x178`/`+0x180`, accepted only
  when the flag byte at `manager+0x190` has bit `0x20` clear and low five bits `0xc`;
- the handler then writes `*(byte*)(object + 0x110) = 1` — the finalize/loaded mark.

So `SESSION_FINALIZE_LOADING`'s payload answers *which session object* to finalize, and the
dispatcher passes the session id from `+0x10` (or `0` in state `7`).

## Evidence

- **Class and vtable.** `engine-vtables.tsv` has vtable `0x1450c5478`, class `.?AVQCA`, 5 slots;
  slot 2 (`0x1450c5488`) is the qword `0x140731c40` and its named slot is
  `rdgs::CSessionLoaderJob::Execute`. So the RTTI class code for the loader job is `QCA`.
- **No direct caller.** A byte scan for `E8 rel32` calls to `0x140731c40` finds none outside the
  exception table. The only reference is the qword at `0x1450c5488`, i.e. vtable slot 2. `Execute`
  is therefore a job callback, dispatched through the vtable, not called by a straight-line caller.
- **The three call sites, checked on the bytes** (not on the decompiler's naming):
  - `0x14073282c  E8 8F D0 FF FF` -> `0x14072f8c0` (`LoadTemplate`, direct);
  - `0x1407323f5  E8 06 B8 FF FF` -> `0x14072dc00` (helper);
  - `0x1407328a9  E8 72 CD FF FF` -> `0x14072f620` (helper).
  The two helpers call `LoadTemplate` at their own sites (`0x14072dc00` line 403,
  `0x14072f620` line 124). A naive caller scan lists all three as callers of `LoadTemplate`; the
  instructions show only one is direct.
- **`LoadTemplate` -> dispatcher.** `FUN_1411762d0` has exactly one code reference:
  `0x140730526  call rel32` inside `0x14072f8c0`. The decompiled `LoadTemplate` builds a 0x48-byte
  document object (vtable `UNK_1450c4a28`) and then calls the dispatcher at that line.
- **One-shot completion.** `Execute` stores the bool result of the load at `param_1+0x48` under
  `LOCK()/UNLOCK()` (`job_140731c40.c` lines 459-461, 476-478, 487-489). That is a job completion
  flag, not a per-frame state.

## The terrain create is `0x81`

`FUN_140288620` posts the terrain-create message through the same queue: `begin(0x81)`, then three
`append(4, …)` calls in this order — `WorldSizeX` (`param_3`), `WorldSizeY` (`param_4`), session id
(`session+0x10`, or `0` in state `7`) — then `submit(1)`. The null-queue fallback calls
`ProcessSessionCreateTerrain(manager, WorldSizeX, WorldSizeY, sessionId)`. This matches the
`0x81` row and payload in `../readers/READER-COMMAND-STREAM.md`.

## The document hand-off is `0x83`

`FUN_1411763e0` iterates the document vector at `+0x30…+0x38`. For each document whose vtable
`+8` returns 0, 3 or 4, it posts **`0x83` `SESSION_LOAD_ISLAND`** through the same queue. The
submit function (`0x141c59f70` -> `0x14f8ebe50`) **obfuscates the opcode and sizes**:

```
*(u32*)0x1526a9ffe ^ 0x140b48a7 = 0x83   // SESSION_LOAD_ISLAND
*(u32*)0x1526aa002 ^ 0x648d4820 = 0x04   // first append size
*(u32*)0x1526aa006 ^ 0x485d0820 = 0x04   // second append size
```

Payload order: 4-byte document id, the document path as a UTF-16 string (length `2*n+4`), 8 bytes,
4 bytes, 4 bytes. The null-queue fallback is `FUN_141c63b60(manager, …)`. This matches the `0x83`
row in `../readers/READER-COMMAND-STREAM.md` and adds the masked-opcode detail.

## What this settles

- The driver is **`rdgs::CSessionLoaderJob::Execute`**, a job callback invoked through vtable
  `QCA` slot 2. Session creation is **eager when the job runs**, not a per-frame tick.
- The dispatcher's place in the chain is `LoadTemplate` -> `FUN_1411762d0`, after the document
  object is built.
- The dispatcher itself is unchanged from the AGENTS notes: object lookup, terrain create with the
  two world sizes, document hand-off, submit — and the submit is now decoded as opcode `0x85`
  (`SESSION_FINALIZE_LOADING`) with a 4-byte payload.
- The job posts **three messages**: `0x81` terrain create (`WorldSizeX`, `WorldSizeY`, session id),
  `0x83` load island (one per document, with the document path), and `0x85` finalize loading
  (session-object index). The `0x83` submit masks its opcode and sizes with XOR constants in
  `.text1`.

## Construction and the submit

The job object is built by `FUN_14072c4c0` (`0x14072c4c0`): it writes the QCA vtable
`0x1450c5478` at `+0`, a second vtable `0x1450c54a8` at `+8`, allocates the shared state, and
initialises the completion flags at `+0x48/+0x49` under `LOCK()`.

The job is constructed at **exactly one site**: `0x1403605e2` inside `FUN_140360460`, which is the
session-object constructor. It allocates `0x90` bytes, calls `FUN_14072c4c0`, and stores the job at
`session+0x2d0` (`param_1[0x5a]`). The three other addresses a caller scan reports are calls to the
**session** constructor, not to the job constructor; the instruction targets settle it:

```
0x1403605e2  E8 D9 BE 3C 00  -> 0x14072c4c0   (job constructor)
0x1402a5c15  E8 46 A8 0B 00  -> 0x140360460   (session constructor)
0x14033cb6a  E8 F1 38 02 00  -> 0x140360460   (session constructor)
0x14052345c  E8 FF CF E3 FF  -> 0x140360460   (session constructor)
```

The constructor's two vtables identify the owner: `0x1450bcf80` is RTTI class `. ?AVPVD`
(57 slots, slot 11 = `rdgs::CMetaGameManager::MetaGameTick`) and `0x1450bd160` slot 0 is
`rdgs::CGameSessionLoader::LoadGameSessionInternal` (`0x140725470`). The job is therefore a member
of the **game session loader**, created with it.

### The submit is loader vtable slot 12

`FUN_1403654e0` (`0x1403654e0`, vtable slot 12) runs the job's state machine at `job+0x4c`:

- `0 -> 1` (start), `2 -> 3` (submit), `0xd -> 0xe`, `0xf` (finalize);
- at state `2` it calls
  `FUN_1400ca070(jobManager, threadSlot, job, 0, …)` where `jobManager = *0x1462d6d68` and the job
  is `session+0x2d0`. `FUN_1400ca070` locks the per-thread worker table (`+0x20 + slot*8`),
  increments the enqueue counter at `+0x1330`, and hands the job to the worker.

`FUN_140365840` (slot 20) advances the same state `6 -> 7 -> 8`. So the job is submitted by the
loader's **tick/update method**, not at construction, and the state machine runs once per load.

## The three paths

`LoadTemplate` has three call sites, and the two helpers are lookup wrappers:

- `FUN_14072f620` (`0x14072f620`): looks a document up with `FUN_141189e70`, calls
  `LoadTemplate(..., 0)`, then releases the looked-up object.
- `FUN_14072dc00` (`0x14072dc00`): looks the document up, compares its `+8`/`+0xc` against the
  requested values, calls `FUN_14072db00` when they differ, and calls `LoadTemplate(..., 1)`.
- `Execute` at `0x14073282c`: calls `LoadTemplate(..., 0)` directly.

So the fourth argument separates the **version-mismatch/reload** path (`1`) from the normal path
(`0`); that reading follows from the `+8`/`+0xc` comparison, not from a symbol. The exact `Execute`
branch predicates that choose between the three sites are still not decoded.

## What remains open

- **The tick cadence.** Slot 12 is invoked through the loader's 57-slot vtable. The tick method
  itself (`CMetaGameManager::MetaGameTick`, `0x1403655a0`) calls slot **50** (`+0x190`), not slot
  12, so the submit is driven from another caller; that caller is not traced.
- **The `Execute` branch predicates** that choose between the direct `LoadTemplate` and the two
  lookup wrappers (the wrappers themselves are decoded above).
- Neither helper carries a log-string name, so their semantic roles are only "wrappers that call
  `LoadTemplate`".

## Reproduce

```
ghidra.ps1 --project ghproj_claude_set py-query --expr "print(session.decompile('140731c40')['code'])"
ghidra.ps1 --project ghproj_claude_set py-query --expr "print(session.decompile('14072f8c0')['code'])"
ghidra.ps1 --project ghproj_claude_set py-query --expr "print(session.decompile('1411762d0')['code'])"
ghidra.ps1 --project ghproj_claude_set py-query --expr "print(session.decompile('14f8ed6a0')['code'])"
ghidra.ps1 --project ghproj_claude_set refs 0x140731c40
```

## Appendix — `CGameSessionLoader` vtable `0x1450bcf80`

The 57 slots read from the vtable, with body size from `.pdata` and the log-string name where one
exists. A size of 0 means the target is not a `.pdata` function (a thunk/stub or a gap).

Observed roles: slot 11 `MetaGameTick`; slot 12 the job submit (above); slot 20 the job state
advance; slots 21, 37 and 42 build UI, not session state — their strings are `GameCount`/`GameTotal`
(21), `width`/`400px`/`margin`/`border`/`1px solid #3e3e3e` (37) and `drawPathplannerLayer` (42).
Slot 55 builds a game-mode label from the table at `0x1450c3a10` (`GreenGameJam`, `ElNino`,
`MrPostMan`, `GameMode`, `ExportMaster`), with `None` when no mode object and `Undefined` for an
index above 4. Slot 23 builds auto-registration names (`AutoRegister%d_%d`, plus `-1`).

| slot | address | bytes | name |
|---:|---|---:|---|
| 0 | `0x140360980` | 0 |  |
| 1 | `0x140360c60` | 967 |  |
| 2 | `0x140709070` | 64 |  |
| 3 | `0x140362d00` | 1086 |  |
| 4 | `0x140709160` | 69 |  |
| 5 | `0x1403657f0` | 69 |  |
| 6 | `0x14004ee00` | 0 |  |
| 7 | `0x140709200` | 80 |  |
| 8 | `0x140709280` | 80 |  |
| 9 | `0x14004ee00` | 0 |  |
| 10 | `0x1407092f0` | 69 |  |
| 11 | `0x1403655a0` | 581 | rdgs::CMetaGameManager::MetaGameTick |
| 12 | `0x1403654e0` | 190 |  |
| 13 | `0x140709480` | 76 |  |
| 14 | `0x140709500` | 76 |  |
| 15 | `0x140709580` | 76 |  |
| 16 | `0x14004ee00` | 0 |  |
| 17 | `0x14004ee00` | 0 |  |
| 18 | `0x14004ee00` | 0 |  |
| 19 | `0x1407095f0` | 76 |  |
| 20 | `0x140365840` | 211 |  |
| 21 | `0x140363180` | 3682 |  |
| 22 | `0x140709950` | 60 |  |
| 23 | `0x140363ff0` | 666 |  |
| 24 | `0x140709a20` | 60 |  |
| 25 | `0x140709a80` | 60 |  |
| 26 | `0x140709ae0` | 60 |  |
| 27 | `0x140709b40` | 60 |  |
| 28 | `0x140709bb0` | 64 |  |
| 29 | `0x140709c20` | 64 |  |
| 30 | `0x140709c90` | 64 |  |
| 31 | `0x140709d00` | 64 |  |
| 32 | `0x1403f7470` | 0 |  |
| 33 | `0x14004eb10` | 0 |  |
| 34 | `0x14020bf20` | 0 |  |
| 35 | `0x1401c2ba0` | 0 |  |
| 36 | `0x140709d40` | 0 |  |
| 37 | `0x140364290` | 4684 |  |
| 38 | `0x140709d70` | 60 |  |
| 39 | `0x140363140` | 60 |  |
| 40 | `0x1400783c0` | 0 |  |
| 41 | `0x14004ee00` | 0 |  |
| 42 | `0x140361240` | 5945 |  |
| 43 | `0x140362980` | 881 |  |
| 44 | `0x140709dd0` | 96 |  |
| 45 | `0x140709e30` | 96 |  |
| 46 | `0x140709eb0` | 76 |  |
| 47 | `0x140709f00` | 0 |  |
| 48 | `0x140709f10` | 0 |  |
| 49 | `0x140709f20` | 288 |  |
| 50 | `0x14070a0b0` | 211 |  |
| 51 | `0x14070a190` | 328 |  |
| 52 | `0x14070a2e0` | 299 |  |
| 53 | `0x14070a410` | 294 |  |
| 54 | `0x1417384f0` | 334 |  |
| 55 | `0x140365920` | 1202 |  |
| 56 | `0x140365de0` | 398 |  |
