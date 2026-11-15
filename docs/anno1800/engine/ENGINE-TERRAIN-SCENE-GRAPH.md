# Terrain scene groups, LOD and the render-message dispatch (2026-11-07)

Game: 1800        Topic: engine
Status: current
Last verified: 2026-11-07 (mtime)
Supersedes: -        Superseded by: -

Scope: how island chunks reach the terrain pass callbacks, what the seven scene-group maps
contain, how LOD/fade are built, and which commands mutate the terrain scene. Read from
`Anno1800.exe` (base `0x140000000`); names are the persistent overlay entries.

## 1. Insertion path (one only)

```
AddIslandToSceneGroup 0x141da6940
  → AddTerrainChunkToSceneGroups 0x141da6b00
       key = *(longlong*)(*(chunk) + 0x10)        ; island terrain object
       TreeMapFindOrInsert 0x141e04be0            ; MSVC std::map::operator[]
       VectorPushBack 0x1400831e0                 ; push chunk into the map's vector
```

The map choice is three independent tests on `chunk+0xc`; `lod = node[0x2c] & 0x3c00000`,
`bVar12 = lod < 0x1000001 && FUN_141eb74d0() && island[0xe4]`.

| group | map | gate | drawn by |
|---|---|---|---|
| 0 | `gTerrainScene+0x118` | `0x4000`, lod ≤ 6, !bVar12 | TerrainOpaque (technique 0) + TerrainZPre (5) |
| 1 | `+0x128` | `0x4000`, lod ≥ 7 | manual loops of both (1 / 5) |
| 2 | `+0x138` | `0x4000`, lod ≤ 6, bVar12 | TerrainOpaque (2) + TerrainZPre (6) |
| 3 | `+0x148` | `0x1000`, !(lod < island[0xd8] && bVar12) | TerrainReflection `Submit(3, 7)` |
| 4 | `+0x158` | `0x1000`, lod < island[0xd8] && bVar12 | TerrainReflection manual (8) |
| 5 | `+0x168` | `0x2070`, !bVar12 | TerrainShadow manual (3), filtered per cascade |
| 6 | `+0x178` | `0x2070`, bVar12 | TerrainShadow `Submit(6, 4)` |

Group→view is proven from the pass registry `FUN_141c389b0`: class 2 "Terrain", 0xb
"Terrain (Z Pre-Pass)", 4–7 "Terrain Shadow" (four cascades), 8 "Terrain Reflection". The last two
callback arguments are `(group, technique index)`; `BeginTerrainTechnique` indexes
`techSet+0x58+id*8`. Bits `0x10/0x20/0x40/0x2000` are cascade membership, selected in
`DrawTerrainNode` by the pass class.

**Writer found:** `CreateTerrainQuadNode 0x141de21d0` stores `node+0xc` at `0x141de318f` (accept) and
`0x141de33c5` (parent node of a split); `RefreshTerrainQuadTree 0x141de1e90` (called per island from
`RebuildTerrainMeshes 0x141da5949`) is the only caller. In both stores the value is `EBX`, built at
`0x141de2cef..0x141de2cff` as `0` or `0x4000`:

```
0x141de2cfa  MOV EAX,0x4000
0x141de2cf6  CMP dword [RSP+0x38],EBX     ; EBX = 0; [RSP+0x38] = main-camera visibility code
0x141de2cff  CMOVNZ EBX,EAX              ; EBX = 0x4000 when the node is main-camera visible
```

So this function writes only `0` and `0x4000` (main-camera) into `node+0xc`. Consumers also test
`0x1000` (`0x141da6737 TEST [R12+0xc],0x5000`, `0x141da6b74 TEST [RBX+0xc],0x5000`) and
`0x2070` (shadow groups), but **their writer is not this function and is still open** — an earlier
revision of this paragraph claimed all four masks were written here, which the two store sites do not
support.

## 2. LOD and fade

`AssignTerrainInstanceLodLevels 0x141da6d90` is called only for groups 2 and 0 (from
`RebuildTerrainMeshes 0x141da57b0` at `0x141da5961/0x141da596b`); it writes per-mesh-instance state,
not a list.

- `R² = min(Radius², CEngineSettings[0x9c]/[0xbc])`
- `R = (view[0x100] << 5) / (FUN_141de3b60() * 2*tan(camera[0x13c]/2))`, 32.0 fallback
  (`GetTerrainLodRadius 0x141eba140`)
- fade = `clamp((R² − d²) / (0.3 R²))` into `inst+0x74`
- LOD = `SelectTerrainLodByDistance 0x141e50380`: 5-entry ladder `settings+0xd4..0xe4`, clamped by
  `+0x80`, override `+0x84`, 5 = culled; stored in `inst+0x10` bits 3–5. This is the **per-cell
  instance** level (0..4), clamped down to the coarsest level that exists in the group; it is **not**
  the chunk mesh level (see §2.1).
- the 9-slot per-mesh tables (`+0x50` int, `+0x74` float, `+0x98` byte) are filled by
  `AddIslandToSceneGroup`, indexed `((int8)chunk[8]+1)*3 + chunk[9]`
- deferred update: `QueueTerrainMeshUpdateJob 0x141da0e70`

### 2.1 Chunk mesh level (0..9) — quadtree split, not the ladder

`RefreshTerrainQuadTree 0x141de1e90` → `CreateTerrainQuadNode 0x141de21d0` walks the per-level chunk
records of one island and builds the node tree that `SelectVisibleTerrainChunks` later collects.
The traversal is **iterative, not recursive**: there is no self-call in the body (the only occurrence
of `0x141de21d0` is the function's own prologue). Children are pushed as 0x28-byte records onto a
LIFO stack at `[tree]+0x30` (count `+0x48`) and popped by the loop head `0x141de25c0`:

```
0x141de25c4  MOV RCX,[R9+0x40] / DEC RCX
0x141de25cf  DEC RAX ... 0x141de25d5 AND RCX,RAX ; index = (count-1) & (cap-1)
0x141de25dc  MOV RDX,[RAX+RCX*8]                ; record
0x141de25e4  MOVUPS XMM0,[RDX] / [RDX+0x10] / [RDX+0x20]   ; copy 0x28 bytes to [RBP-0x70]
0x141de25f9  MOV [R9+0x48],RAX                  ; count--
```

**Priority P** — computed at `0x141de2c80..0x141de2cab`, stored to `node+0x10` at `0x141de3195`
(accept) and to `node+0x10` at `0x141de33cb` (parent of a split):

```
0x141de2c80  MOVSS XMM1,[0x14550d460]   ; 0.001 (f32 0x3a83126f)
0x141de2c88  ADDSS XMM10,XMM10          ; 2*tan(fov/2)
0x141de2c8d  MAXSS XMM1,XMM0            ; max(0.001, d)
0x141de2c91  MULSS XMM1,XMM10
0x141de2c96  DIVSS XMM2,XMM1            ; geometric error / (2*tan*d)
0x141de2c9a  MOVSS [RSP+0x30],XMM2
0x141de2ca0  CALL  0x141de3b60          ; K = GetTerrainLodPixelScale
0x141de2ca5  MOVSS XMM6,[RSP+0x30]
0x141de2cab  DIVSS XMM6,XMM0            ; P = (error / (2 tan d)) / K
0x141de2caf  MOVSS XMM0,[0x14550d868]   ; 1.0f (bytes 00 00 80 3f, decoded with `const`)
0x141de2cb7  COMISS XMM0,XMM6           ; 1.0 vs P
0x141de2cba  SETNC R15B                 ; CF==0 -> 1.0 >= P -> R15B = (P <= 1.0)
```

`P` is therefore a **projected size in units of `512 · 2^LODBias` reference pixels**, not a distance.
The geometric-error term is the near-plane-blended `((1-w)·cellExtent + w·storedError)` from
`0x141de2bdc..0x141de2c56` (`w = 0.5 + 0.5·(1−near)^4`, `0x14550dbec = 4.0f`).

**K (`GetTerrainLodPixelScale 0x141de3b60`)** — the 512 is a plain `.rdata` float, not a settings
field and not a named global:

```
0x141de3b7f  MOV EAX,[gfx+0x18]              ; viewport height, gfx = [0x1462bc5e0]
0x141de3b97  MOV EAX,[gfx+0x1c]              ; viewport width
0x141de3b82  MOVSS XMM1,[settings+0xb0] / MULSS [0x14550e010]   ; s*2304000.0f
             ; settings+0xb0 = TerrainCacheSizeFactor (shipped enginesettings, 1.05..1.55 Low..UltraHigh)
             ; the same field is the bake-cache multiplier at 0x141eba8a1 MULSS XMM0,[RCX+0xb0],
             ; so quality level scales the LOD reference resolution and the slice count together
0x141de3ba6  COMISS (w*h),budget / JBE keep  ; if area > budget:
0x141de3bab  DIVSS XMM1,XMM2 / SQRTSS        ;   h *= sqrt(budget/area)
0x141de3bcc  MOVSS XMM0,[0x14550df24]        ; 1200.0f
0x141de3bd4  COMISS XMM0,XMM6 / MOVAPS XMM6,XMM0 ; h = max(h, 1200.0f)
0x141de3bdc  MOVSS XMM1,[settings+0x16c] ; MOVSS XMM0,[0x14550da48] ; CALL pow(2.0f, bias)
0x141de3bf1  MOVSS XMM1,[0x14550ded0]        ; 512.0f  <-- the 512
0x141de3bf9  DIVSS XMM1,XMM6                 ; 512 / effectiveHeight
0x141de3c02  MULSS XMM0,XMM1                 ; K = 2^bias * 512/h
```

**Split / accept / cull** — `node` here is the 0xb8 record (`+0x00` chunk, `+0x0a` flags, `+0x0c`
visibility, `+0x10` P, `+0x58` child count); `chunk` is the 0x120 record holding `+0x10` island,
`+0x18` mesh object and the packed cell at `+0x2c`.

```
0x141de2fbc  MOV R13,[RBP+0x70] / MOVZX R12D,[RSP+0x34] / MOV EBX,[RSP+0x30]
0x141de2fce  MOV EDX,[RBP-0x78]           ; EDX = floor
0x141de2fd1  MOVZX ECX,[RSP+0x35]         ; CL  = bake-eligible (see below)
0x141de2fd6  TEST CL,CL / 0x141de2fda TEST R12B,R12B / JZ pop
                                          ; CL=1 but own mesh not ready -> drop this chunk
0x141de2fe3  MOV EAX,[R14+0x2c] / SHR 0x16 / AND 0xf   ; EAX = level
0x141de2fed  CMP EAX,EDX / JZ accept      ; level == floor
0x141de2ff1  TEST R15B,R15B / JNZ accept  ; P <= 1.0
0x141de2ff6  TEST SIL,SIL / JNZ SPLIT     ; all four children ready
0x141de2fff  TEST CL,CL / JZ SPLIT        ; not bake-eligible -> descend
0x141de3007  TEST EBX,EBX / JZ pop        ; not main-camera visible -> discard subtree
```

- **accept** (`0x141de2fff` → `0x141de300f..0x141de3215`) builds the 0xb8 node: `MOV [RDX],R14`
  (`+0x00` chunk), `0x141de3126 AND byte [RDX+0xa],0xf8` (direction bits), `0x141de3144` children 0,
  `0x141de318f MOV [RDX+0xc],EAX` (0 or 0x4000), `0x141de3195 MOVSS [RDX+0x10],XMM6` (P), then links
  it to its parent or to the root vector.
- **split** (`0x141de322f`) re-checks `level > floor` (`0x141de322f CMP EAX,EDX` / `0x141de3231 JBE
  continue`) and `SIL` (`0x141de3237`), builds/links the *parent* node at
  `0x141de3390..0x141de3401`, and pushes the four **child chunk records** onto the stack at
  `0x141de3430..`. Those records were looked up one level down in the per-level table:
  `0x141de2e9f DEC R8D` (level−1), `0x141de2e88 LEA R11D,[RBX+RAX*2]` and
  `0x141de2ea2 LEA R10D,[R14+RAX*2]` (child x = 2x+qx, child y = 2y+qy),
  `0x141de2eca LEA RCX,[R8+R8*4]` / `0x141de2ece [R9+RCX*8+0x18]` (table row `tree+0x148+level*0x28`),
  `0x141de2ef0 LEA RDX,[RAX+RAX*2] / SHL RDX,4` (record stride 0x30).
- `0x141de370f` is **not** an emit: it is the loop's continue (pop the next record).

So the rule is: `level(child) = level(parent) − 1` while the parent is split, i.e. while
`P > 1.0` **and** `level > tree+0xd8` **and** all four child meshes are ready and the parent is not
already bake-eligible-with-ready-mesh.

The accept arm at `0x141de2fff` re-tests `CL` and then `EBX`, so a node is only emitted for a chunk
with `chunk+0x2c` bit 26 set (bake-eligible) that is main-camera visible:

| condition | outcome |
|---|---|
| `CL && !R12B` | no node for this chunk (its own mesh is not ready) |
| `CL && level == floor` + visible | accept at the floor |
| `CL && P <= 1.0` + visible | accept at this level |
| `CL && !SIL && visible` | accept at this level (children not ready yet, draw coarse) |
| `CL && !EBX` | no node for this subtree |
| `!CL` and `level > floor` | descend |
| `level <= floor` and `!CL` | nothing (loop continues) |

So for the bake port the population to bake is: main-camera-visible chunks that carry bit 26 and
pass the split/accept gates — not every node in the tree, and not every level-0 cell.

**The floor** (`EDX`) is `island+0xd8`:

```
0x141de2237  CALL 0x141eb74d0            ; RENDERENGINE_FORCE_LOD_THIS_FRAME
0x141de223e  JZ   0x141de224d
0x141de2240  CMP byte [RBX+0xe4],0       ; UsingSplitImageHeightMaps
0x141de2247  JZ   0x141de224d
0x141de2249  XOR ECX,ECX                 ; forced floor 0
0x141de224d  MOV ECX,[RBX+0xd8]          ; <-- floor = MinMeshLevel
0x141de2253  MOV EAX,[RBX+0xdc]          ; ceiling = MaxMeshLevel
0x141de2260  MOV [RBP-0x4],EAX
0x141de226a  MOV [RBP-0x78],ECX          ; <-- the store that fills the floor local
```

`+0xd8`/`+0xdc`/`+0xe4` are the `.rd3d` header tags `MinMeshLevel`, `MaxMeshLevel`,
`UsingSplitImageHeightMaps`, read by `CTerrainIsland_ReadRd3dHeader 0x141c72510`; see
`READER-RD3D-HEADER.md`.

**Flag meanings, each with its write site:**

| flag | set at | meaning |
|---|---|---|
| `R15B` | `0x141de2cba SETNC` after `0x141de2cb7 COMISS 1.0,P` | `P <= 1.0` |
| `EBX` (→ `node+0xc`) | `0x141de2cfa MOV EAX,0x4000` / `0x141de2cff CMOVNZ` on `[RSP+0x38]` | `0x4000` = main-camera visible |
| `CL` (`[RSP+0x35]`) | `0x141de2cbe CMP ESI,[RBP-0x4]` / `0x141de2cc1 JA` / `0x141de2cc8 BT EDI,0x1a` / `0x141de2cc3`,`0x141de2cce` | `level <= ceiling` **and** `chunk+0x2c` bit 26 (`0x4000000`, bake-eligible) |
| `SIL` | `0x141de2e39 MOV SIL,1`, `0x141de2f37 AND SIL,AL` per child | all four children have a ready mesh object (`chunk+0x18` → `+0x8` != 0, `byte[+0x8] == 0`) |
| `R12B` (`[RSP+0x34]`) | `0x141de2cd3..0x141de2cef` | this node's own mesh object is ready |

Runtime inputs: camera position `[0x1462bc808]+0x10/0x14/0x18`, FOV `+0x13c`, near `+0x3c`,
viewport w/h `[0x1462bc5e0]+0x18/+0x1c`, `settings+0xb0` resolution budget,
`settings+0x16c` LOD bias, island `+0xd8`/`+0xdc`/`+0xe4`.
`SelectVisibleTerrainChunks 0x141da64b0` only collects the accepted nodes (chunk budget
`settings+0x170`, `scene+0x1d8` bypass); it does not split.

## 3. Render-message dispatch

`ProcessRenderMessage 0x141c46150` is a **310-case opcode switch** (`CMP EDX,0x152` /
`JMP [0x1451f0d10 + EDX*4]`), not an island-info function. The opcode-name table is
`0x1451f0d10` (case 0x8d = `TERRAIN_SET_SHADING_PARAMS`). The only direct `gTerrainScene` touch is
case **0x9b** `TERRAIN_DISABLE_BAKE_LIMIT_THIS_FRAME` → `gTerrainScene+0x1d8 = 1`.

- Group mutation: opcode **6** `RENDERENGINE_END_FRAME` → `CRenderInterface_ProcessEndFrame
  0x141c54c40` → `RebuildTerrainMeshes`.
- Group deletion: **0x81/0x82** `SESSION_CREATE_TERRAIN` / `SESSION_DELETE_TERRAIN` →
  `FUN_141c63620` / `FUN_141c63880` → `ClearTerrainSceneGroups 0x141eb9230` (erases all seven maps).
- There is **no** create/update-group command.

`DrainRenderMessageQueue 0x141c45f30` drains the per-thread queue and calls
`CRenderInterface_ProcessEndFrame` twice.

## 4. Technique pass object

`ctx = *(*(GS:[0x58]+0x1560)+0x28)`; `ctx+0x128` = current technique group, `ctx+0x130` = current
effect technique-pass object set by `BeginTerrainTechniquePass 0x141cdd240` (element of
`tech+0x30`). `vtbl[0x30]` is End (inlined as `EndTerrainTechniquePass`), and `vtbl[0x38](0xff)` is
a per-chunk submit with a constant `0xff` (same `mov edx,0xff; call [rax+0x38]` at 12 sites, always
after bind → constants). The slot body was not found; the `0xff` meaning is **UNKNOWN** (likely a
draw-state mask, not claimed).
