# Graphics settings: the apply step, per option (Anno 1800)

Game: 1800        Topic: engine
Status: current
Last verified: 2026-11-08 (mtime)
Supersedes: -        Superseded by: -

What `CGraphicsSettings_ApplyAndClamp` does with each of the thirteen graphics options: which
`CEngineSettings` field it writes, the value at every tier, the `+0x1b0` change-flag bit, and the
code that consumes the field.

Everything below was read from `Anno1800.exe` (image base `0x140000000`, sha256
`c323fd6b…a150da1e7`, project `ghproj_apply`, a clone of `ghproj_claude_set`). Every row is an
instruction address plus the line at that address; the decompiler was used only to find the shape,
never as evidence by itself. Values that could not be traced to a consumer are marked
**field named by shape, consumer not traced**; nothing here is "how a game would do it".

Supersedes nothing and edits nothing: §8b of `ENGINE-GRAPHICS-SETTINGS.md` stays valid and this
document fills in the seven columns it left open ("what each written field does in the renderer").

Two corrections to the working assumptions in the request that produced this document:

* **`0x14f8dcd00` reads slot 2, not slot 1.** `0x14f8dcd53 MOV ECX,[RCX+0x54]`; `+0x54` is
  `0x4c + 4*2` = option index 2 = **Shadow**. Lighting is `+0x50` (index 1) and is read by
  `0x14f8db933` in `0x14f8db900`.
* The helpers are called in the order Object, ViewDistance, Lighting, Water, Shadow, Terrain
  (`0x141c35995`–`0x141c359b7`), not in slot order.

---

## 1. Method

1. `ghidra.ps1 clone ghproj_claude_set ghproj_apply`, then `py-query` (one PyGhidra session) for
   every query. `verify`/`disasm` for instruction text, `field_readers.py` for consumers,
   `bytes_at` for the constant pool.
2. The six helper bodies were decompiled, then **every line re-read at instruction level**
   (`disasm`, §11 of AGENTS.md). Two readings were corrected here: the Lighting flag mask is
   `0x4000` (hand-decoding the XOR gave `0x40`), and `+0x194` is one `ushort` holding two
   independent byte gates — `0x0001` at Lighting tier 2, `0x0101` at tier 3 — not a boolean.
3. The XOR-obfuscated constants are **byte windows in `.text1` that are also valid instruction
   bytes**. Each window was read from the image with its own width and key, then decoded (§7).
   Reading them by eye is unsafe: three hand computations in this session were wrong and the
   scripted decode is the record.
4. Consumers were found by scanning all 142 `MOV reg,[0x1462bc5e8]` loads in `.text` and
   following the loaded register (`tools/annore/field_readers.py`). That is a **partial** scan:
   it stops when the register is overwritten and it does not follow the settings object through
   other registers, so "no reader found" means "no reader found by this scan".

## 2. The entry point: `CGraphicsSettings_ApplyAndClamp` `0x141c35770`

```
141c3577f  MOV RBX,[0x1462bc5e8]              ; RBX = CEngineSettings
141c35786  MOV R8D,0x40                       ; size 64
141c3578c  MOV RDI,RDX                        ; RDI = the caller's 0x40-byte option block
141c3578f  LEA RCX,[RBX+0x40]
141c35793  MOV dword ptr [RBX+0x1b0],0x0       ; clear every change flag first
141c3579d  CALL 0x1443d8d00                   ; memcmp(settings+0x40, input, 0x40)
141c357a4  JNZ 0x141c357b2                    ; differ -> apply
141c357a6  CMP byte ptr [RBX+0x1b4],0x0
141c357ac  JNZ 0x141c35a65                    ; already applied once -> return, +0x1b0 stays 0
```

The input block is 64 bytes: a 12-byte header at `+0x0` (copied to `settings+0x40`) and the
thirteen tier ints at `+0xc … +0x3c`. The applier **writes the clamped values back into the
caller's own block** — `141c35822 MOV dword ptr [RDI+R8*4+0xc],EDX` inside the loop
(`141c357e5` reads, `141c3582a CMP R8,0xd` bounds) — so the snapshot at `settings+0x40` and the
caller's block stay equal and a second identical call is a no-op.

### 2.1 Clamp

```
141c357cf  MOV RBP,0x2aaaaaaaaaaaaaab        ; /0x30 magic for the device tier list
141c357ea  CMP R8,0x5                        ; only index 5 takes this arm
141c357f0  MOV EDX,dword ptr [RSI+R8*4]       ; RSI = 0x1451e3780, maxima[13]
141c357f6  MOV RCX,qword ptr [R10+0x48]       ; R10 = [0x1462bc5e0], the device
141c357fd  SUB RCX,qword ptr [R10+0x40]
141c35804  SAR RDX,0x3                        ; (end - base)/0x30 = ViewDistanceTierCount
141c35812  DEC EDX                            ; count - 1
141c35817  CMOVG EDX,0x3                      ; min(…, 3)
141c3581e  CMOVGE EDX,R9D                     ; min(…, input)
```

So index 5 is `min(input, 3, ViewDistanceTierCount-1)`; every other index is `min(input, max[i])`
with the maxima table at `0x1451e3780` (`02,03,04,02,02,03,01,02,01,01,04,04,05`, then a zero
dword). The thirteen names are at `0x145f046a0` and were re-read for this document
(`ptr_strings`): `Water, Lighting, Shadow, Terrain, Texture, Anti-Aliasing, SMAA, Shader,
PostEffects, VSYNC, Object, ViewDistance, FSRUpscaling`. Slot `i` is `settings + 0x4c + 4*i`
(reader `0x141cd147c` `mov r9d,[r14+rax*4+0x4c]` per `ENGINE-GRAPHICS-OPTION-TABLES.md` §4.2).

### 2.2 Flags, copy, and helper order

```
141c358f5  CMP dword ptr [RBX+0x60],R11D      ; Anti-Aliasing
141c358fb  MOV dword ptr [RBX+0x1b0],0x80
141c35905  CMP dword ptr [RBX+0x68],R8D       ; Shader
141c3590b  OR  dword ptr [RBX+0x1b0],0x100
141c35915  CMP dword ptr [RBX+0x70],ECX       ; VSYNC
141c3591a  CMP byte ptr [RBX+0x1b4],0x0       ; … or first apply
141c35923  OR  dword ptr [RBX+0x1b0],0x400
141c3592d  CMP dword ptr [RBX+0x74],R9D       ; Object
141c35933  OR  dword ptr [RBX+0x1b0],0x800
141c3593d  CMP dword ptr [RBX+0x7c],EDX       ; FSRUpscaling
141c35942  OR  dword ptr [RBX+0x1b0],0x8000
141c35950  MOV EAX,dword ptr [RDI+0xc]
141c35953  MOV dword ptr [RBX+0x4c],EAX       ; … through +0x7c at 141c35992, index order
141c35995  CALL 0x141c35a80                   ; Object         (index 10)
141c3599a  CALL 0x141c35b60                   ; ViewDistance   (index 11)
141c359a2  CALL 0x141c35c60                   ; Lighting       (index  1)
141c359aa  CALL 0x141c35dc0                   ; Water          (index  0)
141c359af  CALL 0x141c35eb0                   ; Shadow         (index  2)
141c359b7  CALL 0x141c35ff0                   ; Terrain        (index  3)
```

The helpers are **not** called in option order. Each of the six is a five-byte `E9` thunk:

| thunk | body | option (slot) |
|---|---|---|
| `0x141c35a80` | `JMP 0x14f8da980` | Object (`+0x74`) |
| `0x141c35b60` | `JMP 0x14f8db090` | ViewDistance (`+0x78`) |
| `0x141c35c60` | `JMP 0x14f8db900` | Lighting (`+0x50`) |
| `0x141c35dc0` | `JMP 0x14f8dc270` | Water (`+0x4c`) |
| `0x141c35eb0` | `JMP 0x14f8dcd00` | Shadow (`+0x54`) |
| `0x141c35ff0` | `JMP 0x14f8dd560` | Terrain (`+0x58`) |

After the helpers, the applier finishes the two options it derives itself (Texture, PostEffects)
and sets `+0x1b4 = 1` (`141c35a5e`).

Each helper ends by comparing the block it owns against a stack copy and OR-ing **its own** bit
into `+0x1b0`, so a bit means "this option's field block changed", not "this option's slot
changed". Consumers use the bits exactly that way (§9).

### 2.3 The `+0x1b0` bits (proven by the OR and by a consumer)

| bit | set by | option | consumer that tests it |
|---:|---|---|---|
| `0x0002` | `0x14f8dc38b` (Water block differs) | Water | `0x141d8ceeb`, `0x141daa60b`, `0x141e79474`, `0x141ec5510` |
| `0x0004` | `0x14f8dba57` (`+0xe8`/`+0xea`) | Lighting (enable) | — no reader in the scan |
| `0x0008` | `0x14f8dceaf` (Shadow block, 32 B) | Shadow | `0x141e9ea00` |
| `0x0010` | `0x14f8dba75` (`+0x124` block, 0x40 B) | Lighting (SSAO params) | `0x141da3e00` |
| `0x0020` | `0x14f8dd6c6` (Terrain block, 28 B) | Terrain | `0x141da5780`, `0x141eb8a10` |
| `0x0040` | `0x141c359fd` (`+0x180` texture level) | Texture | `0x141ebc2df` (then reads `+0x180`) |
| `0x0080` | `0x141c358fb` | Anti-Aliasing | `0x141c4264d`, `0x141e98933` |
| `0x0100` | `0x141c3590b` | Shader | `0x141e9867a` |
| `0x0200` | `0x141c35a54` (`+0x184…+0x189`) | PostEffects | `0x141d9edb9` (then reads `+0x184`) |
| `0x0400` | `0x141c35923` | VSYNC / first apply | `0x141c42670` |
| `0x0800` | `0x141c35933`, `0x14f8daa80` | Object | `0x141c9e860`, `0x141cad717`, `0x141e7d9a0`, `0x141e90510` |
| `0x2000` | `0x14f8db182` | ViewDistance | `0x141e962f0`, `0x141eb8a10` (`0x2020`) |
| `0x4000` | `0x14f8dba91` (mask decoded `0x4000`) | Lighting (`+0x194`) | `0x141e88d50` |
| `0x8000` | `0x141c35942` | FSRUpscaling | `0x141e854b0` |

`0x141da0c8b` tests `0x2800` = ViewDistance **or** Object: both feed the prop path, which is why
that one site tests them together.

Note that `0x40` is set by two independent producers (Texture level at `0x141c359fd`,
Lighting `+0x194` at `0x14f8dba91`). The consumer `0x141ebc2d8` reads `+0x180` after testing
`0x40`, so the bit is **not exclusively** Texture's; it is recorded as shared, and which producer
a given consumer means is not established.

---

## 3. Option 0 — Water, `+0x4c`, max 2

Body `0x14f8dc270` (thunk `0x141c35dc0`), reads `+0x4c` at `0x14f8dc295`.

| field | tier 0 | tier 1 | tier 2 | written at |
|---|---|---|---|---|
| `+0xec` u16 | `0x0000` | `0x0001` | `0x0101` | `0x14f8dc324`, `0x14f8dc2f5`, `0x14f8dc2b4` |
| `+0xf0` float | 0.5 | 0.5 | 1.0 | `0x14f8dc35c` (shared arm), `0x14f8dc2bd` (1.0f) |
| `+0xf4` u16 | `0x0000` | `0x0101` | `0x0101` | `0x14f8dc336`, `0x14f8dc2a6` |
| `+0xf8` u32 | 0 | 1536 (`0x600`) | 2048 (`0x800`) | `0x14f8dc33d`, `0x14f8dc2fc`, `0x14f8dc2c7` |
| `+0xfc` u32 | 32 (`0x20`) | 64 (`0x40`) | 128 (`0x80`) | `0x14f8dc347`, `0x14f8dc311`, `0x14f8dc2e2` |
| `+0x100` float | 16.0 | 16.0 | 16.0 | `0x14f8dc28f` (constant `0x1526a9f3e ^ 0xb0b148ff`) |

`+0x100` is written **before** the branch, so it is unconditional.

Change flag: `0x2`, set when any of the three qwords `+0xec`, `+0xf4`, `+0xfc` changed
(`0x14f8dc362`–`0x14f8dc38b`; the comparison covers `+0xec … +0x103`, 24 bytes, so it includes
`+0xf0`, `+0xf8` and `+0x100` too). `+0xec`/`+0xf4` leading bytes are additionally compared as
byte pairs at `0x14f8dc324`.

Consumers (from the flag and field scans):

| field | site | what the code does |
|---|---|---|
| `+0xfc` | `0x141ec29e2` | `(n+1)²·8` bytes allocated — a square patch grid |
| `+0xfc` | `0x141ec65a0`, `0x141ec65c1`, `0x141ec65e1` | `(n+1)·row + col` index arithmetic |
| `+0xf8` | `0x141ec4587` | stored twice into a draw record (`[RSP+0x70]`, `[RSP+0x74]`) |
| `+0x100` | `0x141ec7afd` | `COMISS` against a computed water extent, branch at `0x141ec7b0a` |
| `+0xec` byte | `0x141de222c` | `MOVZX EAX,byte [RCX+0xec]` → a byte flag |
| `+0xec` byte | `0x141ec3ba6` | `CMP byte [R12+0xec],BL` — early-out gate |
| `+0xf4` byte | `0x141d1ba40` | `CMP byte [RAX+0xf4],0` |
| `+0xf4` high byte `+0xf5` | `0x141ec3b94` | `CMP byte [R12+0xf5],0` (different arm than `+0xec`) |

**Named by shape, not traced:** `+0xf8` (a size, 1536/2048), `+0xec`/`+0xf4` (per-byte feature
flags whose meaning is not established), `+0xf0` (0.5/1.0 — a scale).

## 4. Option 1 — Lighting, `+0x50`, max 3

Body `0x14f8db900` (thunk `0x141c35c60`), reads `+0x50` at `0x14f8db933`.

The block this helper owns is `+0x124 … +0x163` (the 0x40-byte `memcmp` at `0x14f8dba6c`), plus
`+0xe8`/`+0xea`, `+0x154`/`+0x158`/`+0x15c`/`+0x160` and `+0x194`.

| field | tier 0 | tier 1 | tier 2 | tier 3 | written at |
|---|---|---|---|---|---|
| `+0xe8` u16 | `0x0000` | `0x0100` | `0x0101` | `0x0101` | `0x14f8dba1e`, `0x14f8db9d6`, `0x14f8db96c` |
| `+0xea` u8 | 0 | 1 | 1 | 1 | `0x14f8dba27`, `0x14f8db95c` |
| `+0x124` u8 | 0 | 1 | 1 | 1 | `0x14f8dba2e`, `0x14f8db963` |
| `+0x154` (NUM_DIRECTIONS) | not written | 6 | 8 | 8 | `0x14f8db9eb`, `0x14f8db975` |
| `+0x158` (NUM_STEPS) | not written | 2 | 4 | 4 | `0x14f8db9fd`, `0x14f8db97f` |
| `+0x15c` (KERNEL_RADIUS) | not written | 2 | 4 | 4 | `0x14f8dba0f`, `0x14f8db989` |
| `+0x160` (USE_ADAPTIVE_SAMPLING) | not written | 0 | 1 | 1 | `0x14f8dba15`, `0x14f8db993` |
| `+0x194` u16 | `0x0000` | `0x0000` | `0x0001` | `0x0101` | `0x14f8dba3e` (0/1), `0x14f8db9cd` (t2), `0x14f8db9b5` (t3) |

**Tier 0 does not write `+0x154 … +0x160`.** It only clears the enable flags, so those four fields
keep whatever the previous tier left there; the `0x10` block compare then reports "unchanged" for
them. Any consumer that reads them at tier 0 reads stale values — this is the engine's behaviour,
not a viewer choice, and a faithful viewer must reproduce the skip (or print an omission).

### 4.1 The four numeric fields are SSAO shader parameters — named

The `0x10` consumer `0x141da3df6` builds a named-parameter block from `settings+0x154/158/15c/160`:

```
141da3fc0  LEA R9,[RDI+0x154]          ; value
141da3fc7  LEA R8,[0x145200630]        ; "NUM_DIRECTIONS"
141da3fd4  CALL 0x141e09c60
141da3ff4  LEA R9,[RDI+0x158]
141da3ffb  LEA R8,[0x145200620]        ; "NUM_STEPS"
141da4028  LEA R9,[RDI+0x15c]
141da402f  LEA R8,[0x145200708]        ; "KERNEL_RADIUS"
141da405c  CMP byte ptr [RDI+0x160],0x0
141da4070  LEA R8,[0x1452006f0]        ; "USE_ADAPTIVE_SAMPLING" (only when +0x160 != 0)
```

The strings are ASCII at those addresses (checked as bytes), and the neighbouring literals in the
same table are `SSAO_THREAD_GROUPS_X/Y` (`0x145200658` / `0x145200640`), `cbScattering`
(`0x145200600`), `cbSkyCube` (`0x145200610`), `data/shaders/fx/ambient_ssao.fx`
(`0x1452006d0`). So **Lighting = the SSAO quality preset**, proven by the parameter names, not by
the option name.

### 4.2 The three byte gates name shader defines

Each is `CMP byte [settings+X],0` / `JZ` / `LEA RDX,[string]` / `CALL 0x14004f950`:

| field | value by tier | string | site |
|---|---|---|---|
| `+0xea` | 0 / 1 / 1 / 1 | `USE_COMPLEX_LIGHTING` (`0x14520adf8`) | `0x141e7927d`, `0x141e7929c` |
| `+0x124` | 0 / 1 / 1 / 1 | `DISABLE_SSAO_SAMPLING` (`0x14520c5f0`) | `0x141eb0075`, `0x141eb0094` |
| `+0x194` low byte | 0 / 0 / 1 / 1 | `DISABLE_LSAO_SAMPLING` (`0x14520b290`) | `0x141e88b6b`, `0x141e88b78` |

`+0xe8` is read as bytes: low byte (`+0xe8`, 1 at tiers 2-3) at `0x141d8e8ac`, `0x141d8e8c0`,
`0x141e78f23`; its partner byte at `+0xe9` (1 at tiers 1-3) is implied by `0x0100`/`0x0101`.
`+0x194` high byte (`+0x195`, 1 only at tier 3) is tested at `0x141e88483` (`SHR CX,8`).

**UNKNOWN — the polarity of `0x14004f950`.** It is called once per gate with the name string; the
single callee was not decompiled, so whether it *adds* the define when the flag is non-zero or
*removes* it is not established. The tier→flag mapping above is proven; the "on/off" reading is
not. A solver that wants the shader truth must read `0x14004f950`.

Change flags: `0x4` (`+0xe8`/`+0xea`, `0x14f8dba57`), `0x10` (`+0x124` block, `0x14f8dba75`),
`0x4000` (`+0x194`, `0x14f8dba91` running `OR [RDI+0x1b0],EBX` with `EBX = 0x4000`).

Other consumers: `0x141d8ec46` (`+0xe8`), `0x141e7928f` (`+0xea`), `0x141eb0083` (`+0x124`),
`0x141dc28e5`, `0x141e86933` (`+0x124`), `0x141e88473` (`+0x194` word), `0x141e88b6b`,
`0x141e88da8`, `0x141efaf36` (`+0x194` byte), `0x141dc3e4c` (`+0x154` again, as a dword).

## 5. Option 2 — Shadow, `+0x54`, max 4

Body `0x14f8dcd00` (thunk `0x141c35eb0`), reads `+0x54` at `0x14f8dcd53`. It also writes a dword
into `.text1` (§12).

| field | t0 | t1 | t2 | t3 | t4 | written at |
|---|---|---|---|---|---|---|
| `+0x104` u16 | 1 | 1 | 1 | 1 | 1 | `0x14f8dcd25` |
| `+0x108` u32 | 2048 | 2560 | 3072 | 4096 | 5120 | `0x14f8dce55`, `0x14f8dce37`, `0x14f8dcdfb`, `0x14f8dcdd4`, `0x14f8dcda9` |
| `+0x10c` u32 | 2048 | 2560 | 3072 | 4096 | 5120 | `0x14f8dce5b`, `0x14f8dce3d`, `0x14f8dce11`, `0x14f8dcde6`, `0x14f8dcdaf` |
| `+0x110` u32 | 6 | 6 | 6 | 6 | 6 | `0x14f8dce84` (t<2), `0x14f8dcd8b` |
| `+0x114` u32 | 0 | 0 | 0 | 0 | 0 | `0x14f8dcd3b` |
| `+0x118` u8 | 1 | 1 | 1 | 1 | 1 | `0x14f8dcd42` |
| `+0x119` u8 | 0 | 0 | 1 | 1 | 1 | `0x14f8dce65` (t<2), `0x14f8dcd71` |
| `+0x11c` float | 0.25 | 0.25 | 0.25 | 0.25 | 0.25 | `0x14f8dcd49` (`0x3e800000`) |
| `+0x120` u32 | 2 | 2 | 3 | 3 | 4 | `0x14f8dce6c`, `0x14f8dce23`, `0x14f8dcdec`, `0x14f8dcdb9` |

Every tier writes the whole block (no stale field, unlike Lighting). `+0x108` and `+0x10c` are
always equal; the constructor's defaults are 1536/1536 (`0x141c34e4a`, `0x141c34e54`) so the
shipped ladder starts above them.

Change flag: `0x8`, from a 32-byte compare of `+0x104 … +0x123` (`0x14f8dcea6` with size
`0x1526a9f7e ^ 0x15e98168 = 32`, `0x14f8dceaf`).

Consumer: `0x141e9ea00` `TEST byte [RAX+0x1b0],0x8` → `CALL 0x141ea0790` then `CALL 0x141ea05d0`
(in the `0x141ea0…` `CShadowManager` region; `ENGINE-SETTINGS-RE-RESULTS.md` §4 places the ctor
at `0x141e9d…`), i.e. "shadow settings changed → rebuild the shadow resources". `+0x118` is read
at `0x141f08482`, `+0x119` at `0x141de2389` (`MOVZX`, then `NEG CL` — used as a select).

**Field names:** `+0x108`/`+0x10c` are the classic square shadow-map edges (2048…5120) and
`+0x120` the 2…4 count; both are **INFERRED from shape** — no direct reader of `+0x108` exists in
the scan, so the fields travel inside the 32-byte block and are consumed downstream. Do not
present them as "cascade count" without that reader.

## 6. Option 3 — Terrain, `+0x58`, max 2

Body `0x14f8dd560` (thunk `0x141c35ff0`), reads `+0x58` at `0x14f8dd573`.

| field | tier 0 | tier 1 | tier 2 | written at |
|---|---|---|---|---|
| `+0x164` u32 | 78 643 200 (75 MiB) | 167 772 160 (160 MiB) | 209 715 200 (200 MiB) | `0x14f8dd680`, `0x14f8dd60e`, `0x14f8dd5a8` |
| `+0x168` u32 | 15 728 640 (15 MiB) | 20 971 520 (20 MiB) | 26 214 400 (25 MiB) | `0x14f8dd693`, `0x14f8dd61f`, `0x14f8dd5ab` |
| `+0x16c` float | 0.0 | −0.15 | −0.3 | `0x14f8dd693` (qword → `+0x16c`=0), `0x14f8dd626`, `0x14f8dd5b5` |
| `+0x170` u32 | 2 | 3 | 5 | `0x14f8dd69e` (qword), `0x14f8dd63e`, `0x14f8dd5bf` |
| `+0x174` u32 | 0 | 256 (`0x100`) | `0x01010101` | `0x14f8dd69e` (qword), `0x14f8dd651`, `0x14f8dd5d5` |
| `+0x178` u16 | 0 | 1 | `0x0101` | `0x14f8dd686`, `0x14f8dd663`, `0x14f8dd5e9` |
| `+0x17c` u32 | 0 | 1 | 2 | `0x14f8dd68d`, `0x14f8dd676`, `0x14f8dd5f1` |

Change flag: `0x20`, 28-byte compare of `+0x164 … +0x17f` (`0x14f8dd6b8`, size
`0x1526a9fa2 ^ 0x89482428 = 28`, `0x14f8dd6c6`).

Consumers:

| field | site | code |
|---|---|---|
| `+0x164` | `0x141eba893` | `CVTSI2SS` ×`[settings+0xb0]` → `CVTTSS2SI` → `DIV R14D` (a budget / divisor) |
| `+0x168` | `0x141eb98d9` | `CVTSI2SS` ×`[settings+0xb0]` → `CVTTSS2SI` → compared with a count (`CMP EDX,EBP`) |
| `+0x16c` | `0x141de3bdc` | exponent of `powf`: base 2.0 (`0x14550da48`), exponent `+0x16c` → a mip/LOD bias |
| `+0x170` | `0x141da64d5` | `MOV EDX,[+0x170]`; if `[RCX+0x1d8] != 0` use `0x270f`; store to `[RCX+0x1a8]` |
| `+0x17c` | `0x141da6da9` | `CMP dword [+0x17c],0` / `JZ` — a boolean gate on the prop path |
| `+0x174` | `0x141de7580`, `0x141de77da`, `0x141de7c1e`, `0x141de897c` | four separate byte comparisons |

`+0xb0` is `TerrainCacheSizeFactor` from the same `QualityLevelN` record
(`ENGINE-GRAPHICS-SETTINGS.md` §3: `FUN_141c72190` writes it at `+0xb0`), so the two byte budgets
are **scaled by the ViewDistance tier's cache factor** and are not absolute.

`+0x170` = 2/3/5 and `+0x17c` = 0/1/2 are **named by shape**: a count and a three-state selector.

## 7. Option 10 — Object, `+0x74`, max 4

Body `0x14f8da980` (thunk `0x141c35a80`), reads `+0x74` at `0x14f8da98b`.

| field | t0 | t1 | t2 | t3 | t4 | written at |
|---|---|---|---|---|---|---|
| `+0x80` u32 | 2 | 1 | 0 | 0 | 0 | `0x14f8daa4b`, `0x14f8daa1d`, `0x14f8da99f` |
| `+0x88` u32 | 50 | 60 | 70 | 85 | 100 | `0x14f8daa51`, `0x14f8daa2e`, `0x14f8daa00`, `0x14f8da9e3`, `0x14f8da9b3` |
| `+0x8c` float | 3.0 | 2.5 | 1.8 | 1.4 | 1.0 | `0x14f8daa5b`, `0x14f8daa34`, `0x14f8daa06`, `0x14f8da9e9`, `0x14f8da9bd` |

Change flag: `0x800`, from comparing the two qwords `+0x80` and `+0x88`
(`0x14f8daa65`–`0x14f8daa80`), i.e. `+0x80 … +0x8f`.

Note the constructor writes `+0x84 = 0xffffffff` (`0x141c34dcd`) and the qword store at
`0x141c34dc5` leaves `+0x80 = 0`; `+0x84` is **not** written by this helper and is written by the
render-thread drain (`0x141c465be`) and by `0x141c40f13`.

### 7.1 `+0x80` is a LOD-level floor

```
141cc204d  MOV EAX,dword ptr [R8+0x80]
141cc2054  CMP R9D,EAX
141cc2057  CMOVGE EAX,R9D              ; level = max(level, settings+0x80)
```

and the level search at `0x141e7eecd` / `0x141e92add` uses it as the lower bound:

```
141e7eecd  MOVSXD R8,dword ptr [RAX+0x80]
141e7ef03  JNS 0x141e7eed6             ; walk levels downward, stop at +0x80
```

So 0 = full detail (tiers 2-4), 2 = two levels coarser (tier 0).

### 7.2 `+0x88` and `+0x8c` are two factors of one integer distance — formula

`0x141da0fde … 0x141da107a` (prop path, the same function family as the cull at `0x141da6d90`):

```
141da0fe5  MOV EAX,[RBX+0x78]          ; ViewDistance tier
141da0ff0  MOVSS XMM1,[0x14550da48]    ; 2.0
141da0ff8  CALL 0x1443fe4c0            ; powf(tier, 2.0)
141da1001  MULSS XMM9,[0x14550d5cc]    ; * 0.15
141da100a  ADDSS XMM9,[0x14550d868]    ; + 1.0
141da1013  MOV EAX,[RBX+0x88]          ; Object percent
141da1022  MULSS XMM8,[0x14550d4bc]    ; * 0.01
141da102b  ADDSS XMM8,[0x14550d700]    ; + 0.5
141da103c  MOVSS XMM0,[RBX+0x8c]
141da1044  CALL 0x1443fe4c0            ; powf(f, 2.0)
141da1051  DIVSS XMM1,XMM0             ; 1 / f²
141da1055  MULSS XMM1,[0x14550d694]    ; * 0.4
141da105d  ADDSS XMM1,[0x14550d868]    ; + 1.0
141da1065  MOVAPS XMM0,XMM9
141da1069  MULSS XMM0,[0x14550df98]    ; * 10240.0
141da1071  MULSS XMM0,XMM8
141da1076  MULSS XMM0,XMM1
141da107a  CVTTSS2SI RCX,XMM0          ; truncated to an integer
141da107f  MULSS XMM9,[0x14550df50]    ; * 2048.0 (second term, ViewDistance only)
```

```
value = trunc( 10240 · (1 + 0.15·vdTier²) · (0.5 + 0.01·pct) · (1 + 0.4 / f²) )
```

At ViewDistance tier 0: Object tier 0 → 10 695, tier 4 → 21 504. The result is an **integer**
(`CVTTSS2SI`), so it is a count/bucket, not a float distance. What it is used for after
`0x141da107a` is **not traced** (`141da10a7 MOV dword [RBP-0x5d],0x60` and the following stores
were not decoded).

Other consumers: `+0x88` passed as `R9D` to `0x141efffd0` (`0x141efd7bf`), `+0x8c` multiplied by a
per-instance value at `0x141e954f4`.

## 8. Option 11 — ViewDistance, `+0x78`, max 4

Body `0x14f8db090` (thunk `0x141c35b60`). It reads `+0x78` (`0x14f8db099`), the list base
`+0x198` (`0x14f8db0a4`) and end `+0x1a0` (`0x14f8db0b2`), and copies element `tier` of a
**0x58-byte** record into `+0x90 … +0xe7`:

```
14f8db0b9  MOV RAX,[0x1526a9f20]       ; 0x2e8ba2e8ba2e8ba3
14f8db0c0  MOV RDX,0x62708ba57127c26c
14f8db0ca  XOR RAX,RDX                 ; 0x2e8ba2e8ba2e8ba3 = the /0x58 magic (structural)
14f8db0df  IMUL RCX                    ; (end - base) * magic
14f8db0fc  SAR RDX,0x4                 ; /0x58 -> element count
14f8db120  CMP R10,RDX                 ; tier < count ?
14f8db125  IMUL RAX,R10,0x58
14f8db129  MOVUPS XMM0,[RAX+R8]        ; six 16-byte blocks + one qword
...
14f8db165  MOVSD [R9+0x50],XMM1        ; last 8 bytes -> +0xe0
```

If `tier >= count` **nothing is copied** — the previous record stays. Change flag: `0x2000`,
from a 0x58-byte compare at `0x14f8db179` (`MOV R8D,0x58` at `0x14f8db16b`; `OR …,0x2000` at
`0x14f8db182`).

The record fields (`ENGINE-GRAPHICS-SETTINGS.md` §3, `FUN_141c72190`): `+0x90` ViewDistance,
`+0x98` ObjectViewDistance, `+0xa0` ClusterStartDistance, `+0xa8` ClusterViewDistance,
`+0xb0` TerrainCacheSizeFactor / `+0xb4` DClusterCacheSizeFactor, `+0xb8`
MinimumObjectSizeInPixels / `+0xbc` PropFadeDistanceMultiplier, then the `LODDistances` ladder at
`+0xc0 … +0xe0`. The copy moves `+0x90`–`+0xe7`, which covers all of them (0x58 bytes).

## 9. The seven options the applier handles inline

| option | index | slot | derived field | value | evidence |
|---|---|---:|---|---|---|
| Texture | 4 | `+0x5c` | `+0x180` texture start level | t0→2, t1→1, t2→0 (`2 − tier`) | `0x141c359eb`, `0x141c359df`, `0x141c359d3`; flag `0x40` at `0x141c359fd` |
| PostEffects | 8 | `+0x6c` | `+0x184 … +0x189`, six bytes | all `= (tier != 0)` | `0x141c35a04` (`CMP [RBX+0x6c],0`), stores `0x141c35a1e`–`0x141c35a3c`; flag `0x200` at `0x141c35a54` |

The remaining five are **copied and flagged only** — the applier writes no derived field for them:

| option | index | slot | flag | consumer |
|---|---:|---:|---:|---|
| Anti-Aliasing | 5 | `+0x60` | `0x80` | `0x141c4264d` (`TEST byte …,0x80`), `0x141e98933` |
| SMAA | 6 | `+0x64` | none | none found (field not scanned) |
| Shader | 7 | `+0x68` | `0x100` | `0x141e9867a` |
| VSYNC | 9 | `+0x70` | `0x400` | `0x141c42670` |
| FSRUpscaling | 12 | `+0x7c` | `0x8000` | `0x141e854b0` |

Anti-Aliasing is additionally clamped against the device's ViewDistance tier count
(`0x141c357f6`–`0x141c35817`), so its legal maximum is 3 *and* at most `count − 1`.

---

## 10. Decoded constants

Every XOR site in the six helpers, read from the image and decoded by script (`bytes_at`, width
and key taken from the instruction). "raw" is the bytes in file order.

| helper | site | const addr | width | raw | key | decoded | field |
|---|---|---|---:|---|---|---|---|
| Object | `14f8da9d8` | `0x1526a9f0c` | 4 | `ffffffff` | `0xffffffaa` | **85** | `+0x88` t3 |
| Object | `14f8da9f5` | `0x1526a9f10` | 4 | `480facff` | `0xffac0f0e` | **70** | `+0x88` t2 |
| Object | `14f8daa12` | `0x1526a9f14` | 4 | `2849c1d3` | `0xd3c14929` | **1** | `+0x80` t1 |
| Object | `14f8daa23` | `0x1526a9f18` | 4 | `1041574d` | `0x4d57412c` | **60** | `+0x88` t1 |
| Object | `14f8daa40` | `0x1526a9f1c` | 4 | `89df4931` | `0x3149df8b` | **2** | `+0x80` t0 |
| ViewDistance | `14f8db0b9` | `0x1526a9f20` | 8 | `cf4909cb4d29fb4c` | `0x62708ba57127c26c` | `0x2e8ba2e8ba2e8ba3` = ⌈2⁶⁸/88⌉ | /0x58 magic |
| Lighting | `14f8db9a9` | `0x1526a9f28` | 2 | `8b3c` | `0x3d8a` | **0x0101** | `+0x194` t3 |
| Lighting | `14f8db9c1` | `0x1526a9f2a` | 2 | `2448` | `0x4825` | **0x0001** | `+0x194` t2 |
| Lighting | `14f8db9df` | `0x1526a9f2c` | 4 | `89342448` | `0x4824348f` | **6** | `+0x154` t1 |
| Lighting | `14f8db9f1` | `0x1526a9f30` | 4 | `c7c1ffff` | `0xffffc1c5` | **2** | `+0x158` t1 |
| Lighting | `14f8dba03` | `0x1526a9f34` | 4 | `ff0048c1` | `0xc14800fd` | **2** | `+0x15c` t1 |
| Lighting | `14f8dba32` | `0x1526a9f38` | 2 | `e120` | `0x20e1` | **0** | `+0x194` t0/t1 |
| Lighting | `14f8dba85` | `0x1526a9f3a` | 4 | `beffffff` | `0xffffbfbe` | **0x4000** | flag mask |
| Water | `14f8dc283` | `0x1526a9f3e` | 4 | `ff4831f1` | `0xb0b148ff` | **16.0f** (`0x41800000`) | `+0x100` |
| Water | `14f8dc2d7` | `0x1526a9f42` | 4 | `5e44888e` | `0x8e8844de` | **128** | `+0xfc` t2 |
| Water | `14f8dc2ea` | `0x1526a9f46` | 2 | `0a03` | `0x030b` | **1** | `+0xec` t1 |
| Water | `14f8dc306` | `0x1526a9f48` | 4 | `00004921` | `0x21490040` | **64** | `+0xfc` t1 |
| Water | `14f8dc319` | `0x1526a9f4c` | 2 | `ca49` | `0x49ca` | **0** | `+0xec` t0 |
| Water | `14f8dc32b` | `0x1526a9f4e` | 2 | `c1c2` | `0xc2c1` | **0** | `+0xf4` t0 |
| Water | `14f8dc351` | `0x1526a9f50` | 4 | `2a88865b` | `0x6486882a` | **0.5f** (`0x3f000000`) | `+0xf0` t0/t1 |
| Shadow | `14f8dcd17` | `0x1526a9f54` | 2 | `0300` | `0x0002` | **1** | `+0x104` |
| Shadow | `14f8dcd2d` | `0x1526a9f56` | 4 | `0049c1ca` | `0xcac14900` | **0** | `+0x114` |
| Shadow | `14f8dcd7d` | `0x1526a9f5a` | 4 | `0a48c7c1` | `0xc1c7480c` | **6** | `+0x110` t≥2 |
| Shadow | `14f8dcd9d` | `0x1526a9f5e` | 4 | `d90fa2c3` | `0xc3a21bd9` | **5120** | `+0x108` t4 |
| Shadow | `14f8dcdc8` | `0x1526a9f62` | 4 | `4801f149` | `0x49f11148` | **4096** | `+0x108` t3 |
| Shadow | `14f8dcdda` | `0x1526a9f66` | 4 | `c1ca1888` | `0x8818dac1` | **4096** | `+0x10c` t3 |
| Shadow | `14f8dcdfb` | `0x1526a9f6a` | 4 | `91d2f15d` | `0x5df1de91` | **3072** | `+0x10c` t2 |
| Shadow | `14f8dce17` | `0x1526a9f6e` | 4 | `3c57488d` | `0x8d48573f` | **3** | `+0x120` t2 |
| Shadow | `14f8dce2b` | `0x1526a9f72` | 4 | `bec847fe` | `0xfe47c2be` | **2560** | `+0x108` t1 |
| Shadow | `14f8dce49` | `0x1526a9f76` | 4 | `65488d8f` | `0x8f8d4065` | **2048** | `+0x108` t0 |
| Shadow | `14f8dce76` | `0x1526a9f7a` | 4 | `36bc019a` | `0x9a01bc30` | **6** | `+0x110` t<2 |
| Shadow | `14f8dce8b` | `0x1526a9f7e` | 4 | `4881e915` | `0x15e98168` | **32** | compare size |
| Terrain | `14f8dd59a` | `0x1526a9f82` | 4 | `0fa2c35f` | `0x5343a20f` | **209 715 200** | `+0x164` t2 |
| Terrain | `14f8dd5c9` | `0x1526a9f86` | 4 | `8899150f` | `0x0e149889` | **0x01010101** | `+0x174` t2 |
| Terrain | `14f8dd5db` | `0x1526a9f8a` | 2 | `a2c3` | `0xc2a3` | **0x0101** | `+0x178` t2 |
| Terrain | `14f8dd600` | `0x1526a9f8c` | 4 | `415649c7` | `0xcd495641` | **167 772 160** | `+0x164` t1 |
| Terrain | `14f8dd611` | `0x1526a9f90` | 4 | `c6870fa2` | `0xa34f87c6` | **20 971 520** | `+0x168` t1 |
| Terrain | `14f8dd630` | `0x1526a9f94` | 4 | `c34e8d34` | `0x348d4ec0` | **3** | `+0x170` t1 |
| Terrain | `14f8dd645` | `0x1526a9f98` | 4 | `36498d8e` | `0x8e8d4836` | **256** | `+0x174` t1 |
| Terrain | `14f8dd657` | `0x1526a9f9c` | 2 | `a9f6` | `0xf6a8` | **1** | `+0x178` t1 |
| Terrain | `14f8dd66a` | `0x1526a9f9e` | 4 | `5d3c4c8b` | `0x8b4c3c5c` | **1** | `+0x17c` t1 |
| Terrain | `14f8dd6a9` | `0x1526a9fa2` | 4 | `34244889` | `0x89482428` | **28** | compare size |

Plain immediates (no key): Object `+0x8c` 3.0/2.5/1.8/1.4/1.0 (`0x40400000`, `0x40200000`,
`0x3fe66666`, `0x3fb33333`, `0x3f800000`); Water `+0xf8` 0/1536/2048 and `+0xfc` 32/64/128;
Shadow `+0x11c` 0.25f; Terrain `+0x164` 78 643 200, `+0x168` 0/15 728 640/26 214 400, `+0x16c`
0/−0.15/−0.3 (`0xbe19999a`, `0xbe99999a`), `+0x170` 2/5, `+0x17c` 0/2.

## 11. Cross-check against the viewer's runtime log

`%LOCALAPPDATA%\IslandEditor\log\runs\*\events.jsonl` contains, on every island:

```
cull     tier Low  objectViewDistance 375  propFade x120  minPixels 12
```

(seen in `01cf6b68`, `01f26b25`, `03ae58ae`, `03d37924`, `03fc7926`, `044c3c44`, `048f5c75`,
`0535558f`, …). That print comes from `Dx12Viewer.Props.cs:DrawProps` and reads
`EngineQualitySettings.ObjectViewDistance/PropFadeDistanceMultiplier/MinimumObjectSizeInPixels`.

**It is not a check of the Object option.** Those three values live at `+0x98`, `+0xbc` and
`+0xb8` of the `0x58`-byte record that option **11 (ViewDistance)** copies (§8); the Object option
writes `+0x80`, `+0x88`, `+0x8c` and touches none of them. So:

* the log **confirms** the record layout of §8 (three numbers from three distinct fields of the
  record, printed by name);
* the log does **not** confirm any value in §7, and a viewer that maps the `Object` row onto
  ObjectViewDistance / PropFade / MinPixels is reading the wrong option;
* the numbers themselves (375 / 120 / 12) are the shipped `QualityLevel0` element of the
  enginesettings document the viewer loaded. **Resolved (2026-11-08):** the base
  `data/config/engine/enginesettings/default.xml` carries `QualityLevel0` = `ViewDistance 450`,
  `ObjectViewDistance 375`, `ClusterViewDistance 400`; the `data0.rda` `packages/*` copy carries
  300. The viewer reads the base, so 375 is the shipped base value. The two are different shipped
  copies, not a contradiction and not a viewer package mode.

Independent check on the constants: the `+0xb0` factor that scales Terrain's two budgets is the
same `TerrainCacheSizeFactor` the viewer already parses (`ENGINE-GRAPHICS-SETTINGS.md` §3), and
`0x141eba893` multiplies it exactly as §6 says — two different data reads (the XML field and the
`MULSS`) agree.

## 12. Limits / what is still unknown

* `0x14004f950`'s polarity (add vs remove of a shader define) — §4.2.
* The consumer of `+0x108`/`+0x10c`/`+0x110`/`+0x114`/`+0x11c`/`+0x120`: no direct reader exists;
  the block travels to the render thread. The "shadow map edge / count" reading is **INFERRED**.
* `+0xe8`'s high/low bytes, `+0xea`, and `+0xf0`, `+0xf4`, `+0xf8`, `+0xec` byte fields: consumers
  located, meanings not established.
* The integer produced by the Object formula (§7.2) is not followed past `0x141da107a`.
* The SMAA slot (`+0x64`) has no change flag and its consumer was not scanned.
* The `.text1` store `0x14f8db99d MOV dword ptr [0x158662d35],0xa20f9090` inside the Lighting
  helper is a **real store into executable memory** (bytes `90 90 0f a2` = `nop; nop; cpuid`).
  Its purpose is not established; it is recorded because it fires on every Lighting tier ≥ 2 and
  is not a settings field.
