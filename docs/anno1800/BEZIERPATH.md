# BezierPath / BezierCurve — Anno 1800, decompiled

Game: 1800        Topic: props
Status: current
Last verified: 2026-11-10 (mtime)
Supersedes: -        Superseded by: -

**Game: Anno 1800 only.** `Anno1800.exe`, sha256 `c323fd6be31bef2cfd30…` (the Steam install and
`%TEMP%\opencode\annore\Anno1800.exe` are the same file, 430,808,600 bytes). It was read in Binary Ninja
over MCP (view `view_3`: image `0x140000000`–`0x15a056920`, entry `0x159a40020`).

The shipped data is `data/config/export/main/asset/{assets,templates,properties}.xml`, as resolved by
`RdaConsole extract` (the newest copy: `assets.xml` is 289,292,488 bytes).

**Revised 2026-11-09.** Every claim below was re-established in the 1800 binary. Nothing is carried over
from Anno 117, and the 117 comparison in §9 lists each side's own evidence. Dumps with an evidence line
on line 1: `decompiled/full-2026-11-09/` (25 functions). The older four dumps in `decompiled/` remain;
their names are corrected in §8.

## 1. Data

| fact | value | how measured |
|---|---|---|
| `<Asset>` entries in `assets.xml` | **104,190** | count of `<Asset>` (the earlier "102,589" came from the `data33.rda` copy, which was not re-read) |
| `<Template>BezierPath</Template>` | **1** — GUID `1001475`, Name/ID `BezierPath`, `<Object><AssignDefaultParticipant>1</AssignDefaultParticipant></Object>` | regex over `assets.xml` |
| assets carrying a BezierPath block | **11**: 6 self-closing `<BezierPath />` + 5 open `<BezierPath>…</BezierPath>` | per-asset scan |
| their templates | `WorkAreaSlot` 3, `WorkAreaRiverSlot` 2, no `<Template>` 2, `BezierPath` 1, `Lake` 1, `River` 1, `Coastline` 1 | per-asset scan |
| `AssignDefaultParticipant` / `AssignDefaultProfile` | 1,057 + 15 (templates) / **0** | tag counts |
| `CreatedInPathEditor` | assets 5, properties 1 | tag counts |
| `TransformOnlyStartPoint` | assets 5 | tag counts |
| `StartPositionDummyName` | assets 5, templates 2 | tag counts |
| `TangentScale` | 0 in all three files | tag counts |
| `PathColor` | assets 14, properties 1 | tag counts |

The earlier figure "6 assets embed `<BezierPath />`" counted only the self-closing form.

## 2. No script binding for BezierPath

1800 embeds standard **Lua with sol2** (`lua_Integer`, `lua_Number`, `invalid option '%%%c' to
'lua_pushfstring'`, the sol2 type `.P6AHPEAUlua_State@@HW4type@sol@@…`), not Luau. A scan of the whole
430,808,600-byte file found **0** occurrences of `AddPoint`, `CalculateApproximation` and
`GetApproximationPosition`, in ASCII and in UTF-16LE, and 0 of `FxLerp`. So no script method with those
names exists in this exe; indirect naming (hashes) was not ruled out. The C++ functions that do the same
work exist (§5).

## 3. The BezierPath property component

The property class's vtable is at **`0x145123cb0`** (RTTI locator `0x1455f7760` at slot −1; the name is
obfuscated as `.?AVOGV::.?AVUFE`). BN data xrefs find the slots:

| slot | address | role | evidence |
|---|---|---|---|
| 0 | `0x140d01020` | destructor | slot 0 |
| 8 | `0x140d010d0` | name accessor | builds the string `"BezierPath"` (`lea rdx,[0x14511c6d8]`) |
| 19 | `0x140d01120` | serializer of the `"Path"` group | below |
| 20 | `0x140d01110` | `mov eax,0x17a; ret`: a type id (INFERRED) | |

**Corrected:** the earlier claim "table-dispatched via the `.data` slot at `0x159ac1330`" was wrong.
`0x159ac1330` holds `d010d000 0711d000 3c218805`, which is the `.pdata` `RUNTIME_FUNCTION`
`{0x140d010d0, 0x140d01107, unwind 0x588213c}` of the accessor itself. The span equals the `.pdata`
lookup exactly. It is an exception-table entry, not a dispatch slot.

### 3.1 `0x140d01120` — the `"Path"` serializer, both directions

```
0x140d0119b  lea  r14,[rsi+0x10]               ; the curve lives at component+0x10
0x140d011a8  cmp  byte [rdx+0x40],cl            ; archive mode byte
0x140d011ab  je   0x140d01477                   ; == 0 -> write arm
  read:  0x140d01431 call sub_14009c350  ; select the chunk
         0x140d01440 call 0x141fb7bc0     ; curve fields
  write: 0x140d01477 lea  rdx,"Path"; 0x140d01481 call rdsdk_FileDB_WriteBegin
         0x140d0148c call 0x141fb7bc0; 0x140d01494 call rdsdk_FileDB_WriteEnd
then:    0x140d019a5 call 0x141fb5d50  ; bounds
         0x140d019af call 0x141fb6420  ; tessellate
```

The same function runs in both directions; `archive+0x40` selects the direction. This is the
branch-on-mode pattern `AGENTS.md` asks for, read here on the instructions.

## 4. The curve fields — `0x141fb7bc0` (BN name `bezier_curve_props_parse`, really a serializer)

Both directions. On the write arm each float is skipped when it equals its default, within the tolerance
`|v − d| > FLT_EPSILON(0x34000000)·…` (abs mask `0x7fffffff` at `0x14550f880`).

| field | offset | default (bytes read with `bn_memory_read` and a static PE read) |
|---|---|---|
| `TangentScale` | `+0x20` | `[0x14550d5e0]` = `0x3e2aaaab` = 1/6 |
| `SegmentMinimum` | `+0x24` | `[0x14550d580]` = `0x3dcccccd` = 0.1 |
| `SegmentThreshold` | `+0x28` | `[0x14550d460]` = `0x3a83126f` = 0.001 |
| `Minimum` / `Maximum` | `+0x50` / `+0x5c` | vec3 serializer `0x14009a690` |
| `Closed` | `+0x2c` | `0x140099a40`, default 0 (`xor r9d,r9d`) |
| `BezierCurve` (points) | `+0x08` | branch at `0x141fb8291`, see below |
| `PathColor` | `+0x30` | `R9D = 0xffff00ff`, tail `0x141fb833e jmp 0x1400997c0` (BN name `rdsdk_FileDB_ReadU32OrDefault`; the same call serves the write path, so that name is suspect) |

Points, `cmp byte [rdi+0x40],0` at `0x141fb8291`:
* read arm: `0x140099350` finds `"BezierCurve"`, `0x141fb86f0` resizes the `+0x08` vector to the child
  count, then `0x141fb9490` runs once per 0x3C-byte point;
* write arm (`0x141fb8306`): **`0x141fb8a00`**, which writes `WriteBegin("BezierCurve")` and then each point.

So `0x141fb8a00` (BN name `bezier_curve_write`) really is a writer, but it is the **write arm of a
two-way serializer**. The earlier statement that "117's equivalent is not reached from that literal" was
wrong: 117 has the same point serializer (see the 117 doc).

The defaults are loaded from constants, not encoded as immediates. The earlier text "`uint128_t zmm3 =
0x3e2aaaab`" was the decompiler's propagation of `movss xmm3,[0x14550d5e0]`.

### 4.1 One point — `0x141fb9490` → `0x141fb5480`

`0x141fb9490` serializes one child node whose tag is the empty string (`lea rdx,[0x14504cb43]` →
`00`). That is why FileDB shows it as `<None>`. Its body `0x141fb5480` holds the fields. Each `LEA` target
was decoded from the instruction bytes, because BN displayed one as `data_1450509ec[4]`, an array index
that hides the real address `0x1450509fc`:

| offset | tag | size | serializer |
|---|---|---:|---|
| `+0x00` | `p` | 12 | vec3 `0x14009a690` |
| `+0x0C` | `i` | 12 | vec3 |
| `+0x18` | `o` | 12 | vec3 |
| `+0x24` | `d` | 8 | `0x140099f60` |
| `+0x2C` | `w` | 4 | float `0x140099ae0`, default 0 (`xorps xmm3,xmm3`) |
| `+0x30` | `u0` | 12 | vec3 |

The six fields sum to 12+12+12+8+4+12 = 60 = 0x3C, the point stride.

## 5. The curve functions (block `0x141fb4e10`–`0x141fb97c6`, 28 functions)

| address | role | status | evidence |
|---|---|---|---|
| `0x141fb5c30` | add a point | CONFIRMED | `0x141fb5ce4 add qword [rcx+0x10],0x3c`, then `0x141fb5d50` and `0x141fb6420`; 6 callers |
| `0x141fb5bc0` | wrapper → `0x141fb5c30` | OBSERVED | 8 callers in `0x142489d40`/`0x14248cc60` |
| `0x141fb5d50` | bounds recompute | CONFIRMED | `0x7f7fffff`/`0xff7fffff` init, `minss`/`maxss` over the 0x3C stride into `+0x50..+0x64` |
| `0x141fb5e80` | tangent update | CONFIRMED | `Closed` `+0x2c`, `imul …,0x3c`, `TangentScale` `+0x20`, `sqrtss`/`sqrtf`; only caller the tessellator |
| `0x141fb6420` | tessellator | CONFIRMED | `add qword [r13+0x40],0x18` (24-byte entries), `sqrt`, reads `+0x18` and next `+0x3c`; calls `0x141fb5e80`, `0x141fb71d0` |
| `0x141fb71d0` | recursive subdivision | INFERRED | calls itself, `sqrtf`, 24-byte entries |
| `0x141fb69f0` | evaluate position | INFERRED | `+0x68`, 24-byte entries, lookups `0x141fb7000`/`0x141fb70c0`; 16 callers |
| `0x141fb6b50` | evaluate direction | INFERRED | `+0x68`, six `sqrt`; 7 callers |
| `0x141fb8350` | **`u0` fetch** for a parameter | CONFIRMED | lookups `0x141fb7000`/`0x141fb70c0`, then copies `[point+0x30]` (8 B) and `[point+0x38]` (4 B) of the bracketing points (`imul rcx,rax,0x3c` at `0x141fb85dc`…). Only caller `0x140eb51a0`: a three-component lerp at `0x140eb5531`–`0x140eb557a`, then direction `0x141fb6b50` (`0x140eb558b`). The same structure as Anno 117's `0x142280350` → `0x143c68550`, read separately in each binary |
| `0x141fb9550` | JSON dump | OBSERVED | `"data"`, `"e"`, `{ "type": ` |
| `0x141fb4e10` | unknown | UNVERIFIED | touches `+0x20/+0x2c/+0x38/+0x40`; stores no defaults, so it is not `Reset` |

Callers outside the block, all UNVERIFIED as to role:

- tessellate/bounds: `0x14029cc50`, `0x140d13a50`, `0x1413f5490`, `0x1413fd860`, `0x1413fd000`, `0x141ed7b30`;
- position: `0x1402a1580`, `0x140eacc70`, `0x1413f82d0`, `0x1413fa570`, `0x14187c010`, `0x141ed7cf0`,
  `0x141ed92d0`, `0x14428c2d0`;
- direction: `0x140d5ba50`, `0x140eb51a0`.

**The defaults and the constructors.** An earlier revision said "NOT FOUND" here. That was wrong:
`0x141fb5b10` was in the survey, but only `0x141fb4e10` was checked for default stores.

| address | role | evidence |
|---|---|---|
| `0x141fb5b10` | **`Reset`** | `resize(0)` (`0x141fb5b1f call 0x141fb86f0`), empties `+0x38/+0x40` (÷24). Immediates: `0x141fb5b8f mov dword [rbx+0x20],0x3e2aaaab`, `[rbx+0x24],0x3dcccccd`, `[rbx+0x28],0x3a83126f`, `[rbx+0x68],0`, `byte [rbx+0x2c],0`, `[rbx+0x30],0xffff00ff`. `+0x50..+0x58 = 0`; `+0x5c/+0x60 = [0x14550d868] = 1.0` (bytes `0000803f`), `+0x64 = 0x3f800000`. 23 callers |
| `0x141fb5aa0` | BezierCurve constructor | `lea rax,[.?AVRYJ::vftable]` = **`0x1450fd6d0`**; zeroes `+0x08/+0x10/+0x18/+0x38/+0x40/+0x48`; `call 0x141fb5b10` |
| `0x140d00fc0` | component constructor | `0x140d00fd3` component vtable `0x145123cb0`, `0x140d00fe6` curve vtable `0x1450fd6d0` at `+0x10`, `0x140d01008 call 0x141fb5b10` |
| `0x140d01020` | component destructor | resets `+0x10` to `0x1450fd6d0`, frees `0x80` bytes |

The BezierCurve vtable `0x1450fd6d0` has one code slot (`0x140a36ea0`) followed by data (`0x1455c9358`).
Ghidra `refs` (byte scan) finds **39** code references to it. BN's `bn_data_xrefs_to` reported 0, its
known gap for `RIP`-relative `LEA`. Each reference is a constructor or destructor of a curve-owning type.

## 6. The asset properties — `0x14fb9ea80` (via the thunk `0x142076c10`)

`CreatedInPathEditor` → `&arg1[2]`, `TransformOnlyStartPoint` → `arg1+0x11`, `StartPositionDummyName` →
`arg1[3]` (freed before it is replaced). The earlier description stands. Whether it also runs in both
directions was not read.

## 6b. Shipped island data — the serialized curves

`bez_census.py` (scripts in `docs/anno117/scripts/verify-decompiled-2026-11-09/`) runs `RdaConsole filedb`
on all **301** Anno 1800 `.a7m` files and parses every `<guid>…<BezierPath>` object in `gamedata.data`:

| measure | result |
|---|---|
| islands / islands with curves | 301 / **167** |
| BezierPath objects | **3,125**, with **29,150** points (`<None>` nodes under `<BezierCurve>`) |
| points per curve (points with `p`+`i`+`o`, 28,626) | 0: 54, 2: 69, 3–20: 2,816, 21–99: 177, ≥100: 9 (max 297) |
| tags inside | `p` 29,150; `i`/`o` 28,626; `w` 8,357; `u0` 8,340; `d` 2,968; `Path`/`Minimum`/`Maximum`/`BezierCurve` 3,125 each; **`TangentScale` 1,813**; `PathColor` 1 |
| stored `Minimum`/`Maximum` = bounds of `p` | x/z 3,070 yes / 1 no; y 3,070 / 1 |

So the serialized form is the one §3–§4 read in the code: `<BezierPath><Path>` → `Minimum`, `Maximum`,
`BezierCurve` → unnamed point nodes with `p i o d w u0`.

**`TangentScale` is often non-default in 1800.** The FileDB decoder prints it as raw bytes
(`9A99993E` = little-endian `0x3e99999a` = 0.3). On four sample islands (`moderate_c_01`,
`moderate_l_01`, `moderate_l_09_river_01`, `colony01_l_01`) the values are 1/6 (default, 93 curves),
0.3 (91), 0.333 (7), 0.33 (3) and 0.31 (2).

**All 301 islands, per-curve scale** (`tan_check.py`; open curves with at least 2 points, both end
points checked):

| measure | result |
|---|---|
| end points matching `i = (p − neighbour)·s`, `o = −i` | **6,141 of 6,142**: 2,518 with the default scale, 3,623 with a stored scale |
| mismatches | 1, on a stored-scale curve |
| `TangentScale` per curve (all 3,125) | 0.3: 1,632; default 1/6: 1,312; 0.4: 57; 0.333: 45; 0.33: 31; 0.31: 27; 0.35: 11; 0.3333: 8; 0.25: 2 |

The first all-island pass assumed 1/6 for every curve and reported 25,001 match / 3,625 not. Those
mismatches were the stored-scale curves, not a different rule.

Owners, by GUID in this game's `assets.xml`:

| GUID | template / name | curves |
|---|---|---:|
| 1000253 | `WorkAreaSlot` "slot mining workarea mountain" | 995 |
| 100419 | `WorkAreaSlot` "slot mining workarea cave" | 977 |
| 1001608 | `River` | 521 |
| 1003910 | `Coastline` | 369 |
| 618 | `WorkAreaSlot` "season4 slot mining workarea mountain" | 121 |
| 1001475 | `BezierPath` | 83 |
| 117742 | `WorkAreaRiverSlot` "Riverslot_workarea" | 37 |
| 80066 | (no template) "River as GameObject (use wise)" | 15 |
| 1001607 | `Lake` | 6 |
| 129384 | not found in `assets.xml` | 1 |

## 7. Not established

- the meaning of `d`, `w` and `u0`. Names and sizes are confirmed. One `u0` consumer is confirmed:
  `0x141fb8350` → `0x140eb51a0`, a lerp along the curve (§5).
  - No reader of `d` or `w` was found in the 28-function curve block.
  - Nor among the functions that divide by 60: Ghidra `searchbytes "?? ?? 89 88 88 88 88 88 88 88"` gives
    190 hits in 142 functions. Only `0x140d01120` passed the filter, and its `+0x2c` read is the stack
    slot `[rsp+0x2c]`, a false positive.
  - That scan did show that `0x140d01120`, after loading, walks the points (`mov r12d,0x3c` at
    `0x140d016fc`) and transforms each `p` relative to the first. It uses a normalised quaternion: three
    negated components, divided by the squared norm at `0x140d01761`–`0x140d01774`. Presumably this is
    the object's rotation (OBSERVED; its link to `TransformOnlyStartPoint` is not read).
- the roles of the 16 outside callers;
- what id `0x17a` indexes;

## 8. Old dump names

| file | name says | actually |
|---|---|---|
| `decompiled/bezier_func_0x141fb7bc0.c` | — (BN symbol `bezier_curve_props_parse`) | curve-field **serializer**, both directions (§4) |
| `decompiled/bezier_func_0x141fb8a00.c` | — (BN `bezier_curve_write`) | write arm of the point list (§4) |
| `decompiled/bezier_props_register_0x14fb9ea80.c` | props register | asset-property serializer (§6) |
| `decompiled/bezier_ref_0x140d010d0.c` | "ref" | the component's name accessor, vtable `0x145123cb0` slot 8 (§3) |

## 9. Against Anno 117 (each side from its own binary)

| item | Anno 1800 (this doc) | Anno 117 (`docs/anno117/BEZIERPATH.md`) |
|---|---|---|
| component vtable | `0x145123cb0`: name slot 8, serializer slot 19, id slot 20 = `0x17a` | `0x1457275e8`: name slot 10, serializer slot 21, id slot 22 = `0x1bd` |
| `"Path"` group | `0x140d01120`, mode `archive+0x40` | `0x142c907a0` → `0x142c96f40`, mode `archive+0x40` |
| field serializer | `0x141fb7bc0`, name strings only | `0x142ca4ab0`, name + FNV-1a-32 hash |
| point tags | `p i o d w u0`, same offsets | `p i o d w u0`, same offsets (`0x142280f20`) |
| defaults | 1/6, 0.1, 0.001, `0xffff00ff` | same values |
| `Reset` | `0x141fb5b10`: immediates, `+0x5c..+0x64 = 1.0`, `+0x68 = 0` | `0x14227e2a0`: same immediates and values |
| BezierCurve vtable | `0x1450fd6d0` (one code slot), ctor `0x141fb5aa0` | `0x1455c2520` (one code slot); owners' ctors call `Reset` |
| `u0` consumer | `0x141fb8350` → `0x140eb51a0` (lerp, then direction) | `0x142280350` → `0x143c68550` (lerp, then direction) |
| `TangentScale` on islands | 1,813 of 3,125 curves store one (0.3, 0.333, …) | 0 of 1,739 (all default) |
| default-skip on write | yes (FLT_EPSILON tolerance) | yes (`0x1403fd360`) |
| script API | none (Lua/sol2; no `AddPoint`) | Luau `rdsdk.BezierPath` |
| `AssignDefault…` | `Participant` | `Profile` |
