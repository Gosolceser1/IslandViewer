# The terrain node tree — `0x141de0c00`, `0x141de37e0`, `0x141dde390`, and the uint16 → world chain

Game: 1800        Topic: readers
Status: current
Last verified: 2026-11-07 (mtime)
Supersedes: -        Superseded by: -

Scope: the document that carries `LevelSizeX` / `LevelSizeZ` / `NodeSizeWS` / `MinYArray` /
`MaxYArray` / `HasMeshArray` / `Nodes`, the in-memory 0x30-byte node, the node→world placement, and
a binary-level check of the shader-derived `.tmc` vertex transform.

Method: corpus first (`%TEMP%\opencode\annore\corpus\renderer.c`), then a private PyGhidra copy
(`--project ghproj_nt`, a byte copy of `ghproj_anim`, imagebase `0x140000000`, 272,536 functions,
`ghidra.ps1 info` confirmed), then instruction-level `disasm` for every expression quoted below.
Shipped-data cross-check: `C:\Users\vadim\AppData\Local\Temp\opencode\isles_decoded\benchmark_island\rd3d.xml`
(1 of 301 decoded islands examined) — labelled **MEASURED-DATA**.

Every claim is **PROVEN `<address> <instruction>`**, **MEASURED-DATA**, **INFERRED**, or **UNKNOWN**.

---

## 0. Direction verification (read this before the field tables)

`ghidra.ps1 role` is the keyword layer and returns `WRITER` for `0x141dd6890` purely because its
symbol is `rd3d__CTerrainIsland__SerializeBinary`; for the other five functions it returns
`UNKNOWN - no read or write API name found`. Neither answer is evidence. The evidence is the
predicate branch with opposite effects on two arms, and all three functions have one.

The shared predicate is the **byte at `doc+0x40`** of the FileDB document/archive object, and its
meaning is proven by the primitive it selects, in the int accessor `0x1400997c0`:

```
1400997dd  CMP byte ptr [RCX + 0x40],0x0      ; RCX = doc
1400997e1  JZ  0x14009982c                    ; doc+0x40 == 0  -> STORE path
1400997e3  ..  (look the name up, get the block)
140099825  MOV EDI,dword ptr [RAX + 0x8]      ; read value out of the document block
140099828  MOV dword ptr [RSI],EDI            ; write it into *target   <-- LOAD
14009982c  CMP R9D,dword ptr [R8]             ; else: compare default
14009983a  CALL 0x140098e50                   ; store *target into the document  <-- STORE
```

so **`doc+0x40 == 0` = serialise (store), `doc+0x40 != 0` = parse (load)**. Every accessor in this
family branches the same way (`0x140099860` int16, `0x140099a40` bool, `0x140099720` int32,
`0x1402b66a0` bit array).

| function | verdict | predicate (branch) | write arm | read arm |
|---|---|---|---|---|
| `0x141dd6890` `CTerrainIsland::SerializeBinary` | **DIRECTION-POLYMORPHIC** | `doc+0x40`, 14 tests, first at `141dd6bb9 CMP byte ptr [RSI+0x40],0x0` | `141dd7085 CMP … / 141dd7089 JZ 0x141dd70bf` → `141dd70bf CALL 0x140098f20` (`FileDb_WriteTag`), `141dd70d2 CALL 0x140098ec0` (`WriteEnd`), `141dd6f30 CALL 0x1400987a0` + `141dd6f6b CALL 0x140099560` (4-byte value + element count), `141dd717f CALL 0x140098810` (write array) | fall-through `141dd708b CALL 0x140099350` (select chunk), `141dd713d CALL 0x140245120` ("Tints" → `&vector`), `141dd737d` builds the node tree |
| `0x141de0c00` level record | **DIRECTION-POLYMORPHIC** | `doc+0x40`, `141de0ed6 CMP … / JZ 0x141de13f9`, `141de1432 JNZ 0x141de17af`, `141de17ec JZ 0x141de1922` | `141de13b1 CALL 0x1400987a0`, `141de13f1 CALL 0x140099560`; **array ← node** (`renderer.c:309679-309700`: `*(u16*)(array + w*z+x*2) = *(u16*)(node+0x28)`) | `141de17af`… `141de17bd CALL 0x141e0f080` ("MinYArray"), `141de17e3 CALL 0x1402b66a0` ("HasMeshArray"); **node ← array** (`renderer.c:309618-309640`) |
| `0x141dde390` per-node record | **DIRECTION-POLYMORPHIC, delegated** | `doc+0x40` inside each accessor (`0x1400997dd`), plus `141ddeb6d / 141ddebae / 141ddec0b CMP byte ptr [R13+0x40],0x0 / JZ 0x141ddeca8` | the accessors' `==0` arms (e.g. `14009983a CALL 0x140098e50`) | the accessors' `!=0` arms; the function's own body only exists on the read side: `141ddeb78 AND dword ptr [R14+0x2c],0xf8000000` … `141ddebaa OR dword ptr [R14+0x2c],ECX` |

Consequences, stated once:

* **The field tables below describe the direction named in each section.** §4 (level document) is
  derived from the *write* arm of `0x141de0c00` (it is the arm that names every attribute) and
  cross-checked against the *read* arm, which copies in the opposite direction.
* `0x141dd6890` is **not** a pure reader. It builds the in-memory node tree only on the parse arm
  (`141dd737d`, see §2) and serialises from it on the other.
* Which arm a given call runs is decided by whoever constructed the document object with
  `doc+0x40` set. **The setter of `doc+0x40` was not traced — UNKNOWN.** What is proven is that the
  value, not the call site, selects the direction.

---

## 1. The four objects

```
CTerrainIsland  (+0xa4 settings block, +0x44 island→world matrix, +0xb0 UnitScale)
 └─ node tree, embedded at +0xf8
      +0x00  CTerrainIsland*          (self back-pointer)
      +0x08  int32  NodeSizeWS(L0)    "NodeSizeWS" (manager copy)
      +0x10  level*  levels.begin     vector<level>, stride 0x28
      +0x18  level*  levels.end
        └─ level  (0x28 bytes)
             +0x00  node*   nodes.begin    vector<node>, stride 0x30
             +0x08  node*   nodes.end
             +0x10  node*   nodes.capacity
             +0x18  int32  LevelSizeX   (= node columns)
             +0x1c  int32  LevelSizeZ   (= node rows)
             +0x20  int32  NodeSizeWS   (this level, world units)
               └─ node (0x30 bytes, §3)
```

Evidence:

* The tree is embedded at `island+0xf8` — **PROVEN** `0x141dd6890` parse arm
  (`renderer.c:302541-302546`): `*(longlong *)(param_1 + 0xf8) = param_1;` then
  `FUN_141de1aa0(param_1 + 0xf8, GridWidth, GridHeight, NodeSize, UnitScale)`, then
  `FUN_141de37e0(param_1 + 0xf8, param_2)`. The same offsets are read directly off the island by
  the picker: `141dd9c68 MOV R11,qword ptr [RCX + 0x108]` (levels.begin),
  `141dd9c72 MOV RDX,qword ptr [RCX + 0x110]` (levels.end), and
  `141dd7fd0` reads `[param_1+0x100]` as NodeSizeWS.
* Manager copy of `NodeSizeWS` at `tree+0x08` — **PROVEN** `141de3807 LEA R8,[RCX+0x8]`,
  `141de380e LEA RDX,[0x145201e60]` (`"NodeSizeWS"`), `141de3818 CALL 0x1400997c0` (int32 accessor).
* Level stride `0x28` — **PROVEN** `141dd9c79 MOV RAX,0x6666666666666667` / `141dd9c89 IMUL RDX`
  (divide by 0x28) and `141de1c15 MOV dword ptr [RSI+0x18],EBX` /
  `141de1c18 MOV dword ptr [RSI+0x1c],EBP` / `141de1c20 MOV dword ptr [RSI+0x20],EAX` in the
  builder `0x141de1aa0`.
* Node stride `0x30` — **PROVEN** `141dd9cdd LEA RBX,[RAX+RAX*0x2]` / `141dd9ce1 SHL RBX,0x4`
  (`index*3*16`) / `141dd9ce5 ADD RBX,qword ptr [R11+RCX*0x8]` (+ `level+0x00`).
* `NodeSizeWS(L0) = (int)((float)NodeSize * UnitScale)` — **PROVEN** `141de1ae4 CVTSI2SS XMM0,RSI`
  (`(float)NodeSize`), `141de1ae9 MULSS XMM0,dword ptr [RSP+0xb0]` (× `UnitScale`, the 5th argument),
  `141de1af2 CVTTSS2SI RSI,XMM0` (truncate). The builder then doubles it per level
  (`renderer.c:309879 uStack_68 = (uint)((int)uStack_68 * 2)`).
* **MEASURED-DATA** (`benchmark_island/rd3d.xml`): `GridWidth 10240`, `GridHeight 10240`,
  `NodeSize 32`, `UnitScale 0.03125`, `NodeSizeWS 1`, `NodesPerMeshCluster 32`, `PageSize 512`;
  the four level elements are `LevelSizeX/Z = 320/320, 160/160, 80/80, 40/40` with
  `NodeSizeWS = 1, 2, 4, 8`. That is `32 · 0.03125 = 1` and `×2` per level, exactly as the code says.

---

## 2. The 0x30-byte node

Direction: every offset below is written/read by the **parse** arm of `0x141de0c00` /
`0x141dde390` and by the runtime loader `0x141dd9c60`; `+0x10`, `+0x18`, `+0x20` are runtime-only
and never serialised.

| off | size | type | meaning | writer | reader | evidence |
|---:|---:|---|---|---|---|---|
| `+0x00` | 16 | — | **UNKNOWN / reserved.** Zeroed at construction; **no reader and no writer found** | `0x141de1aa0` zero-fill only (`141de1ca1..141de1cb4`: five `MOV qword ptr [R8+n],R15` + `MOV dword ptr [R8+0x28],R15D`) | none found | absence claim: the 12 functions that touch a node (`141dd9c60`, `141dd9e30`, `141ddda30`, `141dde390`, `141de0c00`, `141de1aa0`, `141de21d0`, `141de37e0`, `141de4da0`, `141de5840`, `141efed20`, `141dd7fd0`) were read in full; none indexes `+0x00..+0x0F` |
| `+0x10` | 8 | `CTerrainIsland*` | owner island (so a node can reach `UnitScale`, `NodeSize`, the island matrix) | `0x141de1aa0` (`renderer.c:309860`) and `0x141de37e0` (`renderer.c:311199`) | `141efee10 MOV R11,qword ptr [RBX+0x10]` then `141efee3f MOV EAX,dword ptr [R11+0xac]` | PROVEN |
| `+0x18` | 8 | cluster record* | the 0x60-byte mesh-cluster record installed for this node (`+0x00` back-pointer to the node, `+0x08` page, `+0x10` indices vector, `+0x28` vertices vector, `+0x40` float, `+0x48` vector) | `0x141ddda30` (`renderer.c:307208`: `*(longlong **)(lVar15 + 0x18) = plVar12;`) | `141dd9cef MOV RCX,qword ptr [RBX+0x18]`; `0x141de21d0`/`0x141de5840` gate on it being non-null | PROVEN |
| `+0x20` | 8 | resource object* | second per-node object; has an int at its `+0x2c` (pool id, `0x141de5840` `renderer.c:312262`) and a byte at `+0x48` | `0x141dd9e30` (cluster/page builder) | `141dd9de8 MOV RCX,qword ptr [RBX+0x20]` / `141dd9df1 CALL 0x141ddfdd0` | PROVEN that it exists and is used; its own layout is out of scope |
| `+0x28` | 2 | **int16** | `MinY` — node height minimum, **world units** | `141dd9df6 CVTTSS2SI EAX,dword ptr [RBP]` / `141dd9dfb MOV word ptr [RBX+0x28],AX` (from a float, truncated) and `0x141dde390` read arm (`"MinY"`, default `0xfffffc19`) | `0x141efed20`, `0x141de21d0`, `0x141de5840`, `0x141dd7fd0` — bounds only (§6) | PROVEN |
| `+0x2a` | 2 | **int16** | `MaxY` — node height maximum, world units | `141dd9e04 CALL 0x14499c1dc` (**`ceilf`**, not round) / `141dd9e12 MOV word ptr [RBX+0x2a],AX` | same as `MinY` | PROVEN |
| `+0x2c` | 4 | packed uint32 | `x` bits 0..10, `z` bits 11..21, `level` bits 22..25, `HasMesh` bit 26, bits 27..31 preserved | `141de1cfa AND R9D,0x7ff` … (`0x141de1aa0`), `141dd9d3a SHL EAX,0x1a` / `141dd9d45 XOR dword ptr [RBX+0x2c],EAX` (HasMesh), `141ddebaa OR dword ptr [R14+0x2c],ECX` (parse) | `141dde3ba`…`141dde3e8`, `141efee38`…`141efee7c`, `141de5a2c` | PROVEN |
| `+0x30` | — | end | | | | |

`+0x2c` bit fields — **PROVEN** at `0x141dde390`:

```
141dde3ba  MOV R8D,dword ptr [RCX + 0x2c]
141dde3c1  AND ESI,0x7ff            ; bits  0..10  -> element named "x"   (measured, see §4)
141dde3cd  SHR EAX,0xb
141dde3d0  AND EAX,0x7ff            ; bits 11..21  -> element named "z"   (0x145050a00 = "z")
141dde3db  SHR EAX,0x16
141dde3de  AND EAX,0xf              ; bits 22..25  -> element named "l"   (0x145201d34 = "l")
141dde3e4  SHR R8D,0x1a
141dde3e8  AND R8B,0x1              ; bit  26      -> element named "HasMesh" (0x145201da0)
141ddeb78  AND dword ptr [R14 + 0x2c],0xf8000000   ; bits 27..31 are NOT part of the record
```

The "empty" key written by the builder is `x = z = 0x7ff` (out of range), level 0, HasMesh 0 —
**PROVEN** `141de1cbc AND EAX,0xc03fffff` / `141de1cc1 OR EAX,0x3fffff`.

---

## 3. Node indexing (proven, not assumed)

`node = level->nodes.begin + (LevelSizeX * z + x) * 0x30`

```
141dd9cad  MOV EDX,dword ptr [R11 + RCX*0x8 + 0x18]   ; LevelSizeX   (RCX = level*5, *8 = 0x28)
141dd9cb2  CMP R10D,EDX                               ; x < LevelSizeX
141dd9cc2  CMP R8D,dword ptr [R11 + RCX*0x8 + 0x1c]   ; z < LevelSizeZ
141dd9cd2  MOV EAX,R8D
141dd9cd5  IMUL EAX,EDX                               ; z * LevelSizeX
141dd9cd8  ADD EAX,R10D                               ; + x
141dd9cdd  LEA RBX,[RAX + RAX*0x2]
141dd9ce1  SHL RBX,0x4                                ; * 0x30
141dd9ce5  ADD RBX,qword ptr [R11 + RCX*0x8]          ; + level->nodes.begin
```

`x` is the fast axis. `0x141de0c00` uses the same convention
(`renderer.c:309618 lVar21 = (longlong)(iVar4 * iVar25 + iVar23) * 0x30 + *param_1;`, `iVar23` = x).

---

## 4. The level document

Direction: attribute names are taken from the **write** arm of `0x141de0c00`
(`141de1981 LEA R8,[R14+0x18]` / `141de1988 LEA RDX,[0x145201df0]` / `141de1992 CALL 0x140099720` …)
and confirmed by the **read** arm at `141de17af`…`141de17e3`. The values agree with MEASURED-DATA.

```
Terrain/Levels/<name>            (one element per LOD level, unnamed children of "Levels")
  Nodes                          array; count from the FileDB block header
    <None>                       one record per node, unnamed element
      <x>int32</x>               node+0x2c bits 0..10   (name literal 0x1450509b8 = "x")
      <z>int32</z>               node+0x2c bits 11..21  (0x145050a00 = "z")
      <l>int32</l>               node+0x2c bits 22..25  (0x145201d34 = "l")
      <MinY>int16</MinY>         node+0x28, default -999 (0xfffffc19)
      <MaxY>int16</MaxY>         node+0x2a, default -999
      <HasMesh>bool</HasMesh>    node+0x2c bit 26       (omitted when false)
      <IndexCount>int32</IndexCount>    only read/written when HasMesh
      <VertexCount>int32</VertexCount>  only read/written when HasMesh
  LevelSizeX    int32  -> level+0x18
  LevelSizeZ    int32  -> level+0x1c
  NodeSizeWS    int32  -> level+0x20
  MinYArray     grid   -> level+0x00.. (temporary, see below)
  MaxYArray     grid
  HasMeshArray  bit grid
```

`x`/`z`/`l` are written only when non-zero, `HasMesh` only when true, `MinY`/`MaxY` always (with the
`-999` sentinel). The `x` element's name is a **1-byte literal**: the write arm copies
`DAT_1450509b8` into a 1-char string before hashing it (`renderer.c:307420-307430`), and
`0x1450509b8` hexdumps as `78 00` = `"x"` (its neighbour `0x1450509bc` is `79 00` = `"y"`).

### 4.0 `Nodes` vs the arrays — a version-gated choice (PROVEN branch, INFERRED intent)

In the **parse** arm the level reader only opens `"Nodes"` when the earlier 7-byte tag lookup did
*not* yield a non-zero 4-byte value (`renderer.c:309458-309469`):

```
if ((tag == 0xffffffff) || (block == 0) || (*block != 4) || (block[2] == 0)) {
    if (SelectChunk(doc, "Nodes")) {
        Q     = *(longlong *)(*(longlong *)(doc + 0x90) - 0x10);
        count = *(uint *)(Q + 0x28);              // element count of the current block
        FUN_141e05910(level, count);              // resize level->nodes
        for (i = 0; i < count; i++) FUN_141e1fc60(doc);   // one record per node
    }
}
```

So a level either carries its per-node records, or it carries the compact arrays (and then the node
vector is not resized from the file). **PROVEN**: the branch and the resize. **INFERRED**: that the
7-byte literal at `0x145050318` (`"Version"`) is the selector, i.e. that a non-zero `Version` means
"the arrays are authoritative". Only one of the two encodings is present in the shipped sample
(§4.3: the records, no arrays).

Attribute-name literals: `"LevelSizeX"` `0x145201df0`, `"LevelSizeZ"` `0x145201e70`,
`"NodeSizeWS"` `0x145201e60`, `"MinYArray"` `0x145201e20`, `"MaxYArray"` `0x145201e10`,
`"HasMeshArray"` `0x145201e00`, `"MinY"` `0x145201db0`, `"MaxY"` `0x145201da8`, `"HasMesh"`
`0x145201da0`, `"IndexCount"` `0x145201d90`, `"VertexCount"` `0x145201de0`, `"Nodes"` `0x1450cc440`,
`"Levels"` `0x1451f6bb4`, `"width"` `0x14509636c`, `"height"` `0x14512aaac`, `"map"` `0x145202ba4`
(all hexdumped; **PROVEN** by LEA at the sites quoted). The record element itself is **unnamed**
(`141e1fc6e LEA RDX,[0x14504cb43]`, a 0-length name).

### 4.1 `MinYArray` / `MaxYArray` — element type and stride

`{ int32 width; int32 height; uint16 data[width*height]; }` — the elements live in a child chunk
named `"map"`.

```
141e136ba  LEA RDX,[0x14509636c]   ; "width"
141e136c4  CALL 0x140099720        ; R8 = &obj[0]
141e136d7  LEA RDX,[0x14512aaac]   ; "height"
141e136e1  CALL 0x140099720        ; R8 = &obj[4]
141e136f7  LEA RDX,[0x145202ba4]   ; "map"
141e13701  CALL 0x140960fb0        ; (doc, "map", &obj[0x10])   -- parse arm
```

Element width **2 bytes** — **PROVEN** by the consumer `0x141de0c00`
(`renderer.c:309640` / `309690`: `*(undefined2 *)((longlong)plStack_c0 + (longlong)(int)((int)uStack_d0 * iVar22 + uVar10) * 2)`,
i.e. index `width*z + x`, scaled by 2).

### 4.2 `HasMeshArray` — a bit grid

`{ int32 width@+0x08; int32 height@+0x0C; int32 wordsPerRow@+0x10; uint32 bits@+0x18 }`

```
141f7a9b4  MOV dword ptr [RBX + 0x8],R10D      ; width
141f7a9bb  MOV dword ptr [RBX + 0xc],EDI       ; height
141f7a9be..141f7a9d3   ceil(width/32)          ; signed ceil
141f7a9d6  MOV dword ptr [RBX + 0x10],ECX      ; words per row
```

Bit `i = (x>>5) + z*wordsPerRow`, mask `1 << (x & 31)` — **PROVEN** in the write arm of
`0x141de0c00`:

```
141de1763  MOVZX ECX,AL
141de1766  SHL EDX,CL                ; 1 << (x & 31)
141de176b  SAR EAX,0x5               ; x >> 5
141de176e  ADD EAX,EDI               ; + z * wordsPerRow
141de1778  OR  dword ptr [R11+RCX*0x4],EDX
141de1780  AND dword ptr [R11+RCX*0x4],EDX   ; (NOT EDX) clear
```

The bit array is created by `141f7a980(obj, LevelSizeX, LevelSizeZ, 1)`
(`renderer.c:309655`), i.e. sized from the level, not from the file.

### 4.3 Do the shipped files contain the arrays? — **MEASURED-DATA**

**Correction (2026-11-07, live-read cross-check):** an earlier version of this section said the
files contain no arrays. That was measured on **one** island — `benchmark_island`, which is the
fixture and the only island without them. The population says otherwise:

- `MinYArray` / `MaxYArray` / `HasMeshArray` ship on **300 of 301** islands; only
  `benchmark_island` lacks them (its four levels are `Nodes`, `LevelSizeX`, `LevelSizeZ`,
  `NodeSizeWS`, with `<MinY>0000</MinY><MaxY>0000</MaxY>` and no `HasMesh`).
- The arrays **are** the engine's run-time node heights: 59 loaded islands, **2,604,348 live
  nodes**, read with `ReadProcessMemory` (read-only) and compared against the file arrays —
  **100.0000 % equal** (Claude, 2026-11-07). The rule is `MinY = trunc(min)`, `MaxY = ceilf(max)`
  (`0x14499c1dc` is `ceilf`, not "round" — corrected in §3).
- `benchmark_island` is the exception a reader must tolerate: `0x141de0c00`'s read arm returns
  without touching the target when the tag is absent (`141e0f080`).

Consequence: use the arrays as ground truth where they exist, and fall back to the per-node records
only for the fixture. A zero in `rd3d` is not evidence of flat terrain, but a shipped array is
evidence of the exact heights.

---

## 5. Node → island → world placement (PROVEN)

`0x141efed20` (the culler; reached from `0x141c62b50` by tail jump `141c62bb3 JNZ 0x141efed20`)
computes a node's box and its world-space corners:

```
141efee38  MOV R9D,dword ptr [RBX + 0x2c]     ; node key
141efee3f  MOV EAX,dword ptr [R11 + 0xac]     ; island->NodeSize        (int)
141efee65  CVTSI2SS XMM0,RAX                  ; (float)NodeSize
141efee6d  SHR ECX,0x16
141efee70  AND ECX,0xf                        ; level = key>>22 & 0xf
141efee73  SHR R9D,0xb
141efee7c  AND R9D,0x7ff                      ; z = key>>11 & 0x7ff
141efee77  AND EAX,0x7ff                      ; x = key & 0x7ff
141efee83  MULSS XMM0,dword ptr [R11 + 0xb0]  ; NodeSize * UnitScale   = NodeSizeWS(L0)
141efee8c  CVTTSS2SI RDX,XMM0                 ; (int)
141efee94  SHL EDX,CL                         ; << level               = cell
141efee96  IMUL EAX,EDX                       ; x0 = x * cell
141efee99  IMUL R9D,EDX                       ; z0 = z * cell
141efeea2  LEA ECX,[RAX + RDX*0x1]            ; x1 = x0 + cell
141efeeaa  LEA R8D,[R9 + RDX*0x1]             ; z1 = z0 + cell
141efeeb5  ADDSS XMM8,XMM13                   ; + 0.5   (XMM13 = [0x14550d700] = 0.5f)
141efeee2  MULSS XMM12,XMM9                   ; rotA * x1      (XMM9 = island+0x44)
141efeef6  MULSS XMM10,XMM2                   ; rotC * z1      (XMM2 = island+0x50)
141efef25  ADDSS XMM12,dword ptr [R11 + 0x4c] ; + transX       (island+0x4c)
141efef02  ADDSS XMM11,dword ptr [R11 + 0x58] ; + transZ       (island+0x58)
```

So, with

```
cell      = NodeSizeWS(L)         = (int)((float)NodeSize * UnitScale) << level
x0, z0    = nodeX * cell, nodeZ * cell                  (island space, world units)
x1, z1    = x0 + cell, z0 + cell
island→world (island+0x44..0x58):
  Wx(p) = p.x * [0x44] + p.z * [0x48] + [0x4c]
  Wz(p) = p.x * [0x50] + p.z * [0x54] + [0x58]
```

The culler adds `+0.5` to each integer corner before the transform (a half-unit inflation,
`[0x14550d700] = 0.5f`, hexdumped `0000003f`). `0x141de5840` computes the *uninflated* box the same
way — `141de5a35 MOV EAX,[RDI+0xac]` / `141de5a3e SHL EAX,CL` / `141de5a40 CVTSI2SS XMM13,RAX` /
`141de5a5c MULSS XMM13,dword ptr [RDI+0xb0]` (cell), then
`141de5a65 ADDSS XMM2,XMM0` ((x+0.5)·cell) and `141de5a83 SUBSS XMM6,XMM10` (− 0.5·cell = x·cell) —
and stores the corners at `param_1+0x1f8` (x0), `+0x1fc` (z0), `+0x200` (x1), `+0x204` (z1) and
the cell at `+0x220`, plus the world AABB at `+0x208..+0x21c` (`renderer.c:312302-312313`).

Two algebraically different spellings exist and agree only because `UnitScale` is a power of two
(shipped `0.03125`):

* `0x141efed20`: `((int)(NodeSize * UnitScale)) << level`
* `0x141de5840`: `(NodeSize << level) * UnitScale`

Both are PROVEN at the addresses above; their equality is **INFERRED** (holds for
`UnitScale = 2^-5`; for a non-power-of-two `UnitScale` the first form quantises before the shift).

`0x141efed20` also culls the entry list at `DAT_1462bc758+0xa8`, whose members hold the node key
copied at member `+0x2c` (`141efee38`) — i.e. the packed key travels with the draw item.

---

## 6. Are `MinY`/`MaxY` used for vertex reconstruction? — **No. Bounds only.**

Four consumers, all of them box tests or AABB stores; none feeds a vertex position:

| consumer | use of `node+0x28/+0x2a` |
|---|---|
| `0x141efed20` (cull) | box corners' Y for the frustum/rect test (`141efef31 CVTTSS2SI EAX,XMM9` … against `[RDI+0]…[RDI+0xc]`) |
| `0x141de21d0` (node cull) | `fStack_588 = (float)(int)*(short*)(node+0x28)`, `fVar50 = (float)(int)*(short*)(node+0x2a)` — the Y of the 8 box corners |
| `0x141de5840` (chunk render) | `*(ulonglong *)(param_1+0x208) = CONCAT44((float)(int)*(short*)(param_2+0x28), fVar15)` and `+0x214` with `+0x2a` — stores the world AABB |
| `0x141dd7fd0` (pick) | slab test: `fVar25 = ((float)(int)*(short*)(lVar18+0x28) - param_5[1]) * (1.0/param_6[1])` |

The vertex Y in the same picker comes from the vertex bytes, not from the node:

```
141dd83fd  MOVSS XMM15,dword ptr [0x14550d480]   ; 0.00390625 = 1/256
141dd83ec  MOVSS XMM1,dword ptr [0x14550de08]    ; 128.0
141dd842a  MOVZX EAX,word ptr [RSI + RCX*0x8]        ; PositionOS.x   (RCX*8 dwords = *0x10 bytes)
141dd8433  MOVZX EAX,word ptr [RSI + RCX*0x8 + 0x2]  ; PositionOS.y
141dd8440  MOVZX EAX,word ptr [RSI + RCX*0x8 + 0x4]  ; PositionOS.z
141dd8410  MOVSS XMM0,dword ptr [R15 + 0xb0]         ; island->UnitScale
141dd84ec  MULSS XMM13,XMM0                          ; x * UnitScale
141dd84f5  MULSS XMM10,XMM15                         ; y * (1/256)
141dd84ff  SUBSS XMM10,XMM1                          ;   - 128.0
```

`MinY`/`MaxY` are signed 16-bit **world-unit** heights, not nugget-space values: no scale is applied
where they are read (`CVTTSS2SI`/`(float)(int)*(short*)`), and they are *written* by truncating a
float world height (`141dd9df6 CVTTSS2SI EAX,dword ptr [RBP]`).

---

## 7. The uint16 → world chain, verified against the binary

The transform itself is answered by the shipped shader source and is **not** re-derived here. This
section only checks that the CPU populates the shader's constants from island data, and that the
engine has a CPU implementation of the same two steps.

### 7.1 Step 1 — `UNPACK_POSITION` (`functions_terrain_internal.fxh:8`) — CPU twin PROVEN

`0x141dd7fd0` (terrain ray-pick, `MOVZX`/`MULSS` above):

| component | CPU instruction | constant |
|---|---|---|
| `x = raw.x * cTrnUnitScale` | `141dd84ec MULSS XMM13,XMM0`, `XMM0 = [R15+0xb0]` | island+0xb0 `UnitScale` |
| `y = raw.y * 1/256 - 128` | `141dd84f5 MULSS XMM10,XMM15` + `141dd84ff SUBSS XMM10,XMM1` | `[0x14550d480] = 0.00390625`, `[0x14550de08] = 128.0` (both hexdumped) |
| `z = raw.z * cTrnUnitScale` | `141dd84fa MULSS XMM9,XMM0` | island+0xb0 |

Vertex stride 16 is confirmed by the same addressing: `[RSI + RCX*0x8]` with `RSI` a `uint16*`.

### 7.2 Step 2 — `IslandPositionToWS` (`functions_terrain.fxh:605`) — CPU twin PROVEN

`0x141dccb50` (island ray-cast) maps a point back from island space to world space:

```
renderer.c:295625  *param_4 = CONCAT44(…, fStack_d0 * *(float*)(lVar3+0x48)
                                            + fStack_d8 * *(float*)(lVar3+0x44)
                                            + *(float*)(lVar3+0x4c));
renderer.c:295626  *(float*)(param_4+1) = fStack_d0 * *(float*)(lVar3+0x54)
                                        + fStack_d8 * *(float*)(lVar3+0x50)
                                        + *(float*)(lVar3+0x58);
```

with `fStack_d8` = island-space x, `fStack_d0` = island-space z, `lVar3` = the island. That is
`dot(p.xz, M0.xy) + M0.z` / `dot(p.xz, M1.xy) + M1.z` with `M0 = island+0x44`, `M1 = island+0x50`,
identical to `0x141efed20` §5 and to the shader. The inverse (`world→island`, `island+0x5c..0x70`) is
used to bring the ray in (`renderer.c:295601-295604`).

### 7.3 The constant-buffer producer — PROVEN for `cbTerrainRenderParams` (b0, space3)

Name binding: `FUN_141de41e0` resolves `"cbTerrainRenderParams"` (`0x145201ec8`, xref
`141de438e`) into the object at `pass+0x18`, and `"cbTerrainNode"` (`0x145201a10`, xref
`141de4a91`) into `pass+0x88`.

Fill + upload, `FUN_141de4da0`:

```
141de4f3e  MOV dword ptr [RDI + 0x40],EAX        ; EAX = [R15+0xb0]  -> CB+0x10  cTrnUnitScale
141de4f5f  MOVSS XMM0,[R15+0x44]                 ; rotA
141de4f65  MOVSS XMM1,[R15+0x48]                 ; rotB
141de4f6b  MOVSS XMM2,[R15+0x4c]                 ; transX
141de4f96  MOVUPS xmmword ptr [RDI+0x50],XMM3    ; -> CB+0x20  cTrnIslandMatrix0 (rotA,rotB,transX,0)
141de4f9a  MOVSS XMM0,[R15+0x50]  / 0x54 / 0x58  ; rotC, rotD, transZ
141de4fdc  MOVUPS xmmword ptr [RDI+0x60],XMM3    ; -> CB+0x30  cTrnIslandMatrix1
141de4fe0  MOV EAX,dword ptr [R15 + 0xa4]        ; GridWidth
141de4fe7  MOVSS XMM1,dword ptr [R15 + 0xb0]     ; UnitScale
141de4ff5  CVTSI2SS XMM0,RAX
141de5001  MULSS XMM0,XMM1
141de5005  CVTTSS2SI RCX,XMM0
141de500d  MOV ECX,ECX
141de500f  CVTSI2SS XMM2,RCX
141de501d  MOVSS dword ptr [RDI + 0x70],XMM2     ; -> CB+0x40  cTrnIslandSize.x
141de503b  MOVSS dword ptr [RDI + 0x74],XMM1     ; -> CB+0x44  cTrnIslandSize.y  (GridHeight*UnitScale)
141de506b  MOVSS dword ptr [RDI + 0x78],XMM0     ; -> CB+0x48  cTrnHeightPageUVFactor
141de5080  MOVSS dword ptr [RDI + 0x7c],XMM2     ; -> CB+0x4c  cTrnHeightPageUVOffset
141de50b9  LEA RDX,[RDI + 0x30]                  ; CPU mirror
141de50bd  MOV R8D,0x50                          ; 80 bytes
141de50c6  CALL qword ptr [RAX + 0x48]           ; cb->SetData(mirror, 0x50)
141de50d0  MOV EDX,0x50
141de50d8  CALL qword ptr [RAX + 0x38]           ; cb->Map(0x50)
141de50e8  MOVUPS XMM0,xmmword ptr [RDI+0x30] …  ; copy 0x50 bytes into the mapped CB
```

| shader constant (`constants_terrain.fxh`) | CB offset | CPU source | address |
|---|---:|---|---|
| `cTrnRenderParams` | 0 | `DAT_1462bc670+0x38..0x44` | `141de4f2e MOVUPS [RDI+0x30],XMM3` |
| `cTrnUnitScale` | 16 | `island+0xb0` (`UnitScale`, float) | `141de4f3e` |
| `cTrnIslandMatrix0` | 32 | `island+0x44/0x48/0x4c` | `141de4f96` |
| `cTrnIslandMatrix1` | 48 | `island+0x50/0x54/0x58` | `141de4fdc` |
| `cTrnIslandSize` | 64 | `(int)(GridWidth*UnitScale)`, `(int)(GridHeight*UnitScale)` | `141de501d`, `141de503b` |
| `cTrnHeightPageUVFactor` / `Offset` | 72 / 76 | `island+0x51c`, `+0x528` ratios | `141de506b`, `141de5080` |

`cTrnUnitScale` is therefore **not** per-node and **not** per-level: it is the island's `UnitScale`
(`rd3d Terrain/UnitScale`). `NodeSizeWS` never reaches it. The per-level `NodeSizeWS` only sets the
node grid used for culling and page framing.

A second, independent copy of the same six values exists in `0x141de5840`
(`renderer.c:312322-312345`: `param_1+0xc0` = `island+0xb0`, `+0xc8/+0xcc/+0xd0` =
`island+0x44/0x48/0x4c`, `+0xd8/+0xdc/+0xe0` = `island+0x50/0x54/0x58`, `+0xb0/+0xb4` =
`GridWidth/GridHeight * UnitScale`), which confirms the assignment rather than replacing it.

### 7.4 `cbTerrainNode` (b1, space3) — producer found

`FUN_141de4da0` — the same function that fills b0 — writes the b1 block at `pass+0xd0` and uploads
it with size `0x3c` (60 bytes) to `pass+0x88`
(`141de55b9 MOV RBX,[RDI+0x88]`, `141de55ef MOV R8D,0x3c`, `141de55f5 MOV RDX,RBP`,
`141de55fb CALL [RAX+0x48]`, `141de5611 CALL [RAX+0x38]`). The block is 60 bytes, not 0x50, which
is why a search keyed on the b0 size missed it.

The members and their instructions are tabulated in `docs/anno1800/readers/READER-CBTERRAINNODE.md` §3. In summary:
`cTrnChunkOffsetFlip.xy` are the mirroring quadrant signs `ox, oz ∈ {-1,0,+1}` from `chunk+0x08` /
`chunk+0x09`, and `.zw` are `(ox != 0) ? -1 : 1` / `(oz != 0) ? -1 : 1` from `chunk+0x0a` bits 0/1;
`cTrnChunkLevelParams` is node-record `+0x2c` bits 22..25 plus bit 4 from `island+0xe4`;
`cTrnNormalPageParams` / `cTrnTintPageParams` come from `chunk+0x5c/+0x60/+0x64` and
`chunk+0x88/+0x8c/+0x90`; `cTrnFading` and `cTrnBakedTexArrayIndex` come from the page set at
`+0x80`/`+0x98`/`+0x2c`.

---

## 8. `0x141dde390` — which document, and is it `HasMeshArray`?

**PROVEN**: it serialises one **node record of the level document's `Nodes` array**, not a separate
table. Chain: `0x141de0c00` opens `"Nodes"` (`renderer.c:309469 FUN_141e1fc60(param_2)` per node) →
`0x141e1fc60` calls `0x141dde390` in both arms (`141e1fc8c` write, `141e1fcc2` read) →
`0x141e1fce0` is the sibling that calls `0x141de0c00` per level (`141e1fd0c`).

Its record fields are read from the **same node** as `MinYArray`/`MaxYArray`/`HasMeshArray`. The
decompile shows the object directly (`renderer.c:307425-307432`:
`uVar16 = *(uint *)(param_1 + 0x2c); uVar17 = uVar16 & 0x7ff; auStack_60[0] = uVar16 >> 0xb & 0x7ff;
uStack_64 = uVar16 >> 0x16 & 0xf; abStackX_18[0] = (uVar16 >> 0x1a) & 1;`), and the same object is
the target of the accessors: `node+0x28` (`141ddeb2e LEA R8,[R14+0x28]`, `R14` reloaded from the
saved node at `141ddeaf5`), `node+0x2a` (`141ddeb44`), and `node+0x2c`
(`141ddeb78 AND dword ptr [R14+0x2c],0xf8000000` … `141ddebaa OR dword ptr [R14+0x2c],ECX`).
Therefore the arrays and the records are **two encodings of the same three values for the same
node**, and the arrays are the redundant/optional one (§4.3).

The `IndexCount` / `VertexCount` elements (`141ddebdc CALL 0x1400997c0` with `0x145201d90`,
`141ddebf2` with `0x145201de0`) are gated on `HasMesh`
(`141ddebb9 TEST dword ptr [R14+0x2c],0x4000000` / `141ddebc1 JNZ 0x141ddec0b`) — a mesh-less node
writes neither. Two further elements follow at `141ddec56 LEA RDX,[0x1451eca04]` and
`141ddec7c LEA RDX,[0x1451eca44]`; their literals were not hexdumped — **UNKNOWN** (names, not
structure).

`MinY`/`MaxY` in a record default to `-999` (`141ddeb25 MOV R12D,0xfffffc19`, passed as `R9D` to
`0x140099860`), which is the "no data" sentinel a reader must honour.

---

## 9. PROVEN / INFERRED / UNKNOWN

### PROVEN

| claim | evidence |
|---|---|
| `doc+0x40 == 0` = store, `!= 0` = load | `1400997dd`/`1400997e1`/`140099825`/`140099828`/`14009983a` |
| `0x141dd6890` is direction-polymorphic | `141dd7085 CMP [RSI+0x40],0x0` / `141dd7089 JZ 0x141dd70bf` (WriteTag) vs `141dd708b CALL 0x140099350` (select) |
| `0x141de0c00` is direction-polymorphic | `141de0ed6`/`141de1432`/`141de17ec`; opposite copy direction at `renderer.c:309618` vs `309679` |
| `0x141dde390` is direction-polymorphic (delegated) | accessor `0x1400997dd`; read-only reassembly `141ddeb78..141ddebaa` |
| node tree embedded at `island+0xf8`; `+0x08` NodeSizeWS, `+0x10/+0x18` levels | `renderer.c:302541-302546`, `141de3807/380e/3818`, `141dd9c68/9c72` |
| level record 0x28: `+0x18` LevelSizeX, `+0x1c` LevelSizeZ, `+0x20` NodeSizeWS | `141de1c15/1c18/1c20`, `141de1981..19be`, `141dd9cad/9cc2` |
| node 0x30: `+0x10` island, `+0x18` cluster, `+0x20` resource, `+0x28` MinY i16, `+0x2a` MaxY i16, `+0x2c` packed | table in §2 |
| node index `= LevelSizeX*z + x` | `141dd9cd5/9cd8` |
| `NodeSizeWS(L0) = (int)(NodeSize*UnitScale)`, doubles per level | `141de1ae4/1ae9/1af2`, `renderer.c:309879` |
| cell `= NodeSizeWS << level`; `x0 = nodeX*cell` | `141efee83/8c/94/96`, `141de5a35/5a3e/5a40/5a5c` |
| island→world = `M0/M1` from `island+0x44..0x58` | `141efeee2..efef2b`, `renderer.c:295625-295626` |
| `MinY`/`MaxY` are bounds only | §6, four consumers |
| vertex decode `x*UnitScale`, `y/256-128` on the CPU | `141dd8410/842a/8433/8440/84ec/84f5/84ff` |
| `cTrnUnitScale` ← `island+0xb0`; `cTrnIslandMatrix0/1` ← `island+0x44..0x58`; `cTrnIslandSize` ← `Grid*UnitScale` | `141de4f3e/4f96/4fdc/501d/503b`, upload `141de50c6/50d8` |
| `0x141dde390` records = the level document's `Nodes`, same node fields as the arrays | `141e1fc8c/1fcc2`, `141ddeb2e/44/78` |
| node-record element names: `"x"` = 1-byte literal `0x1450509b8`, `"z"` = `0x145050a00`, `"l"` = `0x145201d34` | `renderer.c:307420-307430`, `141ddeb00/141ddeb16`, hexdumps `78 00` / `7a 00` / `6c 00` |

### MEASURED-DATA (1 of 301 decoded islands)

* `NodeSize 32 × UnitScale 0.03125 = NodeSizeWS 1`, `×2` per level, `LevelSize 320→160→80→40`.
* Level elements carry only `Nodes`, `LevelSizeX`, `LevelSizeZ`, `NodeSizeWS`; **no**
  `MinYArray`/`MaxYArray`/`HasMeshArray`.
* Every node record in that island is `MinY=0, MaxY=0`, no `HasMesh`.

### INFERRED

1. `((int)(NodeSize*UnitScale)) << level` and `(NodeSize << level) * UnitScale` are the same value —
   true for the shipped power-of-two `UnitScale`.
2. The `+0.5` added to the cull box corners is a half-unit inflation, not part of the placement.
3. The unnamed 4-byte element of a node record is named `"x"` — now PROVEN by the 1-byte literal
   `0x1450509b8` (see §4); it is listed here only because the *name lookup* goes through the tag hash.
4. `0x141de0c00`'s first resolved tag is the 7-byte literal at `0x145050318` = `"Version"`; its role
   in the level document is not established.

### UNKNOWN

1. **`node+0x00..+0x0F`** — no reader and no writer among the 12 functions that touch a node; only
   zeroed at construction. Do not invent fields.
2. **The setter of `doc+0x40`** (which construction path makes a document a reader or a writer) —
   not traced.
3. The two trailing element names of the node record (`0x1451eca04`, `0x1451eca44`).
4. `node+0x20`'s own layout (it has an int at `+0x2c` and a byte at `+0x48`; nothing more proven).

---

## 10. What a reader must do with this

1. A level with no `MinYArray`/`MaxYArray`/`HasMeshArray` is normal — read the `Nodes` records, or
   compute bounds from the meshes. Treat `-999` as "no data".
2. `MinY`/`MaxY` are **culling bounds in world units**, cached in the document and rewritten from the
   loaded mesh. They never scale a vertex.
3. The vertex scale is one number for the whole island: `UnitScale` (`rd3d Terrain/UnitScale`).
   `NodeSizeWS` belongs to the node grid and the page framing, not to `UNPACK_POSITION`.
4. Node world placement is `(nodeX*cell, nodeZ*cell) → island+0x44..0x58`, with
   `cell = NodeSizeWS(L)`. If a `cTrnChunkOffsetFlip` value is ever needed, it must come from the node
   key plus that rect — and until the producer is found it is a `RenderOmission`, not a guess.
