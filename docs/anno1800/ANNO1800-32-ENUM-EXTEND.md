# Anno 1800 — compiled enum extension: every DataSet with mod slots (2026-11-16)

Game: 1800        Topic: enum
Status: current
Last verified: 2026-11-16 (mtime)
Supersedes: -        Superseded by: -
Delivery: the `python35.dll` proxy. Sources are `mods/ASAI_CustomNPC_Test/tools/participant_extend/`:
`python35_proxy.c`, `enum_extend.h`, `crash_trace.h` and `add_enum_datasets.py`.

## Scope

The vanilla `datasets.xml` has 472 DataSets. Only 7 of them ship `ModN` slots: ParticipantID (20),
SocketExclusiveGroup (20), ItemAllocation (20), UniqueType (20), SocketScopeRadiusOverlapCategory (20),
FreeAreaType (10) and Region (3). The community list (anno-mods/GuidRanges `1800/enums.md`) covers these
7 plus three enums with no mod slots, where existing values can only be overwritten: FestivalType,
DifficultyCategory and GenericPopup. The other 462 DataSets are engine enums with no slots and are out of scope.

## Method

1. Find the name table: locate a value string in Ghidra project `ghproj`, follow the qword pointers to
   it, and check the whole ordered table against the dataset (N/N names).
2. Collect every access site. RIP-relative sites come from `ghidra.ps1 refs`. Image-base-relative
   sites (`[base+idx*8+rva]`) come from `searchbytes` on the RVA as a disp32. This second form is
   where the handoff missed sites: 1 for UniqueType, 2 for FreeAreaType, 5 for GenericPopup.
3. Disassemble each containing function (`.pdata` bounds), and read every bound and every
   **loop over all values**.
4. Decide whether the enum can be extended. Some loop over all values also copies per-value data into an
   object (`param_1 + base + i*stride`). That object then holds an array sized by the vanilla count.
   A larger value would index past it. A new name table cannot fix that; the object layout would have
   to change. Such an enum is classed as **storage-bound**.

## Result per enum

| enum | name table | vanilla | storage evidence | status |
|---|---|---|---|---|
| ParticipantID | `0x14506e1e0` | 169 | — | 65,535 (handoff, live) |
| UniqueType | `0x1452c29f0` | 38 | none found in the 4 table users | **32,768, live** |
| SocketScopeRadiusOverlapCategory | `0x1452c3db0` | 26 | none found in the 1 table user | **32,768, live** |
| FreeAreaType | `0x1452d1fb0` | 20 | `FUN_142364fd0`: 20 records of 12 bytes at `+0x1140` (per-value copy from parent `+0x170*0xc`) | storage-bound; the live 64-entry patch extends names only |
| SocketExclusiveGroup | `0x1452c3a70` | 80 | `FUN_1422978a0`: `u32[80]` at `+0x30`; the next block starts at exactly `+0x170` | storage-bound, not extended |
| ItemAllocation | `0x1452d1090` | 43 | `FUN_1421eca30`: `u32[43]` at `+0x3c`; `FUN_1422978a0`: 43 u32 pairs at `+0x170` | storage-bound, not extended |
| FestivalType | `0x1450d7730` | 25 | `FUN_14227cb70`: 25 records of `0x80` bytes from `+0x38` | storage-bound, not extended |
| DifficultyCategory | `0x1452d2c20` | 33 | `FUN_1421b6b60`: per-category arrays at `+0x630` (pairs), `+0x780`, `+0x900`, `+0x95c` | storage-bound, not extended |
| GenericPopup | `0x1452d1b50` | 67 | `FUN_1422576e0`: 67 records of `0x28` bytes at `+0x10` | storage-bound, not extended |
| Region | `0x14519ced0` | 8 | about 67 RIP-relative and 50+ image-base sites, many in the protected `0x14f…`/`0x158…` code | engine-wide, not mapped |

"None found" means none of the functions that touch the name table copy per-value data. A consumer that
indexes some array by the value without touching the names would not show up in this scan. It is not
proven absent.

## Why 32,768 is the maximum for UniqueType and SocketScopeRadiusOverlapCategory

The values are stored as `u16` (UniqueType `word [RDI]` in `FUN_14207de10`, SocketScope `word [RDI+0x28]`
in `FUN_1422990b0`). The value→name code sign-extends them (`MOVSX RDX,DX` at `0x142141a1b`,
`MOVSX RAX,word [R15]` at `0x140e1d407`). Index `0x8000` or above becomes negative and reads in front
of the table. `0xFFFF` is the engine's `invalid` (`0x142141a41` → `0x14506f878`).

UniqueType index 38 is the engine's own `count` sentinel (`0x142141a65 CMP DX,0x26` → `0x145064a58`). It stays
reserved under that name and has no dataset item. The new names are:

- UniqueType: `Mod21`…`Mod32749` at indices 39–32767; dataset Ids 65–32793; 33 ModOps of at most 1,000 items.
- SocketScopeRadiusOverlapCategory: `Mod21`…`Mod32762` at indices 26–32767; dataset Ids 26–32767; 33 ModOps.

## Code caves (the limits are single-byte immediates)

Each original bound is `[66|41] 83 /7 ib` followed by `Jcc`. It is overwritten with `JMP cave` plus
NOPs. The cave holds the same compare with a 16/32-bit immediate, the same `Jcc` to the original
target, and a `JMP` back to the original fall-through. For each site, every branch in its function
was checked first: none lands inside the overwritten bytes.

Live disassembly (PID 22212, cave block at `exe+0x21f00000`):

```
0x207df56 (10 B)  cmp r12d,0x8000 ; jb 0x207ded0 ; jmp 0x207df60     UniqueType reader loop
0x21419d5 (5 B)   cmp ebx,0x8000  ; jb 0x21419c0 ; jmp 0x21419da     UniqueType name->value loop
0x2141a15 (6 B)   cmp dx,0x7fff   ; ja 0x2141a41 ; jmp 0x2141a1b     UniqueType value->name
0x0e1d40b (6 B)   cmp ax,0x7fff   ; ja 0x0e1d44b ; jmp 0x0e1d411     UniqueType writer
0x2299641 (10 B)  cmp r12d,0x8000 ; jb 0x22995b5 ; jmp 0x229964b     SocketScope reader loop
```

Before writing, every site of an enum is compared with the shipped bytes. If any site differs, the
whole enum is skipped and the log prints `skip: bytes differ at rva`. A cave that cannot be emitted
logs `cave FAILED`.

## Live runs

| run | DLL | dataset | result |
|---|---|---|---|
| 17:41 | 127-entry, imm8 | 127 | OK, tables and bounds read back |
| 17:56 | caves, 32,768 | 32k items | **process died silently after `FinalizeLoad`**, no WER record, no exit code captured |
| 17:58 (bisect 1) | caves, 32,768 | dataset patch without UniqueType/SocketScope items | OK, reached building loads; caves verified by disassembly |
| 18:02 (bisect 2) | caves + crash tracer | 32k items | OK, reached building loads, 8.2 GB, responding; tables `[39]=Mod21`, `[32767]=Mod32749` / `Mod32762` |

The 17:56 death did not reproduce with identical patches and data. Its cause is unknown. The crash
tracer is now part of the proxy so that a repeat leaves evidence.

## Crash tracer (`crash_trace.h`)

A first-chance vectored exception handler is installed in `DllMain`. It never handles an exception and
never pauses the process; no debugger is attached. For each error-class exception (C++ throws
`0xE06D7363` excluded, because the game throws and catches those during load), at most 64 per process,
it appends this to `%TEMP%\asai_crash_trace.log`: pid, tid, code, RIP as `module+RVA`, the access
address for AVs, all general registers, and up to 16 stack qwords that point into the exe. It also
writes `trace armed` and `late stage done` markers.

## Not verified

- Gameplay with any `Mod21`+ UniqueType or SocketScope value. Asset tests are still open.
- Consumers of those values that do not touch the name table (see above).
- The FreeAreaType 64-entry patch: `Mod11`+ names load, but the per-type 12-byte record array holds 20.
  Any consumer that looks up the record by type reads past it. Which consumers do that is not traced.

## Final installed state (2026-11-16 18:09)

The FreeAreaType patch was **reverted** to vanilla 20 entries: its per-type record
array is `20 x 12` bytes, so `Mod11`+ names had no storage behind them. The proxy no
longer patches it and the dataset patch no longer contains FreeAreaType items.

| enum | installed count | live evidence |
|---|---:|---|
| ParticipantID | 65,535 | `proxy early done` / `proxy late done`; table `Mod169`…`Mod65534` |
| UniqueType | 32,768 | `uniquetype done: 38 -> 32768`, last `Mod32749` |
| SocketScopeRadiusOverlapCategory | 32,768 | `socketscope done: 26 -> 32768`, last `Mod32762` |
| FreeAreaType | 20 (vanilla) | no `freearea done`; reverted |
| SocketExclusiveGroup, ItemAllocation, FestivalType, DifficultyCategory, GenericPopup, Region | vanilla | storage-bound / engine-sized (see table above) |

Dataset: 132 ModOps — ParticipantID 65,366 items, UniqueType 32,729, SocketScope 32,742.
Live run 18:09: game pid 30524, `uniquetype done`, `socketscope done`, `proxy early done`,
`proxy late done`, loader `Loading complete`.

Still unproven: gameplay with a `Mod21`+ UniqueType/SocketScope value, consumers that
index an array by the value without touching the name table, and the 17:56 silent death
(not reproduced with the tracer).

## Data-only routes for the enums that are not extended

| enum | free slots | data-only route |
|---|---|---|
| ParticipantID | 20 | now 65,535; no workaround needed |
| UniqueType | Mod1…Mod20 | unused vanilla UniqueType values; new slots via the 32,768 patch |
| SocketScopeRadiusOverlapCategory | Mod1…Mod20 | unused vanilla values; 32,768 patch |
| FreeAreaType | Mod1…Mod10 | reuse the unused vanilla values listed per region in GuidRanges `enums.md` (Citrus/Coconut/Camphor etc. per session) — these keep vanilla behavior |
| SocketExclusiveGroup | Mod1…Mod20 | unused vanilla groups |
| ItemAllocation | Mod1…Mod20 | unused vanilla allocations; new names have no allocation behavior |
| Region | Mod1…Mod3 | engine-sized; do not extend |
| FestivalType | none | reuse the three `Stadium*` enums (frees 12) |
| DifficultyCategory / GenericPopup | none | overwrite unused vanilla values |
| InternalIDs | — | 256 total; use free ids, do not extend |

## Max-value asset test (2026-11-16 18:25-18:47)

Harness: `mods/ASAI_EnumTest` (`modinfo.json` + `data/config/export/main/asset/assets.xml`).
The test uses the highest value on a real asset for each extended enum:

| enum | asset | value | result |
|---|---|---|---|
| ParticipantID | profile 2001000001 | `Mod65534` | **loads** |
| UniqueType | monument 1010489, `BuildingUnique/Uniques/Item/UniqueType` | `Mod32747` | **loads** |
| UniqueType | same | `Mod32748` | **crashes** (`exe+0x20a9ec0`, AV read 0/-1) |
| SocketScopeRadiusOverlapCategory | town hall 100415, `ItemContainer/SocketScopeRadiusOverlapCategory` | `Mod32762` | **loads** |
| FreeAreaType | hunter cabin 1010558, `FreeAreaProductivity/FreeAreaType` | `Mod10` | **loads** |

UniqueType binary search (all load): `Mod21`, `Mod1000`, `Mod10000`, `Mod20000`, `Mod30000`,
`Mod32000`, `Mod32400`, `Mod32500`, `Mod32650`, `Mod32710`, `Mod32740`, `Mod32744`, `Mod32746`,
`Mod32747`. Crash begins at `Mod32748` (index 32766). The fault is inside `FUN_1420a9d50`, a
generic `std::vector` 4-byte copy (`rip exe+0x20a9ec0`), so the engine ceiling is index 32765.

**Cap applied:** UniqueType is now 32,766 entries (`Mod21`…`Mod32747`); `Mod32748`/`Mod32749`
were removed from the dataset. Live check: `uniquetype done: 38 -> 32766, last Mod32747`,
`Loading complete`, game alive, no AV.

**Loader lesson:** `modinfo.json` must use the localized object form
(`"ModName": {"English": ...}`). Plain strings crash the loader at `Load mods` before the mod
is logged — that was the first, misleading crash of this test.

**Still not gameplay proof:** the crash proves UniqueType is read; placing/building the monument
with `Mod32747` and the other values in a real session is not tested.
