# Anno 1800 viewer — stand-in audit: every value the viewer does not get from the island, the data or the exe (2026-11-07)

Game: 1800        Topic: audit
Status: current
Last verified: 2026-11-08 (mtime)
Supersedes: -        Superseded by: -

Question answered: for each place where the viewer draws something that is **not** read from the island,
the shipped data or the reversed exe, *what* stands in, *where* it is in the code, and *who* has to
deliver the real value (the reader, Ghidra, a missing feature, or nobody because the viewer invented it).

This extends, and does not repeat, the earlier audits:
[`HARDCODE-AUDIT-2026-11-07.md`](HARDCODE-AUDIT-2026-11-07.md) (758 C# literal sites, triaged),
[`INVENTED-AUDIT.md`](INVENTED-AUDIT.md) (invented shading terms, 2026-11-03) and the run-time code baseline
[`OMISSION-BASELINE-2026-11-07.json`](OMISSION-BASELINE-2026-11-07.json) (301 islands).

## 1. Method and coverage

| step | tool / input | result |
|---|---|---|
| every marker line in the viewer source (`RenderOmission`, `NOT FOUND`, `INFERRED`, `UNKNOWN`, `viewer rule`) | `python -I tools/viewer_standin_audit.py src/IslandEditor.Viewer <out>` | **387** sites in [`standin-audit-2026-11-07/sites.tsv`](standin-audit-2026-11-07/sites.tsv) (183 / 147 / 28 / 15 / 14), each with the run-time code `Log.Codes` would assign |
| every numeric literal (`.cs` **and** `.hlsl`) on a line with no citation within the 3 lines above | same script | 506 literals in 61 files |
| each literal looked up in the shipped shader source (`data/shaders`, 89 `.fx` + 67 `.fxh`, extracted to `%TEMP%\opencode\gameshaders`) | `python -I tools/shader_literal_check.py` | [`standin-audit-2026-11-07/literals.tsv`](standin-audit-2026-11-07/literals.tsv): **380** occur in a shipped shader (a lead to the ported line, not proof of the context), **126** occur in none |
| the run-time codes over the population | `OMISSION-BASELINE-2026-11-07.json` | 31 distinct codes over 301 islands (§3) |

**Not covered, stated so it is not read as clean:**

- The literal scan skips `0`, `1`, `2`, `3`, `4`, `0.5`, `0f`, `1f` and the common powers of two, and it
  cannot see an argument that is **left out**. The two real defects found today (§2) were exactly of that
  kind, so a clean literal scan does not prove a file clean. §2 lists the API defaults that were checked
  by hand.
- "Occurs in a shipped shader" means the number exists in the shipped source, not that the viewer line is
  the ported one. Those 380 lines were not re-verified one by one.
- `src/IslandEditor.Sequence`, `Core` and `Formats` (the readers) were not scanned by this script; their
  gaps show up here as the viewer's `NOT FOUND` lines.

## 2. Defects found by this audit (fixed in the working tree, builds in the scratch folder only)

| defect | where | evidence | effect | fix |
|---|---|---|---|---|
| every static sampler had `MaxLOD = 0` | 17 samplers in `Dx12Viewer.Pipelines.cs`, `PostChain.cs`, `ShadowPass.Gpu.cs`, `SkyPass.cs` | the shipped `DEFINESAMPLER` (`include/defines.fxh:236-243`) sets Filter, Address, MaxAnisotropy and ComparisonFunc only, so D3D's default `MaxLOD = D3D12_FLOAT32_MAX` applies | no texture ever used a mip below level 0: material arrays (built with full chains), props, the prefiltered specular cubes sampled at `specMip` (`Terrain.hlsl` `SampleLevel(spec, specMip)`), baked slices. Shimmer while moving, noisy distance, sharpest-only specular | `float.MaxValue` with the citation |
| textures created with the Vortice default `mipLevels = 0` (= full chain) and only level 0 written | 13 calls (`TintAtlas` upload, post/scene/bright targets, shadow map, terrain id/alpha/param textures, R32 height, overlay, decoder) | `ResourceDescription.Texture2D` default argument; only subresource 0 is ever copied | hidden while `MaxLOD = 0`; once mips were reachable the empty levels read as 0 and the tint YCC decode turned the island green | explicit `1, 1` |
| baked terrain read at level 0 with no filter | `Terrain.hlsl` baked branch | `terrain.fxh:1060` `SAMPLETEXTURE2DARRAY_UPSCALED` = `SampleBias(cAnisoMirrorSampler, …, cUpscaleMipBias)` (`defines.fxh:215`); the arrays have 3 levels (`desc+0x18`, `ENGINE-TERRAIN-BAKE-ARRAYS.md` §1.3) filled by `psGenerateMip` point-sampling LOD 0 (`terrain_baking.fx:679-684`) | aliasing at distance | 3 levels + the shipped mip pass + `SampleBias(anisoMirror)`; `cUpscaleMipBias` NOT FOUND → 0 |
| height bump sampled at world positions, level 0, fixed intensity | `Terrain.hlsl` baked branch | `terrain.fxh:900-916, 1172-1185`: four `SampleBias(cLinearMirrorSampler, texCoord ± offset)` in the node's own slice; `normalIntensity` carries `1/(1 << GetChunkLevel())` (`terrain.fxh:150-153`) | sparkle on cliffs | ported; `cLinearMirrorSampler` added as s5 (`constants.fxh:355`) |

Measured (`moderate_3rdparty06_01`, 30 frames turning 0.2°/frame, temporal-outlier pixels per frame):
about 7,450 before, about 4,700 after. With a still camera all frames are identical (0 pixels), so the
remaining change is motion-dependent. **Not yet run over the population.**

Three viewer constructions added earlier the same day were **reverted** (user decision): mip levels on the
node normal pages, baking every node on the first frame, and carrying the island's deepest seabed point
past the grid as the water depth.

## 3. The run-time codes over all 301 islands

| code | islands | what stands in | owner of the real value |
|---|---:|---|---|
| NF-TINT | 301 | missing tint pages keep the neutral tint / the coarser level | data: the pages are not shipped (correct report) |
| RO-ATMOSPHERE | 301 | `cScatteringFactor` = 1/far; `cScatteringIntensity`/`Start` inputs; `cDayNight`/`cTimeOfDay` neutral day | exe (producers of `cbScattering+0x60`, `state+0x7f0`; session clock) |
| RO-BLOOM | 301 | eye-adaptation gate off; `g_ColorInput` format; filmic branch off; no stencil gate | exe |
| RO-CAMERA | 301 | pitch sign inferred; yaw 0; no terrain clamp | reader/exe (camera config reader, the eye-raise code) |
| RO-CLIFF | 301 | cliff normal composited in world space, not the baked tangent space | viewer construction until the baked tangent normal is ported |
| RO-CUTOUT-VOLUME | 301 | `CUT_OUT_WATER/TERRAIN` models not drawn | feature (cut-out pass) |
| RO-PLACEMENT | 301 | dev placeholders, relocated/unnamed/untextured materials, P4h position-only meshes | mostly data facts; the material fallbacks are §4.D |
| RO-PLACEMENT-SHADING | 301 | `Direction` → yaw axis/sign inferred; PARALLAX / SELF_SHADOWING / WIND_RIPPLES not applied | reader (placement field meaning) + feature |
| RO-PROP | 301 | prop normal divisor 255 UNKNOWN; Plant wind/air quality; neutral white material | reader (`.rdm` normal decode) + feature + §4.D |
| RO-SHADOW | 301 | 1 partition, D32 format, geometry-AABB fit, raw ortho depth, opaque caster state | exe (shadow manager, partition setup) |
| RO-SKY | 301 | identity sky rotation; 48×24 sphere; no sky in the ocean reflection | exe (session clock, sphere generator) + feature |
| RO-TERRAIN | 301 | bake slices RGBA8 instead of BC1/BC4; height/gloss in the alpha at 512² | viewer construction (format) |
| RO-TERRAIN-NORMALS | 301 | `csComputeNormalMap` on the CPU, applied without the mesh TBN; missing height pages | viewer construction + data |
| RO-WATER | 301 | no FFT waves, refraction or sky cube; bounded quad; edge fade | feature + exe (`cUVScale`/`cUVOffset`/`cDisplacementScale` stores) + §4.D |
| RO-PARTICLES | 300 | particle-only configs not drawn | feature |
| RO-PROP-SET | 300 | `prop_sets.xml` vegetation scatter (`CPropSet::Load 0x141e03c50`) not run | feature |
| RO-TERRAIN-COVERAGE | 292 | node tiles with no mesh-chunk bounds (all at/below sea level) | data fact |
| RO-PROP-TERRAIN-HEIGHT | 262 | `positionY_OS` (instance `data3.y`) has no recovered producer → 0 | exe |
| RO-MATERIAL | 260 | `.prp` `<ObjectFileName>` not consumed; `.rdm` instance record unusable → `Materials[0]` | feature + reader |
| NF-PROP-RESOURCE | 255 | `flower_earth_diff.psd` named but not shipped | data (correct report) |
| RO-NONDRAWABLE | 248 | LIGHT / audio / particle-only configs | feature |
| RO-FLOWERS | 227 | `flowers_*.prp` palette not scattered | feature (prop sets) |
| RO-ALPHAREF | 212 | authored `cAlphaRef` ignored, shader `ALPHA_REF 0.3` used | shipped shader behaviour (`model_materials.fxh:39`) — correct |
| RO-DIFFUSE-ENABLED | 187 | absent `<DIFFUSE_ENABLED>` assumed 1 | exe (engine default for an absent key) |
| RO-CLOTH | 166 | cloth not simulated or drawn | feature |
| RO-SKINNED | 159 | bind pose, no skeleton | feature |
| CLAMP-exposure | 107 | eye-adaptation clamp | exe values already cited |
| RO-START-INVISIBLE | 35 | models faded in by a runtime sequence are not drawn | feature (sequences) |
| RO-MESH-PAGE | 32 | level pages with zero payload | data fact |
| RO-AMBIENT-FIELD | 16 | ambient fields absent from the document | data fact |
| RO-GLOSS-GLOW | 1 | — | — |

## 4. Every stand-in, grouped by who must deliver the real value

### 4.A Reader gaps — the value is in the shipped file (checked in the real data); the reader does not read it

| value | real data | viewer stand-in | where |
|---|---|---|---|
| per-node height range: `rd3d.data` `Terrain/Levels/None/MinYArray` and `MaxYArray` (`width`, `height`, `map` of int16 world units, one per node), plus `HasMeshArray` | **MEASURED 2026-11-07** with `SequenceCore --dump-island` + `--doc-save`, level 0, 6 islands: `moderate_3rdparty06_01` 16,384 nodes, 16,166 non-zero, MinY −8..19 / MaxY −8..20 (the viewer's own vertex bounds are −8.002..19.839); `moderate_l_01` 147,456 / 147,027, −8..33 / −8..34; `colony01_l_04_river_01` 102,400 / 101,770, −8..37 / −8..39; `colony02_l_01` 102,400 / 100,854, −8..25 / −8..27; `moderate_dst_08` 4,096 / 4,096, −8..−1; `benchmark_island` (the fixture) has no arrays. 5 of 6 sampled, not the population | min/max of the viewer's own built vertices, binned per node | `Terrain/TerrainNodeSelection.cs` `BuildBounds`; feeds the LOD error term P and the node culling box |

Correction to `READER-NODE-TREE.md` §4.3: its "the shipped files contain no `MinYArray`/`MaxYArray`" came from
one `rd3d.xml` export of `benchmark_island`; the shipped `rd3d.data` of the other five sampled islands
carries all three arrays at every level.

**What the engine uses at run time (Ghidra, `ghproj_anim`, 2026-11-07):** the runtime node heights are
written by a render message, not read from the arrays directly:

```
name table entry [0x8f] at 0x1451f1188 -> pointer 0x1451e6660 = "TERRAIN_SET_NODE_DATA"
0x141c53648[0x8f] = 0x141c4bf6d                     dispatcher case: 4-byte RVA table, index 143
0x141c4bf6d                                         8 payload reads through queue vtable+0x50
0x141c4c130  mov edx,[rax]                          the node index (one of the seven values)
0x141c4c135  CALL 0x141c648c0                       handler (.pdata 1c648c0..1c6499b), its only caller
0x141c648c0  cmp edx,-1                             -1 = no node; else node array [rcx+0x178]
             movzx edx,byte [r8+rcx] at [rcx+0x190]  node flags; test dl,0x20 / and dl,0x1f / cmp dl,0xc
0x141c64983  CALL 0x141dd9c60                       only caller of the node writer
0x141dd9c60  node+0x28 = (short)(int)f[0]; node+0x2a = (short)round(f[1])   f = the payload's float block;
             the same call stores the node's indices and vertices and sets bit 26 from byte f[3]
0x141c64988  mov rax,[rip+…]; 0x141c6498f mov byte [rax+0x1d8],1   gTerrainScene flag
             (TERRAIN_DISABLE_BAKE_LIMIT_THIS_FRAME, §ENGINE-TERRAIN-SCENE-GRAPH 3)
```

The jump table is **4-byte RVAs**, not 8-byte pointers: index `0x8f` is entry 143, and the RVA
`0x1c4bf6d` occurs exactly once in the image (at the table). The name-table entry is a pointer to the
string at `0x1451e6660`; `0x1451f1188` is the entry, not the string.

So the heights the engine culls and selects LOD with arrive together with the node mesh. **Open:** the
poster of opcode 0x8f — none of the 28 `MOV EDX,0x8f` sites (`BA 8F 00 00 00`) calls queue slot `0x30`
within 24 bytes; the 10 `MOV R8D,0x8f`, 80+ `MOV ECX,0x8f` and 4 stack-store sites were not inspected. Until the
poster is read, it is **not established** whether the floats are the shipped `MinYArray`/`MaxYArray` or are
computed from the mesh, and the viewer's vertex binning is not replaced. Note also that the handler sets the
bake-limit bypass on every node-data message, which answers part of "who sends 0x9b's effect at load".

**Poster search, 2026-11-07 (all negative; state the scan so it is not repeated):**

- 28 `BA 8F 00 00 00` sites: **0** with `call [reg+0x30]` (queue begin) within 48 bytes.
- 5 direct `call 0x141c36620` (`CMessageQueue::Begin`) sites in the whole image: **0** with `edx=0x8f`
  within 200 bytes.
- 50 code references to the command-stream root `0x1462d6d58` (`REX.W 8B` RIP-relative loads): **0**
  with `edx=0x8f` within 300 bytes.
- `ECX` / `R8D` / `R9D` immediate variants near a queue call (`FF /2 [reg+0x30]`, including the SIB
  form `FF 54 24 30`) or near `call 0x141c626a0`: **0**.
- No qword reference to the string `0x1451f1188` or to the name table `0x1451f0d10` (the entries are
  not plain absolute pointers).

So the opcode is either staged on the stack and loaded into `edx` later, or the message is posted by a
wrapper that takes the opcode as a parameter (the immediate then lives in that wrapper's caller). The
next search is that wrapper, or an instruction-aligned scan of `mov dword [rsp+…],0x8f`.

**Correction (2026-11-07):** the four "stack-store" sites the earlier pass listed are **byte-pattern
false positives**, not instructions. Capstone disassembly shows all four addresses
(`0x1447691d9`, `0x14478e642`, `0x144ac4de2`, `0x159479028`) fall inside a preceding instruction; none
is an instruction boundary. That lead is closed — do not chase it again.

**Cross-test with the game data (2026-11-07, second session).** For each node of level 0 the shipped
`MinYArray`/`MaxYArray` value was compared with the min/max of the same island's shipped
`Terrain/CoarseHeightMap` over the node's texels (both from one `rd3d.data`, extracted from the game's
archives with `SequenceCore --dump-island` + `--doc-save`; height decode = signed int16 × 1/256, the
engine's `0x141dd8730` / `DAT_14550d480 = 0x3b800000`, as `CoarseHeightSampler` ports it). Script:
`minycross.py` (session scratch). 372,736 nodes over 5 islands (`moderate_3rdparty06_01`, `moderate_dst_08`,
`moderate_l_01`, `colony01_l_04_river_01`, `colony02_l_01`):

| field | rule tested | exact | within 1 |
|---|---|---|---|
| `MinY` | truncate toward zero | 100.0 % (a handful +1 on `colony01_l_04_river_01`) | 100 % |
| `MinY` | floor | 35–67 % | 100 % |
| `MaxY` | round | 47–71 % | 100 % |
| `MaxY` | **ceil** | **99.8–100 %** | 100 % |

The engine writes the same two rules at run time: `141dd9df6 CVTTSS2SI` (truncate) for `MinY`, and
`141dd9e04 CALL 0x14499c1dc` for `MaxY`, which is **`ceilf`**, not a rounding: for |x| < 1 it returns
−0.0 (negative) or `[0x14550d868]` = 1.0 (positive); otherwise it clears the fraction bits
(`14499c236 MOV ECX,0x96` … `14499c245 AND EAX,EDX`) and adds 1.0 when the input was positive and had a
fraction (`14499c25a ADDSS`). `READER-NODE-TREE.md` calls it "round" — that is wrong.

So the shipped arrays are exactly the engine's node bounds of this island's height field (`MinY =
trunc(min)`, `MaxY = ceil(max)`, world units). Still open: whether the `0x8f` payload floats at run time
come from these arrays or from the mesh (the poster is not found); both give the same int16 bounds to
within one unit on the data tested.

**Backward trace toward the 0x8f poster (from the end to the start, static only — no breakpoints in the
render loop, `AGENTS.md`).**

| step | confirmed | evidence |
|---|---|---|
| end | `0x141dd9c60` stores node mesh + MinY/MaxY; only caller `0x141c648c0`; only caller `0x141c4c135` (case `0x8f`) | `refs`, `callargs`, jump table |
| mesh source | the `.tmc` mesh reader `0x141ddcbe0` (→ `0x141ddbe80` → `0x141e238b0` → `0x141ddecd0`) is reached only through the pointer slot `0x1451fa488` | `dossier 0x141ddcbe0` callers: one qword slot |
| its class | slot `0x1451fa488` = slot 5 (`+0x28`) of the vtable at **`0x1451fa460`**; that base is loaded by `LEA` at `0x141dd5b46` (in `CTerrainIslandCtor 0x141dd5980`), `0x141dd5ef7` (in `0x141dd5d20`), `0x141ddc544` (in `0x141ddc530`, 95 B) and `0x141ddc59d` (in `0x141ddc590`, 61 B) | `refs` on slots `0x1451fa428..0x1451fa488`, `.pdata` lookup |

| the object | **`CTerrainMeshClusterTree`**, a member of the island at **`island+0x148`**: `141dd5abf LEA R14,[RSI+0x148]`, base name string set from `0x145201d78` ("CTerrainMeshClusterTree", `141dd5b2d MOV R8D,0x17` / `141dd5b3d CALL 0x14004f460`), then `141dd5b4d MOV [R14],0x1451fa460` | `CTerrainIslandCtor 0x141dd5980` |
| its size and teardown | `0x141ddc530` = vtable slot 0, the **scalar deleting destructor** (`HeapFree(this, 0x80)` → object 0x80 B); `0x141ddc590` = the destructor body (resets to base vtable `0x1452a4d98`, frees the string at `+0x8` and the tree at `+0x28`); `0x141dd5d20` is the island-side teardown that runs it inline | `dossier` C + `141dd5ef7` |
| node mesh from the tree | `0x141dd9c60`, when the node has no mesh object (`node+0x18 == 0`), calls `0x141ddda30(island+0x148, x/cluster, z/cluster)`; `0x141ddda30` builds the node's mesh record from cluster data already in the tree (`141dddcbf CALL MemcpyBytes`) and does **not** call the `.tmc` reader slot | `dossier 0x141ddda30` |

| island load order | `CTerrainIsland::SerializeBinary 0x141dd6890`: `141dd6fd0 CALL 0x141de1aa0(island+0xf8, [island+0xa4], [island+0xa8])` (build node levels), `141dd6fdf CALL 0x141de37e0(island+0xf8, doc)` (level records; its parse arm `0x141de0c00` copies `MinYArray`/`MaxYArray` into `node+0x28/+0x2a`, `READER-NODE-TREE.md`), then `141dd6ff6 CALL 0x141ddc5d0(island+0x148, island)` (cluster tree set-up, not yet read) | `verify 0x141dd6890` |

| how mesh pages are loaded | the `.tmc` reader `0x141ddcbe0` is a **load-completion callback** (reads the file bytes from `request+0x38`, the page from `request+0x58`; `READER-TMC-MESH.md` §2), reached through `CTerrainMeshClusterTree` vtable slot `+0x28`. The request is `0x141dde030(page, x, y, level, immediate)` → path `<root>/meshes/<level>/<x>x<y>.tmc`. Its only 3 callers (`refs`): `0x141de2e1e` and `0x141de2f91` inside `CreateTerrainQuadNode` (`.pdata 1de252a..1de37a6`) — **on demand**, when the LOD walk reaches a node whose mesh is not ready — and `0x141ddce60` inside `0x141ddcd00` | `refs 0x141dde030`, `.pdata` |
| preload rule | `0x141ddcd00` sets the prefix `"/meshes/"` (`0x145201d60`) and, for every level `L` of the tree's level table (`page+0x48`, stride `0x28`), requests **every** page with `immediate = 1` when `(uint)((NodeSize << L) * UnitScale + 0.5) > 0x7f` (`island+0xac` NodeSize, `island+0xb0` UnitScale) **or** `L` is the last level | `dossier 0x141ddcd00` (decompiled; the comparison is to be confirmed at instruction level) |
| no direct caller of the reader slot | an instruction-aligned scan of all **8,706** `.pdata` functions in `0x141c00000..0x141f00000` found **0** `CALL [reg+0x28]` within 48 bytes of a `+0x148` operand — consistent with the reader being a load callback, not a direct call | `find_slot28.py` (session scratch) |

| every queue post in the main code | an instruction-aligned scan of **all 270,709** `.pdata` functions in `0x140001000..0x145000000` for `CALL [r+0x30]` (begin) → N × `CALL [r+0x38]` (append) → `CALL [r+0x40]` (submit) found **360** posts; 345 load a literal opcode (calibrated: `CutTree 0x1408d59c0` = `MOV EDX,0x76`, 2 appends). They include the session messages `0x7f..0x89`, `0x9f` and `0xa5/0xa6`, but **no** terrain data message (`0x8c..0x97`) and none with 8 appends | `find_posters.py` → `posters.tsv` (session scratch) |
| the 28 `MOV EDX,0x8f` sites | 26 in `.text` are instruction-aligned but none is a post (a library error reporter `0x144ac8ba0`, a script table near `0x1426…`, a `[RAX+0x160]` setter); the 2 in `.text1` (`0x14fe7594b`, `0x1560e4a82`) have no `.pdata` and sit in the **obfuscated** function `FUN_14fd659f0` (`XOR EDX,0x1b19eeff` / `XOR EDX,0xe38a26fd`, stack `NOT`/`RCR`/`ROL` chains) | `after_8f.py`, `disasm` |

**Conclusion (INFERRED, from the absence in 270,709 plain functions and the obfuscation seen in `.text1`):** the
terrain data messages are not posted by plain code with a literal opcode; the poster is most likely in the
protected `.text1` region, where opcodes are computed through obfuscated arithmetic. Static constant and
shape searches cannot reach it. **Next method: live read-only** (`ReadProcessMemory`, method 10) — read the
render queue buffers of a running session and decode the `0x8f` messages' payload float blocks, then
compare their MinY/MaxY with the island's shipped `MinYArray`/`MaxYArray`. That settles the open question
without finding the poster. The CMessageQueue vtable (`0x1451f1a60`, 11 slots) is
`0x141c361f0 0x141c36120 0x141c362b0 0x141c36300 0x141c36360 0x141c363d0 0x141c36620 0x141c36680 0x141c366e0 0x141c36720 0x141c367a0`.

So the shipped node heights **are** loaded into the engine's nodes when the island document is read
(CONFIRMED by the call order; the array-to-node copy is CONFIRMED in `READER-NODE-TREE.md` for the parse arm).
`0x8f` later rewrites the same two shorts from its payload; whether that payload carries the same values is
still the open poster question.

Corrected: the earlier hypothesis that `0x141ddc530`/`0x141ddc590` construct the object was wrong — both are
destructors; the object is built inline in `CTerrainIslandCtor`. **Next step:** who calls
`CTerrainMeshClusterTree` vtable `+0x28` (the `.tmc` read) — that is the load of the island's mesh clusters —
and from there, which game-side function posts `0x8f`.

**Live read-only check (2026-11-07, running Anno 1800, Old World session; method 10, no debugger, no writes).**
`live_nodes.py` read 7.5 GB of private RW memory with `ReadProcessMemory` and found 6,028,275 terrain node
records by their proven shape (0x30-byte records; key `+0x2c` = x | z<<11 | level<<22, consecutive within a
row; `MinY`/`MaxY` int16 at `+0x28`/`+0x2a`). A scratch tool read every shipped island's `rd3d.data` from
`maindata` (**300 of 301** carry `MinYArray`/`MaxYArray`; the exception is the `benchmark_island` fixture).
Each live table with varied heights was matched by its own (level, x, z) keys against all 300 islands:

| result | value |
|---|---|
| islands identified in memory | 59 (22 Old World `moderate_*`) |
| live nodes compared | 2,604,348 |
| nodes exactly equal to the shipped `MinY`/`MaxY` | **100.0000 %** (0 differ; 0 tables unmatched) |

**CONFIRMED (instructions + shipped data + live memory):** the engine's run-time node heights are exactly the
island's shipped `MinYArray`/`MaxYArray`. Whatever the `0x8f` payload carries, it leaves these values
unchanged on every node examined. The viewer now uses the same arrays (`TerrainNodeSelection`).

### 4.A′ Not reader gaps — the bytes are in the file, but their *meaning* is decided by engine code

These were first listed as reader gaps. A reader can only carry what the file contains, and for these the
file holds the raw value while the interpretation lives in the exe or in a shader that was not found.
They belong to §4.B (Ghidra), not to the reader.

| value | what the file holds | what is missing | where |
|---|---|---|---|
| `.rdm` packed vertex normal | the packed bytes | the decode divisor (255 vs 127 chosen by fit; UNKNOWN) | `Assets/RdmMesh.Attributes.cs:132,161` |
| `.rdm` mesh-instance record when count/stride do not fit | the record | how the engine treats it (`Materials[0]` assumed) | `Assets/RdmMesh.Instances.cs:78,84` |
| `.rdm` fields of unknown meaning | the fields | their meaning | `Assets/RdmMesh.cs:20` |
| placement `Direction` | one scalar | its yaw axis and sign | `PropModels.cs:827` |
| camera config `Pitch` | the XML value | the sign the binary reader applies | `App/ViewerApp.cs:50` |
| sea level | nothing (no file states an offset) | the engine's sea level (0 INFERRED) | `Terrain/TerrainBuilder.Colors.cs:47`, `NearPath.cs:89` |
| `.ctt` height normalisation | the page texels | the 256 equivalence (INFERRED) | `Terrain/TerrainHeightPages.Sampling.cs:70` |
| `.a7me` chunk list | the list | where the engine uses it (read, not consumed by the viewer) | log line `content a7me … the list is not consumed` |

### 4.B Exe gaps — the engine computes the value; the code is not reversed

| value | stand-in | where |
|---|---|---|
| `cUpscaleMipBias` (`constants.fxh:146`) | 0 | `Terrain.hlsl` baked branch |
| light direction producer; `LightBoundToCamera` azimuth | measured live rule, view azimuth −75.55° | `Rendering/Dx12Viewer.cs:248`, `Dx12Viewer.Frame.cs:68` |
| sun disc `state+0x868/0x86c/0x870` | measured live 0.99639 / 283.624 | `Environment/SkyAtmosphere.cs:77-79` |
| `cScatteringFactor`, `cScatteringIntensity`, `cScatteringStart` | 1/far, graph×variance | `Environment/SkyAtmosphere.Report.cs:15-26` |
| `cDayNight`, `cTimeOfDay`, `cMtxSkyRotDay/Night` | neutral day, identity | same; `SkyPass` |
| eye-adaptation gate `[CPostEffectManager+0x330]` | off | `Dx12Viewer.PostEffects.cs:56` |
| `g_ColorInput` format | R16G16B16A16_FLOAT | `Dx12Viewer.PostEffects.cs:386` |
| shadow partitions, map format, projection, depth range, caster state | 1 partition, D32, geometry AABB, raw ortho, opaque state | `Passes/ShadowPass.Gpu.cs:53-61` |
| water `cUVScale`, `cUVOffset`, `cDisplacementScale`, `cWaveTime` | waves not sampled | `Environment/Water.cs:111` |
| prop `positionY_OS` producer | 0 | `PropModels.cs:940-941` |
| camera eye-raise against terrain (`MinFromHeight`, `MinTerrainDistance` are shipped) | no clamp | `App/ViewerApp.cs:53` |
| camera zoom easing curve | 99 % in `ZoomDuration` | `Window/Camera.cs:111` |
| engine default for an absent `<DIFFUSE_ENABLED>` | 1 | `ObjectConfig.cs:316` |
| terrain LOD `cam+0x3c` | the view pitch (INFERRED from live reads) | `TerrainNodeSelection.cs:112` |
| bake target id 6 format; bake queue order | R8G8B8A8; nearest first | `TerrainBakeTargets.cs:58`, `TerrainBakePool.cs:51` |
| MSAA mode order; adapter index meaning; quality index order | INFERRED orders | `Dx12Viewer.cs:160,183,190`, `EngineAdapter.cs:11`, `EngineQualitySettings.cs:213` |
| `<SkyBoxPath>` → `cCloudBoxSparse`; what binds `cCloudBoxDense` | INFERRED pairing; UNKNOWN | `SkyPass.cs:243,264` |
| sky sphere generator | 48×24 UV sphere | `Passes/SkySphereMesh.cs` |

### 4.C Features not implemented — nothing is substituted, the content is simply not drawn

Cloth, skinning/animation, particles, audio, prop-set scatter (vegetation, flowers), FFT water, refraction,
the sky and prop/model passes of the ocean reflection, cut-out volumes, start-invisible sequences, night
glow, Plant wind and air quality, parallax and self-shadowing.

### 4.D Viewer constructions still in the code — no game source; candidates for removal or replacement

| construction | where | note |
|---|---|---|
| near terrain grid with a 600,000-vertex budget | **removed 2026-11-08** | it had no caller; `BuildNearPath` keeps the shipped topology and applies `terrain.fxh:733-745` |
| water quad unbounded to the far plane; the shelf fade was **removed 2026-11-08** | `Passes/WaterPass.cs` | the engine ocean is unbounded |
| shadow map cache and geometry-AABB fit | `Dx12Viewer.Frame.cs:279`, `ShadowPass.Gpu.cs:55` | — |
| screenshot fit distance; camera start state, `PitchLimit` fallback, orbit sensitivity, zoom step, damping, 2-unit radius floor | `App/ViewerApp.cs:34`, `Window/Camera.cs:26-40,168,224` | input feel; `PitchLimit` is also the fallback when a preset omits `MinPitch`/`MaxPitch` |
| bake slices RGBA8 ×2 at 512² (engine: BC1/BC4 ×4, height/spec at 256² with 2 levels) | `Passes/TerrainBakeTargets.cs`, `Dx12Viewer.Terrain.cs` | — |
| cliff normal in world space with the (X, Z, Y) frame; terrain normals without the mesh TBN | `TerrainMaterialColors.SlopeLayers.cs:64`, `TerrainBuilder.Colors.cs:76` | — |
| zero-length `.rdm` normal → +Y | `Assets/RdmMesh.Attributes.cs:86` | — |
| prop without `<Material>` → neutral white, opaque, single-sided | `PropModels.cs:310,811` | — |
| wave period `sqrt(2πL/9.81)` | `Terrain/TerrainBuilder.Ambient.cs:157` | log provenance only; not used by any pass |
| software rasterizer clear colour and YCC constants | `Rendering/SoftwareRasterizer.cs:38,237` | the fallback path only |
| height-page cache kept for the whole load; transfer batch cap = ¼ of physical memory | `TerrainHeightPages.Cache.cs:5`, `Dx12Viewer.cs:1021` | speed only, no picture effect |

## 5. The 126 literals that occur in no shipped shader

All were read. They fall into:

| kind | count (approx.) | examples | verdict |
|---|---:|---|---|
| line-number comments citing the shipped `.fx` (`// :141`) | ~60 | `Shaders/Post.hlsl`, `Shaders/Prop.hlsl` | citations, not values |
| file-format offsets and enum values | ~25 | DDS header 104/108/112/148, fourCC 113, PE optional header 112, `Shader4ComponentMapping = 5768` | format constants |
| exe `.rdata` values cited in a doc comment above the scan window | ~5 | `DecalDetailDistanceScale 240` (`DAT_14550de54`), `2,304,000` (`0x14550e010`), `425,984` | sourced |
| live-measured values | 3 | 0.99639, 283.624, −75.55 | §4.B |
| viewer constructions | ~10 | camera constants, 9.81, software rasterizer | §4.D |
| UI and logging (overlay, menus, window size, console) | rest | — | not rendering |

## 6. What to do next (owner per line)

1. **Reader (deepseek):** §4.A — read `MinYArray`/`MaxYArray`/`HasMeshArray` from `rd3d.data` for every
   level, check them on all 301 islands, and hand them to the node selection instead of the vertex binning.
2. **Ghidra:** §4.A′ and §4.B — first `0x141dd9c60` (does the engine keep the shipped `MinY`/`MaxY` or
   recompute them), then `cUpscaleMipBias` and the `cLgtDirection` producer (both change the whole frame),
   then the `.rdm` normal decode.
3. **Viewer:** after 1 and 2, remove the §4.D constructions one at a time, each with a population run.
4. **Population gate** for §2: reader audit, `--dump-props`, one frame per island, one render per world
   size, then `omission_baseline.py compare` against the 2026-11-07 baseline.
