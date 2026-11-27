# Anno 1800 island reader — code defaults and required fields

Game: 1800        Topic: readers
Status: current
Last verified: 2026-11-08 (mtime)
Supersedes: -        Superseded by: -

Derived 2026-11-08 from `Anno1800.exe`
(`C:\Program Files (x86)\Steam\steamapps\common\Anno 1800\Bin\Win64\Anno1800.exe`,
image base `0x140000000`), Capstone via `tools\annore\re\exe_bytes.py`, no Ghidra.
Every code claim below is an address plus the instruction at it. Every data claim states the
population it was measured on.

This extends [READER-ISLAND-RULES.md](READER-ISLAND-RULES.md) §1.1–§1.3: the same three header
defaults are re-confirmed here, and the rest of the island reader's defaults — the map fallbacks,
`CoarseHeightMap`, `MinY`/`MaxY`, the material set, `UnitScale`, registration and prop instances —
are added. Where this file and an older doc disagree, this file wins for the fields it covers.

## 0. What a "default" means in this reader

**All island fields are read through typed helpers that take the substitute value as an argument.**

| kind | helper | default comes from |
|---|---|---|
| int32 | `0x1400997c0` (`mov edi, r9d` at `0x1400997d4`) | `r9d` |
| int16 | `0x140099860` (`movzx ebp, r9w` at `0x140099874`) | `r9w` |
| bool | `0x140099a40` (`movzx edi, r9b` at `0x140099a54`) | `r9b` |
| byte (tag 1) | `0x1400999a0` (`movzx ebp, r9b` at `0x1400999b4`) | `r9b` — used by `Rotation90` (§7.1) |
| float | `0x140099ae0` (`movaps xmm6, xmm3` at `0x140099af9`) | `xmm3` |
| utf-16 string | `0x14009da60` (`mov rdi, r9` at `0x14009da7a`) | `r9` = pointer to a `std::wstring` |
| vector3 | `0x14009a690` (`mov rdi, r9` at `0x14009a6bb`) | `r9` = pointer to a 3-float default |
| quaternion | `0x140df5ac0` | built in (`0,0,0,1`, see §7) |
| rgba | `0x140df5bf0` | built in (`1,1,1,1`, see §7) |

Each read arm loads the default into the destination **before** the lookup, then overwrites it only if
the chunk exists with the expected type tag — e.g. int32:

```
0x1400997dd  cmp byte ptr [rcx + 0x40], 0      ; direction: 0 = write
0x1400997e1  je 0x14009982c
...
0x14009980b  cmp ebx, -1                       ; chunk not found
0x14009980e  je 0x140099828
0x140099820  cmp dword ptr [rax], 4            ; wrong type tag
0x140099823  jne 0x140099828
0x140099825  mov edi, dword ptr [rax + 8]      ; value read
0x140099828  mov dword ptr [rsi], edi          ; store value or default
```

**The writer omits a field whose value equals that default.** This is the single most important fact
for reading population tables:

```
int32  : 0x14009982c  cmp r9d, dword ptr [r8]  ; value == default?
         0x14009982f  je 0x14009983f            ; yes -> write nothing
float  : 0x140099c10  cmp byte ptr [rcx + 0x40], 0
         0x140099c17  jne 0x140099ae0           ; write arm has no compare: always written
vector3: 0x14009adf3/0x14009ae01/0x14009ae10  ucomiss x/y/z vs default
         0x14009ae17  je 0x14009ae27            ; all three equal -> write nothing
string : 0x14009db44  mov rdx, rsi / mov rcx, rdi / call 0x140054040
         0x14009db4f  test eax, eax / 0x14009db51 je 0x14009db72   ; equal -> write nothing
         (0x140054040 is a UTF-16 strcmp of length and characters)
```

Three consequences, and they are the reason this document exists:

1. **Absence is not an error and not "0".** An absent field means *the island's value equals the code
   default*. The reader's substitute and the document's intended value coincide.
2. **A default is invisible in the data.** `MaxMeshLevel` is 8 on every island, so it is omitted on
   every island; the same is why 98 islands carry no `MaterialSetFileName` (§5). A field only appears
   when its value differs from the default.
3. **A viewer that substitutes a different value is wrong**, and one that substitutes the same value
   must still say so (`RenderOmission` + the address), because the value came from code, not from the
   island.

The single exception is `Terrain/Version`, which has no default (§1).

## 1. `Terrain/Version` — required, exactly 2

```
0x141dd6baa  mov r14d, 2                    ; writer's value (always written, 0x141dd6f5b)
0x141dd6b68  xor r13d, r13d                 ; r13 = 0, the "missing" value
0x141dd6b7b  cmp r15d, -1                   ; Terrain chunk absent?
0x141dd6b7f  je 0x141dd7c27                 ; yes -> success (nothing read)
0x141dd6b8c  call 0x14009c350               ; FileDb_SelectChunk("Terrain")
0x141dd6ec6  cmp ebx, -1                    ; "Version" not found
0x141dd6ec9  jne 0x141dd6ed3
0x141dd6ecb  mov r14d, r13d                 ; -> 0 (absent)
0x141dd6eee  je 0x141dd6ef5                 ; present and type tag 4
0x141dd6eeb  cmp dword ptr [rax], 4         ; present but wrong type
0x141dd6ef0  mov r14d, r13d                 ; -> 0
0x141dd6ef5  mov r14d, dword ptr [rax + 8]  ; value read
0x141dd6f73  cmp byte ptr [rsi + 0x40], 0  ; read direction?
0x141dd6f77  je 0x141dd6f83
0x141dd6f79  cmp r14d, 2
0x141dd6f7d  jne 0x141dd7c2b                ; -> xor al,al (0x141dd7c2b) = read failed
```

`0x141dd7c2b xor al, al` is the same failure return used by every other abort in
`CTerrainIsland::SerializeBinary 0x141dd6890`. So an island without `Terrain/Version`, or with any
value other than 2, does not load. This is the **only** field in the header/`Terrain` block that is
required.

Data: 301/301 installed islands load (`SequenceCore --island-audit`, 301 audited, 0 failed), i.e. all
301 carry `Version = 2`. The chunk itself is tolerated absent (`0x141dd6b7f je 0x141dd7c27`, success)
— a document with no `Terrain` node at all reads as an empty island, not as an error.

## 2. Header numeric defaults — `ReadRd3dHeader 0x141c72510`

All defaults are the `r9d`/`xmm3` loaded immediately before the call. `+0xNN` is relative to
`island+0xa4`.

| field | dst | default | proof (address + instruction) |
|---|---|---:|---|
| `GridWidth` | `+0x00` | 0 | `0x141c7253a xor r9d,r9d` → `0x141c7254a call 0x1400997c0` |
| `GridHeight` | `+0x04` | 0 | `0x141c72553 xor r9d,r9d` → `0x141c72560 call` |
| `NodeSize` | `+0x08` | 0 | `0x141c72569 xor r9d,r9d` → `0x141c72576 call` |
| `UnitScale` | `+0x0c` | **0.0f** | `0x141c72589 xorps xmm3,xmm3` → `0x141c72599 call 0x140099ae0` |
| `MaterialMapWidth` | `+0x10` | 0 | `0x141c72aa7 xor r9d,r9d` → `0x141c72ab4 call` |
| `MaterialMapHeight` | `+0x14` | 0 | `0x141c72abd xor r9d,r9d` → `0x141c72aca call` |
| `MaterialIDBlockSize` | `+0x18` | **4** | `0x141c72ad3 mov r9d,4` → `0x141c72ae3 call` |
| `TintMapWidth` | `+0x1c` | 0 | `0x141c72aec xor r9d,r9d` → `0x141c72af9 call` |
| `TintMapHeight` | `+0x20` | 0 | `0x141c72b02 xor r9d,r9d` → `0x141c72b0f call` |
| `GritMapWidth` | `+0x24` | 0 | `0x141c72b18 xor r9d,r9d` → `0x141c72b25 call` |
| `GritMapHeight` | `+0x28` | 0 | `0x141c72b2e xor r9d,r9d` → `0x141c72b3b call` |
| `PageSize` | `+0x2c` | 0 | `0x141c72b44 xor r9d,r9d` → `0x141c72b51 call` |
| `MinMeshLevel` | `+0x34` | 0 | `0x141c72b5a xor r9d,r9d` → `0x141c72b67 call` |
| `MaxMeshLevel` | `+0x38` | **8** | `0x141c72b70 mov r9d,8` → `0x141c72b80 call` |
| `TintPageSize` | `+0x30` | 0 | `0x141c72b89 xor r9d,r9d` → `0x141c72b96 call` |
| `NodesPerMeshCluster` | `+0x3c` | 0 | `0x141c72b9f xor r9d,r9d` → `0x141c72bac call` |
| `UsingSplitImageHeightMaps` | `+0x40` | false | `0x141c72bb5 xor r9d,r9d` → `0x141c72bc2 call 0x140099a40` |
| `HeightPageBorderTexels` | `+0x44` | 0 | `0x141c72bcb xor r9d,r9d` → `0x141c72bd8 call` |
| `Flags` | `+0x4c` | 0 | `0x141c72be1 xor r9d,r9d` → `0x141c72bee call` |

`+0x48` is still never read (UNKNOWN).

### 2.1 Which of these defaults are survivable, and where each is consumed

A default is only safe if the consumer tolerates it. The consumers:

| field | consumer | absent (default) behaviour |
|---|---|---|
| `MaterialIDBlockSize` | `0x141dd7854 div dword ptr [rdi + 0xbc]` (0xbc = `+0x18`), inside `0x141dd784a`–`0x141dd786c` | **4 is load-bearing**: the `MaterialIDs2`-size check divides `MaterialMapWidth` by it. With the old "default 0" this would be a divide-by-zero; 4 keeps it defined. |
| `MaxMeshLevel` | `0x141de2253 mov eax, dword ptr [rbx + 0xdc]` (0xdc = `+0x38`) | quadtree ceiling 8; survivable, only changes how deep the tree may descend |
| `MinMeshLevel` | `0x141de224d mov ecx, dword ptr [rbx + 0xd8]` (0xd8 = `+0x34`) | LOD floor 0; survivable, but the floor drops below the finest level that ships meshes (level 0/1 arrays are empty placeholders on the measured islands, AGENTS.md) |
| `NodesPerMeshCluster` | `0x141de2de1 mov ecx, dword ptr [r10 + 0xe0]` then `0x141de2e00 div ecx` and `0x141de2e13 div ecx` (0xe0 = `+0x3c`); same at `0x141de2f51`/`0x141de2f71` | **0 is not survivable**: integer divide by zero (`#DE`) in the chunk-tree walk. The default 0 is a slot filler, not a usable value. A viewer must treat an absent `NodesPerMeshCluster` as an error (`NOT FOUND`), never as 0. |
| `HeightPageBorderTexels` | `0x141dda521 mov eax, dword ptr [r14 + 0xe8]` (0xe8 = `+0x44`) → 5th arg of `0x141dd4610`; callee `0x141dd46a1 mov eax, [rsp + 0xc0]`, `0x141dd46a8 add eax, eax`, `0x141dd46aa sub edi, eax`, `0x141dd46ac sub r14d, eax` | 0 → stored page = `PageSize`, not `PageSize + 2·8`. No error; `0x141dd46b4 test al, 3` still passes for 512. The `.ctt` on disk would disagree with the computed page size, so a viewer that substitutes 0 for an absent field renders a page of the wrong size — it must print the substitution. |
| `TintPageSize` | `TerrainHeader.TintPageWorld` (`PageSize · 2^level · UnitScale`); exe consumer not traced | 0 → zero tint-page span |
| `UnitScale` | `0x141dd79e5 movss xmm1,[rdi + 0xb0]`, `0x141dd79f6 cvtsi2ss`, `0x141dd79fb mulss`, `0x141dd7a04 lea r15d,[rax*2+1]`; also `0x141dda52b movss xmm3,[r14 + 0xb0]` | 0.0 → every world extent `= 1` (0·anything·2+1). No guard was found: a scan of every instruction with displacement `+0xb0` in `0x141dc0000–0x141e40000` (155 hits, of which 20 are `movss` loads/stores) contains no `comiss`/`ucomiss` against the field. Degenerate, not fatal. |
| `UsingSplitImageHeightMaps` | `0x141de223e cmp byte ptr [rbx + 0xe4], 0` (0xe4 = `+0x40`) | false → the forced-LOD path is not taken |
| `Flags` | **not traced** | 0; no consumer found (open, §10) |

`MaxMeshLevel = 8` and `MaterialIDBlockSize = 4` are the two silent ones the earlier docs flagged;
this table adds that `NodesPerMeshCluster = 0` is *fatal*, and that `UnitScale = 0` is silent but
degenerate.

## 3. `Terrain/CoarseHeightMap` — absent is regenerated, not rejected

Read site `0x141dd78b5 call 0x141e13680` into `+0x270` (struct: width `+0x270`, height `+0x274`,
count `+0x278`, data `+0x280`).

```
0x141dd78f4  cmp dword ptr [rdi + 0x278], 0     ; count == 0 (absent)
0x141dd78fb  jne 0x141dd7c00                    ; present -> done
0x141dd79e5  movss xmm1, dword ptr [rdi + 0xb0] ; UnitScale
0x141dd79ed  mov eax, dword ptr [rdi + 0xa4]    ; GridWidth
0x141dd79f6  cvtsi2ss xmm0, rax
0x141dd79fb  mulss xmm0, xmm1
0x141dd79ff  cvttss2si rax, xmm0                ; trunc, not round
0x141dd7a04  lea r15d, [rax*2 + 1]              ; expected width  = 2·trunc(GridWidth·UnitScale)+1
0x141dd7a0c..0x141dd7a23  same for height
0x141dd7ba0..0x141dd7bf6  fill loop: 0x141dd8a00(island, x, z) -> 0x141dd7bc6 mulss xmm0, 256.0
0x141dd7bcb  cvttss2si edx, xmm0
0x141dd7be5  mov word ptr [rax + rcx*2], dx     ; +0x280
```

So an absent (or empty) `CoarseHeightMap` is **synthesized from the fine LOD heights**: `0x141dd8a00`
samples the level data at ±1 texel (`0x141dd8a6d`, `0x141dd8ac5`, `0x141dd8b11` all `call 0x141dd7df0`)
and the result is stored as `trunc(world · 256)`. `0x14550de70` holds `256.0` (`f32`, verified by
`exe_bytes.py --f32`).

If the map is present but the wrong size, `0x141dd7a2b cmp r15d,[rdi+0x270]` / `0x141dd7a32 jne 0x141dd7a41`
resizes it to the computed extent and copies `min(old, new)` per axis (`0x141dd7a7a`–`0x141dd7afb`) — a
silent pad/truncate, no rejection.

Data: `Terrain/CoarseHeightMap` is present on 301/301 islands (`SequenceCore --island-audit` prints
`coarseWidth`/`coarseHeight` for every row; the sizes are `2·worldSize+1`).

### 3.1 `MinY` / `MaxY` — `-999` is a sentinel, not a height

Per-node record reader `FUN_141dde390` (called for every node of every level):

```
0x141ddeb25  mov r12d, 0xfffffc19          ; -999
0x141ddeb2b  mov r9d, r12d
0x141ddeb2e  lea r8, [r14 + 0x28]
0x141ddeb32  lea rdx, "MinY"               ; 0x145201db0
0x141ddeb3c  call 0x140099860              ; int16 read, default -999
0x141ddeb41  mov r9d, r12d
0x141ddeb44  lea r8, [r14 + 0x2a]
0x141ddeb48  lea rdx, "MaxY"               ; 0x145201da8
0x141ddeb52  call 0x140099860
...
0x141ddec16  cmp word ptr [r14 + 0x28], r12w ; MinY still -999?
0x141ddec1b  jne 0x141ddeca8                 ; no -> keep the stored values
0x141ddec4e  lea r9, [rbp - 0x69]           ; zero default
0x141ddec56  lea rdx, "BoxMin"              ; 0x1451eca04
0x141ddec60  call 0x14009a690
0x141ddec7c  lea rdx, "BoxMax"
0x141ddec86  call 0x14009a690
0x141ddec8b  cvttss2si eax, dword ptr [rbp - 0x55]   ; MinY = trunc(BoxMin.y)
0x141ddec90  mov word ptr [r14 + 0x28], ax
0x141ddec9a  call 0x14499c1dc               ; ceilf
0x141ddec9f  cvttss2si eax, xmm0
0x141ddeca3  mov word ptr [r14 + 0x2a], ax            ; MaxY = ceilf(BoxMax.y)
```

So `-999` is the "this node did not store bounds" marker, and the engine replaces both values from
`BoxMin`/`BoxMax` in the **read arm only** (`0x141ddec0b cmp byte ptr [r13 + 0x40], 0 / je` skips the
whole block when writing). `BoxMin`/`BoxMax` themselves default to zero (`0x141ddec30`/`0x141ddec38`
zero the 12-byte default vector), so a node with neither bounds nor a box gets `MinY = MaxY = 0`, not
`-999`.

A reader that surfaces the raw `MinYArray`/`MaxYArray` values must therefore never report `-999` as a
height: either apply the same `trunc(BoxMin.y)` / `ceilf(BoxMax.y)` substitution, or print
`RenderOmission`. This matches the viewer's documented rule
(`TerrainHeader.cs:24-26`, `MinY = trunc` / `MaxY = ceilf`, matched on 372,736 nodes of 5 islands).

## 4. `TintsMap` / `GritMap2` / `SlushMap` — element widths are code, fallbacks are code

### 4.1 The element strides are engine constants (4 / 8 / 4 words)

The block-map readers fix the element width, and the count is then overwritten with `width·height`:

| map | element | stride proof | count proof |
|---|---:|---|---|
| `TintsMap` (`+0x1f8`) | 8 B (4 words) | `0x141e277d1 and r8d, 0xfffffff8` (write size truncated to 8-byte elements); consumer indexes `0x141dd724d mov rdx, qword ptr [rax + rcx*8]` | `0x141e277f1 mov eax,[rbx]` / `0x141e277f3 imul eax,[rdi]` / `0x141e277f6 mov [rbx+8],eax` |
| `SlushMap` (`+0x248`) | 8 B (4 words) | same helper `0x141e27330` (called through `0x141e0e820` → `0x14f9a0f50`), same `and r8d,0xfffffff8`; consumer `0x141dd7647 mov rdx, qword ptr [rax + rcx*8]` | same |
| `GritMap2` (`+0x220`) | 16 B (8 words) | `0x141e27b45 shr rdx, 4` after `0x141e27b30 mov eax,[rax]` / `0x141e27b32 test al,0xf` (size must be a multiple of 16); `0x141e27f80 and r8d, 0xfffffff0`; consumer `0x141dd745f add rcx,rcx` + `0x141dd7469 movups xmm0,[rax+rcx*8]` = 16 B | `0x141e27f9a..0x141e27fa7` `imul eax,[rcx]` → `mov [rcx+8],eax` |

So **8 / 4 / 4 words per block are not data measurements that happen to match**: they are the
reader's element strides. `GritMap2` additionally *requires* a payload whose byte length is a multiple
of 16 (`0x141e27b32 test al,0xf`, non-multiple → `0x141e27b36` restores an empty vector).

The counts quoted in the viewer's ledger (`GameProfiles.cs:23`, `Rd3dBlockMapFormat("GritMap2", 8)`,
`("SlushMap", 4)`, `("TintsMap", 4)`) are therefore correct, but their source is these instructions,
not a measurement of one island.

### 4.2 Absent → a code fallback (read arm only)

`0x141dd7106 cmp byte ptr [rsi + 0x40], 0` / `0x141dd710a je 0x141dd7591` gates the whole block to the
read direction.

- **`TintsMap` absent** (`count` at `+0x200` is 0, `0x141dd7110 cmp dword ptr [rdi + 0x200], 0`): the
  engine reads `Tints` (`0x141dd713d call 0x140245120`, name `0x1452013ec`) and builds the map from it.
  The expected entry count is `(TintMapWidth >> 2) · (TintMapHeight >> 2)`
  (`0x141dd7187 mov ebx,[rdi+0xc0]` / `0x141dd718d shr ebx,2`; `0x141dd7190`/`0x141dd7197` for the
  height; `0x141dd71a2 imul ecx, ebx`), which is the *second* independent statement of "4 words per
  block" — the tint palette grid is one entry per 4×4 blocks. A count mismatch is repaired by a
  resize/remap loop (`0x141dd71b5 cmp rax, rcx` / `jne 0x141dd7351`, rebuild at `0x141dd71cd`–`0x141dd72fe`).
- **`GritMap2` absent** (`0x141dd7387 cmp dword ptr [rdi + 0x228], 0` / `jne 0x141dd7591`): the engine
  reads `GritMap` (`0x141dd73ba call 0x141e0e820`, name `0x145201460`) and widens each element to the
  16-byte layout, second qword zeroed (`0x141dd7550 mov qword ptr [r8 + rdx + 8], r13` with `r13 = 0`).
- **`SlushMap` absent** (`0x141dd7591 cmp dword ptr [rdi + 0x250], 0`): the engine creates an **all-zero**
  map at `GritMap2`'s dimensions (`0x141dd759e mov ebx,[r15+4]`, `0x141dd75a5 movsxd r13,[r15]`, zero
  fill `0x141dd7710 mov qword ptr [rdx + rax], r13`, then count = width·height at `0x141dd767f`–`0x141dd768c`).

If both a map and its fallback are absent the map stays empty (`count = 0`), which is a legal state —
the viewer's `TerrainGritMap` already reports "did not decode" and omits the grit layer.

### 4.3 A short payload is not detected

The read arm sets `count = width·height` unconditionally after reading whatever the payload held
(`0x141e277f6` / `0x141e27fa7`), and neither helper compares the vector length with the header count.
A payload with fewer elements than `width·height` therefore leaves a map whose declared count exceeds
its data. What the engine then reads is out of the reader's control; this is recorded as an
observation, not as a proven crash (open, §10). A viewer must validate `payload / stride == w·h` and
print `RenderOmission` when it does not, rather than trusting either number.

## 5. `MaterialSetFileName` — the default is a UTF-16 literal in the code

```
0x141dd6ffb  lea rdx, [rip + 0x341e70e]     ; -> 0x1451f5710
0x141dd7002  lea rcx, [rbp - 0x71]
0x141dd7006  call 0x140051850               ; std::wstring from a NUL-terminated wchar_t*
0x141dd700c  lea r8, [rdi + 0x2b8]          ; destination
0x141dd7013  mov r9, rax                    ; the default string object
0x141dd7016  lea rdx, [rip + 0x342a3bb]     ; -> "MaterialSetFileName"
0x141dd7020  call 0x14009da60               ; string field read, fallback = r9
```

`0x1451f5710` holds UTF-16LE `data/config/engine/material_sets/terra_01.xml` (verified byte-for-byte:
`64 00 61 00 74 00 61 00 2f 00 ...`, 45 characters + NUL). `0x140051850` is the
`std::wstring(const wchar_t*)` constructor it is handed to (it scans `cmp word ptr [rdx + r8*2], si`
for the terminator at `0x1400518a3`).

The writer omits the field when it equals that default (`0x14009db44` → `0x140054040` UTF-16 compare →
`0x14009db51 je 0x14009db72`), which is exactly why the field is missing on 98 islands: those islands
use `terra_01.xml`.

Data: 203/301 islands declare `Terrain/MaterialSetFileName`; 98 do not
(`SequenceCore --island-audit` CSV column `materialSetFileName` = `present`/`absent`, and
`missingFields = Terrain/MaterialSetFileName` on the same 98). The 98 are exactly 94 `moderate_*`,
2 `campaign_moderate_*` and 2 `community_*` islands (grouped from the audit CSV; same split as
`AUDIT-MATERIALS.md:228`) — the families whose material set is `terra_01.xml`.
`AUDIT-MATERIALS.md:121` and `ISLAND-DATA-AUDIT.md:21` report the same 203/98 split from a separate
decode.

So the default is a **code default**, and the viewer's profile value is the right thing to use — but it
must be labelled "engine default (0x1451f5710)", not "island data".

## 6. `UnitScale` — 0.03125 is data, 0.0 is the code default

`0x141c72589 xorps xmm3,xmm3` is the default handed to the float reader; see §2. If the field were
absent, every extent derived from it collapses (`0x141dd7a04 lea r15d,[rax*2+1]` with `rax = 0`).

Data: `Terrain/UnitScale` is present on 301/301 islands and is `0.03125` on all 301
(`SequenceCore --island-audit` column `unitScale`, 301 rows, one distinct value `0.0313` at the CSV's
4-decimal formatting; the decoded document of `moderate_3rdparty06_01` prints `0.03125`). Because the
float reader has no omit arm (`0x140099c10`–`0x140099c17`), a float field is *always* written even when
it equals its default — so `UnitScale` presence on 301/301 is expected and does not by itself prove the
value differs from 0.

`0.03125` is therefore **data-only**: never type it into the viewer as a fallback. If the field is
absent the viewer prints `NOT FOUND` and does not render (or renders nothing), because the naive
substitute (0) is degenerate.

## 7. Registration and prop-instance defaults

### 7.1 `.a7tinfo` template element (`MapTemplate/TemplateElement/Element`)

```
0x141177cf7  xor r9d, r9d
0x141177cfa  lea rdx, "Locked"            ; 0x14506b5f0
0x141177d04  call 0x140099a40             ; 1-byte read (type tag 1), default false
...
0x141177d4d  mov r9b, 4
0x141177d53  lea rdx, "Rotation90"        ; 0x145151158
0x141177d5d  call 0x1400999a0             ; 1-byte read (type tag 1), default 4
```

`Locked` = false, `Rotation90` = **4**. Both are **1-byte** fields: the reader compares the type tag
with 1 (`0x140099a01 cmp dword ptr [rax], 1` / `0x140099aa1 cmp dword ptr [rax], 1`) and stores one
byte (`0x140099a0a mov byte ptr [rdi], al`). This corrects `READER-ISLAND-XPATHS.md:95`, which calls
`Rotation90` an int32 — its XML representation is an integer, its stored width is one byte.

These are the *template* element's fields, not a prop instance's — the island's `PropGrid` instance
record has no `Locked` and no `Rotation90` (§7.2).

`Rotation90` = 4 is outside the 0..3 range the shipped documents use (0..3 = quarter turns;
`SESSION-AUDIT-maps.md:154`), so 4 reads as "not specified" rather than a rotation. How the consumer
treats 4 is **not established** (open, §10). A viewer must not fold 4 into a rotation
(e.g. `4 & 3 = 0`) without proof.

### 7.2 `PropGrid/Instances/None` record — `0x141f366e0`, 0x40 bytes

```
0x141f366e0  ; element reader
0x141f366f0  lea rdx, "Index"                       ; 0x14510382c
0x141f366f7  mov r9d, 0xffffffff                    ; Index default -1
0x141f36700  call 0x1400997c0
0x141f36709..0x141f36729  "Position" -> default = 12 zeroed bytes at [rsp+0x20]
0x141f36735  call 0x140df5ac0                        ; "Rotation", quaternion
0x141f36745..0x141f36765  "Scale" -> default = 12 zeroed bytes
0x141f36771  call 0x140df5bf0                        ; "Color", rgba
0x141f3677a  xor r9d, r9d
0x141f3677d  lea rdx, "AdaptTerrainHeight"           ; 0x1451ea018
0x141f36791  jmp 0x140099a40                         ; bool, default false
```

The two helpers build their own defaults:

- `Rotation` (`0x140df5ac0`): absent → `0x140df5b34 xor eax,eax` / `0x140df5b36 mov [rdi],rax` /
  `0x140df5b3c mov dword ptr [rdi+0xc], 0x3f800000` = quaternion **(0,0,0,1)**, identity.
- `Color` (`0x140df5bf0`): absent → `0x140df5c6f`–`0x140df5c83` writes `0x3f800000` four times = **(1,1,1,1)**.

Defaults: `Index` = **-1**, `Position` = (0,0,0), `Rotation` = identity, `Scale` = (0,0,0),
`Color` = white, `AdaptTerrainHeight` = **false**. `Position`/`Scale` are omitted when they equal
(0,0,0) (`0x14009adee`–`0x14009ae17` compares all three components), `Rotation` and `Color` are always
written (`0x140df5b53` / `0x140df5c9a` jump straight to the writer).

`Scale` = (0,0,0) is a destructive default, but it cannot occur on a well-formed document: a zero scale
would be omitted, and every instance on every island that has a `PropGrid` carries a `Scale`
(`ISLAND-DATA-AUDIT.md:345`: 287/301 islands, 2,181,668 values, shipped values ≈0.83..1.1, not 0).
A viewer must print the substitution, never silently use 1.

There is **no `Flags` field on a prop instance**. `Terrain/Flags` (§2, `+0x4c`, default 0) is a
different field on the terrain header, and its consumer was not found (open, §10).

## 8. Population scan

Reader audit, whole population:

`SequenceCore --island-audit "<game>" <csv>` → `islands 301  audited 301  with findings 1  failed 0`
(the one finding is the `data/sessions/_benchmark/...` fixture, whose `Terrain/MinMeshLevel` and
`Terrain/Levels/None/HasMeshArray` are absent — allowed, reported, not hidden).

| field | value / presence | population | source |
|---|---|---|---|
| `Terrain/Version` | 2 | 301/301 | audit loads all 301, and Version ≠ 2 aborts (§1) |
| `Terrain/UnitScale` | 0.03125 | 301/301 | audit CSV `unitScale`, one distinct value |
| `Terrain/MinMeshLevel` | 2 | 300/301 (+1 absent: benchmark fixture) | audit CSV `minMeshLevel`, `missingFields` |
| `Terrain/MaxMeshLevel` | absent (⇒ code default 8) | see presence scan below | `--doc-tree` listings (no field) + writer omit rule (§0) |
| `Terrain/NodesPerMeshCluster` | 32 | 301/301 | audit CSV `nodesPerMeshCluster` |
| `Terrain/TintPageSize` | 512 | 301/301 | audit CSV `tintPageSize` |
| `Terrain/HeightPageBorderTexels` | 8 | 301/301 | audit CSV `heightPageBorderTexels` |
| `Terrain/MaterialSetFileName` | present | 203/301 (98 absent ⇒ `terra_01.xml`) | audit CSV `materialSetFileName`, `missingFields` |
| `Terrain/CoarseHeightMap` | present, `2·world+1` per edge | 301/301 | audit CSV `coarseWidth`/`coarseHeight` (read from the field; a 0 would raise a finding, `IslandGeometryAudit.cs:317,321`, and none was raised) |
| `Terrain/TintsMap`, `GritMap2`, `SlushMap` | present | 100/100 in the name scan (not an audit-CSV field) | decoded `rd3d.data` |
| prop `AdaptTerrainHeight` | present = true | 258/301 islands, 384,173 records | `ISLAND-DATA-AUDIT.md:340` |
| `.a7tinfo` `Rotation90` | 0..3 | 4/71 templates, 27 values | `SESSION-AUDIT-maps.md:154` |

Direct field-name scan: `RdaConsole filedb` decodes each island's `rd3d.data` to XML and the XML is
searched for a field element at header indentation (`    <FieldName>`). This is the **independent**
check for the fields the audit CSV does not carry. State of the scan when this file was written —
**n = 100 islands** (of 301; the run was stopped at 100 and is reported at its measured extent, not as
a full pass):

| field | present | note |
|---|---:|---|
| `MaxMeshLevel` | **0/100** | absent on every decoded island — matches §0 (omitted when 8) and the 117→1800 port audit, `18-PORT-RULES.md:340` ("lost on all 301") |
| `MinMeshLevel` | 100/100 | the one 301-island absence is the benchmark fixture (audit CSV) |
| `TintsMap`, `GritMap2`, `SlushMap` | 100/100 each | |
| `CoarseHeightMap` | 100/100 | |
| `HeightPageBorderTexels`, `NodesPerMeshCluster`, `TintPageSize`, `UsingSplitImageHeightMaps` | 100/100 each | |
| `MaterialSetFileName` | 83/100 | this prefix is the `dlc01`–`dlc03` slice of the alphabetical list, which is material-set heavy; the 98/301 figure comes from the audit CSV |

`Flags` and `Version` are excluded from this scan because the same element names also occur nested
under `Levels/None`, so a name match would be a false positive. `Version` is covered by the
301/301-load argument (§1); `Flags` presence is not measured across the population.

An island that *did* carry `MaxMeshLevel` would appear as present (the writer only omits it when the
value equals 8), so 0/100 is a real absence, not a decoder limit.

## 9. What the viewer must print

- A default in use is **not** an island value. Print `RenderOmission` with the field and the address,
  e.g. `RenderOmission terrain header MaxMeshLevel: absent, engine default 8 (0x141c72b70)`.
- `Terrain/Version` absent or ≠ 2: `NOT FOUND`, refuse the island (§1). Do not default it to 2.
- `NodesPerMeshCluster` absent: `NOT FOUND`, refuse the island — the engine's own default 0 divides by
  zero (§2.1).
- `UnitScale` absent or 0: `NOT FOUND`; do not render a 1-texel island (§6).
- `CoarseHeightMap` absent: either regenerate with the engine's rule (§3, `trunc(world·256)`, extent
  `2·trunc(Grid·UnitScale)+1`) and say so, or omit the height field; never leave a 1×1 map.
- A map that is empty after the fallbacks (§4.2): `RenderOmission` for that layer, not an all-zero
  texture.
- `MinY`/`MaxY` = -999: apply the `BoxMin`/`BoxMax` substitution (§3.1) or print the omission; never
  treat -999 as a world height.
- `MaterialSetFileName` absent: use the code default, labelled `engine default (0x1451f5710)`, not
  "island data" and not the profile's own string without the label.
- Prop `Scale` absent: print; do not silently use 1 (a default of 0 is what the engine would use).
- `Rotation90` = 4: print `engine default 4 (0x141177d4d)`; do not treat it as a rotation without proof
  (§7.1).

Viewer status 2026-11-08: `Terrain/Version` and the `-999` marker are applied in `TerrainHeader` and
`TerrainBuilder.Header` (a marked level uses the binned-vertex path and its `RenderOmission`). The other rows of
this list were not re-audited.

## 10. Open

1. **`Terrain/Flags` (`+0x4c`) consumer** — the read is proven (`0x141c72bee`, default 0); no consumer
   was found in the terrain reader/level/page path. Meaning of its bits: UNKNOWN.
2. **`Rotation90` = 4 semantics** — 4 is the default and lies outside the 0..3 data range; whether the
   consumer masks it, treats it as "no rotation", or rejects it is not established.
3. **`MaxMeshLevel` "absent on all 301"** — the strongest form rests on the port audit
   (`18-PORT-RULES.md:340`) plus the writer's omit-equal-to-default rule, not on a completed 301-island
   name scan; the scan in §8 is the direct check and is reported at its measured extent.
4. **Short block-map payloads** (§4.3) — the count is forced to `width·height` with no length check;
   the resulting read behaviour is not proven.
5. **`UnitScale = 0` guard** — none found among the instructions with displacement `+0xb0` in the terrain
   code range `0x141dc0000–0x141e40000` (§2.1); a guard elsewhere in the engine is not excluded.
6. **`MinY`/`MaxY` sentinel on disk** — no scan was run for a stored `-999` in any shipped
   `MinYArray`/`MaxYArray`; the substitution path exists in the engine regardless.

## 11. Reproduce

```powershell
$exe = "C:\Program Files (x86)\Steam\steamapps\common\Anno 1800\Bin\Win64\Anno1800.exe"
python tools\annore\re\exe_bytes.py $exe 0x141c72ad3 0x141c72b70 0x141c72b5a 0x141c72b9f `
    0x141c72bcb 0x141c72589 --disasm 3
python tools\annore\re\exe_bytes.py $exe 0x1451f5710 --ascii        # prints 'd' (UTF-16LE); use a hex dump
python tools\annore\re\exe_bytes.py $exe 0x14550de70 --f32          # 256.0
& ".\src\IslandEditor.Sequence\bin\Debug\net10.0\SequenceCore.exe" --island-audit `
    "C:\Program Files (x86)\Steam\steamapps\common\Anno 1800" "$env:TEMP\island-audit.csv"
& ".\tools\RdaConsole\bin\Debug\net10.0\RdaConsole.exe" filedb `
    "C:\Program Files (x86)\Steam\steamapps\common\Anno 1800" `
    "data/dlc01/sessions/islands/pool/moderate_3rdparty06_01/moderate_3rdparty06_01.a7m" "$env:TEMP\xml"
```

The §8 field-presence scan is the same `filedb` call in a loop over
`RdaConsole find "<game>" "*.a7m"`, reading `rd3d.data.xml` and testing for a header-indented
`    <FieldName>` element, one row per island appended to a CSV. It has no effect on the install
(reads only).
