# Anno 1800 — vegetation

Game: 1800        Topic: vegetation
Status: current
Sources: `ghproj_session`
Last verified: 2026-11-14 (newest source: `audit/DELIVERY-GRASS-2026-11-14.md`); generated-prop placement (2026-11-27) lives in the primary below
Supersedes: `anno1800/engine/ENGINE-VEGETATION-CROSSGAME.md`, `anno1800/engine/ENGINE-VEGETATION.md`,        Superseded by: -
`anno1800/island/ENGINE-VEGETATION-IMPL.md`, `anno1800/scene/CBPROPGENERATE-RECOVERY-2026-11-12.md`,
`anno1800/scene/VEGETATION-SCATTER-2026-11-12.md`, `audit/DELIVERY-GRASS-2026-11-14.md`,
`audit/DELIVERY-VEGETATION-2026-11-12.md`
Primary elsewhere: `anno1800/scene/GENERATED-PROP-PLACEMENT-2026-11-27.md` (the CPU step after `prop_generate.fx`,
`FUN_141f02fa0` — pick/scale/yaw/palette hash; linked, not duplicated). Prop pixel shading in general:
`ANNO1800-12-PROPS-RENDER.md`. Terrain tint atlas: `ANNO1800-10-TERRAIN-MATERIALS-BAKE-TINT.md`. Graphics tiers:
`ANNO1800-17-GRAPHICS-SETTINGS.md`. Cloud shadows: `ANNO1800-15-SHADOWS.md`. Command stream: `ANNO1800-08-LOAD-SEQUENCE-STREAMING.md`.
Ledger rows: none yet — proposed rows in §Z

Everything here is **Anno 1800** unless a line says "Anno 117" (those point at `docs/anno117/`). Labels:
**CONFIRMED** (address + instruction, shipped `file:line`, or data counts), **INFERRED**, **OPEN**, **NOT FOUND**.
Labels were carried from the sources, not upgraded. Ghidra projects used by the sources: `ghproj_session`
(272,473 functions), `ghproj_cfg`, `ghproj_props` (clone of `ghproj_anim`); exe SHA-256
`c323fd6be31bef2cfd30a80cc6585818ba01e99799dc48e47862ab5a150da1e7`; corpus dumps `named.c`, `renderer.c` in
`%TEMP%\opencode\annore\corpus\` (`renderer.c` numbers below are lines in that dump).

## 0. Section map

| source § | → here |
|---|---|
| ENGINE-VEGETATION §0 summary | §1 |
| ENGINE-VEGETATION §1.1–1.5 (prop_sets chain, layers, name → set) | §2 |
| VEGETATION-SCATTER §0, §1, §2, §3 | §2 (document facts, reader, message `0x7d`) |
| ENGINE-VEGETATION §2 (instance data) | §3 |
| VEGETATION-SCATTER §4 (`prop_generate.fx` algorithm) | §4.1 |
| CBPROPGENERATE §0–§3 (cbuffer, call chain, fields, density MRT, `cbPropTerrainConstants`) | §4.2–§4.6 |
| CBPROPGENERATE §4 (derivable table) | §4.7 |
| CBPROPGENERATE §6 (scans), §7 (reproduce) | §4.8 |
| CBPROPGENERATE §5, VEGETATION-SCATTER §6 (unknowns) | §O; the ones closed by the primary doc in §C |
| VEGETATION-SCATTER §5 (capture, `UnpackPropColor`) | §5 |
| ENGINE-VEGETATION §3.1–3.5 (settings block, fade, LOD, radius, cluster) | §6.1–§6.5 |
| ENGINE-VEGETATION-IMPL status note, §A.1–A.9 (dither fade, `cPropFadeType`) | §6.6–§6.11 |
| ENGINE-VEGETATION §4, §5 (layers, viewer changes) | §6.12 |
| ENGINE-VEGETATION-IMPL §0 (packed-normal divisor 255) | §7.1 |
| ENGINE-VEGETATION-IMPL §B.1–B.6 (shading of the vegetation families) | §7.2–§7.7 |
| ENGINE-VEGETATION-CROSSGAME §0–§5 (1800 vs 117) | §8 |
| DELIVERY-VEGETATION §1–§9 (cloud-shadow ×3 root cause, inventory, frames) | §9 |
| VEGETATION-SCATTER §7–§9 (viewer, gates, reproduce) | §10.1 |
| DELIVERY-GRASS §0–§7 (`prop_grass`) | §10.2 |
| ENGINE-VEGETATION §6, IMPL A.9/B.7, CROSSGAME §6, DELIVERY-* open items | §O |
| ENGINE-VEGETATION §7, IMPL evidence index + reproduce | §11 |
| detail tokens carried verbatim (DXGI table, scan patterns, file lists) | §12 |

## 1. Summary

1. **The forest is data, not a runtime scatter** (CONFIRMED). Every tree on an island is a `PropGrid` record in the
   island document (`FileNames[i]` + `Instances[j]`), read by `IslandSceneLoader.ReadPropGrid`. `prop_sets.xml` is the
   palette for the **ground-cover scatter** (grass, bushes) and regrowth; it names **no tree**.
2. **The ground-cover scatter is a GPU compute pass** (`data/shaders/fx/prop_generate.fx`, CONFIRMED) whose constant
   block `cbPropGenerate` is filled from shipped data plus one live setting (the Object quality factor
   `CEngineSettings+0x8c`), §4. The CPU step that turns generated positions into instances is a deterministic hash
   (`FUN_141f02fa0`, primary doc) — no unseeded random draw.
3. **The distance fade is a CPU per-instance alpha plus a shader dither** (`DitheredClip`), §6. Which prop types get
   `PropFadeDistanceMultiplier` was corrected on the instructions on 2026-11-13 (§6.3, §C row C1).
4. **The 2026-11-12 "pale vegetation" was a sun ×3** from an unwritten `cbShadow` cloud-shadow block (§9).
5. **Grass draws on the shipped `prop_grass` effect** since 2026-11-14 (§10.2).

## 2. Prop sets: `VegetationPropSetName` → `CPropSets` → layers → props

### 2.1 Reader functions (CONFIRMED)

| address | role | proof |
|---|---|---|
| `0x141e029a0` | `CPropSets` document reader/serializer (vtable `0x1451fa158` slot 6) | `renderer.c` 331510–331511: `FUN_14008c250(auStack_428,"PropSets",0)` and `"GroundTypes"` must both succeed; also 331573, 331868. Strings `<PropSets>` `0x145202b88`, `<GroundTypes>` `0x145202b78`, `<PropSet>` `0x145202b70` |
| `0x141e038a0` | `CPropSets::Find(name)` | `renderer.c` 332060–332101 (332070–332101 body): `std::map` lower_bound over `param_1+0x58`, returns `node+8` |
| `0x141e03c50` | `CPropSet::Load` (`.pdata` `0x141e03c50..0x141e03da7`) | `FUN_1443d8d00(puVar8,"PropSet",uVar20)` selects the child; `FUN_140077b40(param_2,&DAT_145050348,param_1)` reads `<Name>` → `+0x00`; loop over `PTR_s_Large_1451fa138`, 3 entries, `FUN_141e03a00` per layer, `lVar7 + 0x30` stride |
| `0x141e03a00` | layer (section) reader | `renderer.c` 332147–332151; then every child named `Prop` (immediate `0x1450d6210`, length-4 compare at `0x141e03a54`) |
| `0x141e03950` | one prop entry, stride **0x60** | `renderer.c` 332111–332117 |
| `0x141e94360` | resolves `FileName` → `.prp` (`Prop+0x20`) over three consecutive `vector<Prop>` (`plVar8 + 0xf`, `+0x15`, `+0x1b` → Large/Medium/Small, loop ends at `plVar8 + 0x1e`), skipping `L"test_data"` | `*(undefined8 *)(lVar10 + 0x20) = FUN_141e91ed0(param_1,lVar10)` |
| `0x141e91ed0` | `.prp` loader by name | 12 callers incl. `0x141eff420`, `0x141e94360` |

GroundTypes: `0x141e029a0` compares each child with the ten characters `GroundType` (`0x1451f5dc8`) and appends its
`<Name>` to the string vector at `document+0x40` (`0x141e03251 CALL 0x1401f3d80` with `RCX = [R14+0x40]`, then
`0x141e0323e ADD qword ptr [R14+0x48], 0x20`), then reads one `CPropSet` per `<PropSet>` (`0x141e03444 CALL 0x141e03c50`).

`ptrstr 0x1451fa138`: `[0] 0x1451fa138 -> "Large"`, `[1] 0x1451fa140 -> "Medium"`, `[2] 0x1451fa148 -> "Small"`
(the strings themselves at `0x14520293c`, `0x145054de0`, `0x145202998`). So
`CPropSet = { std::string Name @0x00; Layer Large @0x20; Medium @0x50; Small @0x80 }`, stride `0x30`. Two independent
facts agree on stride 0x60 and three layers (`0x141e94360` loop and the pointer table).

Layer record (`0x141e03a00`, `FUN_140090960(param_2,…)` float reader):

| off | field (string) | `renderer.c` |
|---|---|---|
| +0x00 | `Radius` (`hex 0x1450b8fd0`; `FUN_140090960(param_2,&DAT_1450b8fd0,param_1,param_4,0)`) | 332147 |
| +0x04 | `ThresholdMin` (`0x145202988`) | 332148 |
| +0x08 | `ThresholdMax` (`0x145202978`) | 332149 |
| +0x0c | `VegetateThresholdMin` (`0x1452029b8`) | 332150 |
| +0x10 | `VegetateThresholdMax` (`0x1452029a0`) | 332151 |
| +0x18.. | `std::vector<Prop>` (begin/end/cap) | |

Prop record (`0x141e03950`, stride 0x60):

| off | field | reader | `renderer.c` |
|---|---|---|---|
| +0x00 | `FileName` (`0x145050f88`) std::string, 0x20 bytes | `FUN_140077c70` | 332111 |
| +0x20 | resolved `.prp` pointer | `0x141e94360` | |
| +0x28 | `GroundType` (`0x1451f5dc8`) std::string | `FUN_140077b40` | 332112 |
| +0x4c | `Probability` (`0x145112ba8`) int | `FUN_1400903e0` (not the float reader); shipped values are integers | 332113 |
| +0x50 | `MinScaleFactor` (`0x145202968`) | `FUN_140090960` | 332114 |
| +0x54 | `MaxScaleFactor` (`0x145202958`) | `FUN_140090960` | 332115 |
| +0x58 | `AdaptTerrainHeight` (`0x1451ea018`) bool | `FUN_140077d90` | 332116 |
| +0x59 | `Vegetate` (`0x145202948`) bool | `FUN_140077d90` | 332117 |

**Absent versus zero** (CONFIRMED): every reader call takes a default, so an omitted field becomes the default. The
viewer (`PropSetDocument.cs`) keeps `null` and reports counts; the two bools default to `0`, which is the engine's
answer, so they are plain `false`.

### 2.2 The shipped document (CONFIRMED, data counts)

`data/config/engine/prop_sets/prop_sets.xml` (abbreviated `</>` dialect) ships in **nine** archives (data0 21,864 B …
data25 **61,715 B**, the highest order, which the index resolves; data0 lacks the `Medium` sections). The data25 copy:

| fact | value |
|---|---:|
| `<PropSet>` | 12 — `Default`, `Moderate`, `Colony`, `Arctic`, `Colony02`, `DLC10_Scenario02`, `Debug`, `ls_si_test_01`, `ls_sb_test_01`, `ls_ni_test_01`, `ls_ni_si_combined_test_01`, `None` |
| `<GroundTypes>` | 15 — `All`, `None`, `Grass`, `Bushes`, `Bigbushes`, `Soil`, `Sand`, `Rock`, `Pebble`, `GrassDry`, `GrassDryHigher`, `GrassDryBushes`, `GrassGreen`, `GrassGreenHigher`, `GrassGreenBushes` (engine index order) |
| `<Prop>` | 227, all `<AdaptTerrainHeight>1</>`, 28 `<Vegetate>1</>`, 22 empty `<GroundType>`, 16 without a complete Min/MaxScaleFactor pair |
| distinct `<FileName>` | 68, of which 22 `test_data\…` (not installed): 46 shipped `.prp` |
| prop ground types | Grass 54, GrassDryBushes 29, Bigbushes 26, (empty) 22, GrassGreenBushes 21, Bushes 20, GrassDry 19, All 15, GrassDryHigher 9, GrassGreen 5, Soil 4, GrassGreenHigher 3 |

Layer values (2026-11-07 measurement; `Moderate` is the set the Old World islands select):

| PropSet | Layer | Radius | ThresholdMin | ThresholdMax | props | ground types used |
|---|---|---|---|---|---|---|
| `Default` / `Moderate` | Large | 0.7 | 100 | 250 | 7 | Grass 12, Bushes 5, Bigbushes 6 |
| | Medium | 1.0 | 50 | 70 | 6 | |
| | Small | 0.8 | 0 | 10 | 10 | |
| `Colony` | Large | 0.7 | 100 | 250 | 10 | Bigbushes 13, Bushes 9, Grass 9 |
| | Medium | 1.0 | 1 | 80 | 10 | |
| | Small | 0.8 | 0 | 10 | 11 | |
| `Debug` | Large | 0.6 | 80 | 250 | 5 | Grass/Soil/Sand/Rock/Pebble 3 each |
| | Medium | 0.4 | 50 | 70 | 5 | |
| | Small | 1.0 | 0 | 10 | 5 | |
| `None` | — | — | — | — | 0 | the "no vegetation" switch |

`VegetateThresholdMin/Max` are read by the binary but absent from every shipped set (so they stay 0, §4.4).
Example `<Prop>`: `<FileName>data\…\grass_moderate_02.prp</><GroundType>Grass</><Probability>50</><MinScaleFactor>0.6</><MaxScaleFactor>0.8</><AdaptTerrainHeight>1</>`.

`prop_sets.xml` names only grass/bushes (`vegetation/grass` 10–12 files, `vegetation/bushes` 13–25 files). Trees ship
under `data/graphics/props/terrain_props/vegetation/trees/...` (88 `tree_*.prp` in `colony01_m_06`), beside
`vegetation/grass`, `vegetation/bushes`, `vegetation/water`. `docs/anno1800/island/PROP-MODELS.md` measured one island
at **1,848 `PropGrid/Instances`, 99 distinct `PropGrid/FileNames`** (incl. `tree_moderate_var05_02_lod0.rdm`,
`tree_city_cypress_01_lod0.rdm`).

### 2.3 Name → set at island time (CONFIRMED)

`gamedata.data` `GameSessionManager/SessionSettings/VegetationPropSetName` (string `0x145150d40`) is read at
`0x141171990`:

```
141171bc3: MOVUPS XMM0,xmmword ptr [0x145150d40]     ; "VegetationPropSetNam"
141171bcd: MOV    ECX,dword ptr  [0x145150d50]       ; "e"
141171bd6: MOVZX  ECX,byte ptr  [0x145150d54]        ; NUL  -> 21-byte std::string
141171f67: MOVUPS XMM0,xmmword ptr [0x145150d40]     ; second construction site
```

used as a lookup key (`FUN_1443d8d00` bounded compares, 3 call sites). The viewer reads it in
`IslandSceneLoader.ReadVegetation`. The set is bound through the render-message queue:

```
opcode 0x7d  PROPGRID_ASSIGN_PROPSET      name table 0x1451f0d10[125] = 0x1451e5e08
  dispatcher 0x141c53648 + 125*4 = 0x141c4b34f (case body inside 0x141c46150)
  payload (char* set name, int32 a, int32 b)            0x141c4b357-0x141c4b3f6
  -> 0x141c62d70  finds the chunk view record whose +0xf8[0] == a, then FUN_141eff7d0(*(longlong *)(lVar5 + 0x88),param_2)
  -> 0x141eff7d0  FUN_141e038a0(document, name) (map at document+0x58); stores the CPropSet* on the layer record
                  (*(longlong **)(lVar8 + 0x48) = puVar6); for every terrain material record
                  ([view+0x10]+0x80 -> object +0x2d8..+0x2e0, stride 0x120, ground-type string +0xb0) finds the
                  string's index in the document+0x40 GroundTypes vector and appends it to the record's vector<int> at +0x50.
```

Fallback: `0x141dbe330` calls `FUN_141eff7d0(*(undefined8 *)(param_1 + 0x88),&DAT_14506b408, **(undefined4 **)(uStack_118 + 0xf8))`
with `hex 0x14506b408` = `"Default"`, only when the island chunk's `+0x110` is 0 (the island names no set); otherwise it
installs the island's containers via `FUN_141eff420(*(param_1 + 0x88), *(uStack_118 + 0x110), *(uStack_118 + 0xf8) + 0x30)`.

The ground-type link is a **name match**: the material set's `<Material><GroundType>` (e.g.
`<Material><ID>11</><Type>0</><FileName>…</><Repetition>4.000000</><AlphaSharpness>5.000000</><GroundType>Bushes</><ObjectFileName></>`)
against the prop's `<GroundType>`, both from the 15-entry vocabulary. `IslandMaterial.GroundType` already reads it.
Corpus: 301/301 islands, every ground type a selected set uses is declared by a material of that island's set —
**0 unmatched pairs**.

## 3. Instance containers (CONFIRMED)

`0x141eff420` installs an island's prop containers (`plVar6`; `renderer.c` 141eff420..141eff7c1):

| off | content | proof |
|---|---|---|
| `+0x18`/`+0x20` | vector of 0x20-byte `FileName` strings, count `(end-begin)>>5` | `uVar13 = plVar6[4] - plVar6[3] >> 5;` then `FUN_141e91ed0(..., uVar11*0x20 + plVar6[3])` |
| `+0x30`/`+0x38` | loaded `.prp` pointers, same count | `*(undefined8 *)(plVar6[6] + uVar11 * 8) = uVar10;` |
| `+0x00`/`+0x08` | instances, stride **0x58** | `lVar16 += 0x58`, `pfVar15 += 0x16` (22 floats) |
| `+0x48`/`+0x50` | instances, stride **0x40** | `lVar16 += 0x40`, `pfVar15 += 0x10` |

Per instance: position `+0x20`, quaternion `+0x2c`, transformed by the island matrix (`param_3+0x14..0x28`). The island
holds the container vector at `+0x220` (`*(param_1 + 0x228)`, `*(param_1 + 0x230)`), `+0x238` = running instance count.
Maps 1:1 to `PropGrid/Instances/None/{Index,Position,Rotation,Scale,Color}` →
`IslandPropInstance(FileIndex, Position, Rotation, Scale, Color)`.

## 4. The ground-cover scatter: `prop_generate.fx` and `cbPropGenerate`

### 4.1 The algorithm, from the shipped shader (CONFIRMED, `data/shaders/fx/prop_generate.fx`; copy in `reference/shaders/1800/`)

Six techniques, selected by **index** (0 `PropDensityDefault`, 1 `PropDensityVegetate`, 2 `PropDensityBlurH`,
3 `PropDensityBlurV`, 4 `PropGenerateInit`, 5 `PropGenerateObjects` = `csPropGenerateExecute`).

1. **Density map.** One quad per *static prop object* at its world position, radius
   `cStaticPropObjectInstanceData[i].z`, writes `r = 1 - dist/radius`, `g = 1` (`vsPropDensity:102-121`,
   `psPropDensity:125-139`) with `ONE_ON_ONE_RGBA_BLEND_STATES(0)` ("Sum up gradient values", `prop_generate.fx:468`)
   into `RTT_PROP_DENSITY_MAP` — both channels accumulate and saturate at 1 on a `unorm` target. Then a 7-tap (or 18-tap)
   blur; `r` from the blurred copy, `g` from the unblurred one (`:261`).
2. **Vegetate pass.** `csPropDensityVegetate:143-162` writes
   `max(existing, (SampleVegetateMask(p), SampleVegetateMask(p) > 0 ? 1 : 0))`.
3. **Candidate lattice.** `csPropGenerateExecute:275-325`: hexagonal lattice with spacing `cHexagonOffset` (WS), first
   centre `startIndex*cHexagonOffset + cCircleRadius`, every second row shifted by `cCircleRadius` (`:303-309`), bounded
   by `cChunkRectMin/Max` and `cCircleCount`; outside the chunk rect dropped.
4. **Density band.** `density = sample(r) * sample(g)` (`:336`); kept only when `ThresholdMin <= density <= ThresholdMax`
   (`:345`); the `VegetateThreshold*` pair replaces it when `SampleVegetateMask(p) > 0.7` (`:339-342`).
   `SampleVegetateMask` is `cTerrainVegetateMask` (`include/functions_terrain.fxh:196-201`), also used by the terrain
   halo blend (`fx/terrain.fxh:1326-1371`).
5. **Water and slope.** Height at the centre and ±`cCircleRadius` on both axes; any under `minHeight = 0` rejects
   (`:350-365`); slope `100/cCircleRadius * |h_side - h_centre|` > **35** rejects (`:367-390`).
6. **Material.** `positionWS.y = hc`; object-space material-map read with `cMatIDBlockSize`; dominant material from
   `cMaterials[MAX_NUM_MATERIAL_CONSTANTS]` (32 ids) via `GetMaterialCoverageInfo`/`GetCoverageFromInfo` (`:403-445`).
7. **Output.** `GeneratedProp { uint Type; float3 Position; uint Material; }` appended through
   `InterlockedAdd(cGeneratedProps[0].Type, 1, idx)` (`:447-454`); `Type` 0/1 from the vegetate mask; `Material` is the
   **slot index** in `cMaterials`, not the material id.

The pass never touches a `.prp`, `<Probability>`, scale or colour. The pick/scale/yaw/palette step is the CPU consumer
`FUN_141f02fa0` — **see the primary `scene/GENERATED-PROP-PLACEMENT-2026-11-27.md`** (record cap `0x17f`, 4-round
`TeaRand((int)x,(int)z)`, footprint `free/total ≥ 0.33`, scale `(1, lerp(Min,Max,t), 1)`, yaw `−t·2π`, palette
`hash & 0xf`).

### 4.2 `cbPropGenerate` — the 72-byte (0x48) block (CONFIRMED unless marked)

HLSL packing of `prop_generate.fx:38-52`; the C++ side keeps the same layout inside `CPropManager` at **`+0x310`** and
`memcpy`s it (upload `FUN_141f1cd50`, 0x48 bytes from arg2+0x30).

| shader field | cb off | manager off | writer | value | source |
|---|---:|---:|---|---|---|
| `cTerrainSize` | 0x00 | +0x310 | `141e954ed MOVUPS [RBP+0x310],XMM3` | `(W, H, 1/W, 1/H)` | shipped island world size (WS) |
| `cChunkRectMin` | 0x10 | +0x320 | `141e95599 MOVSD [RBP+0x320],XMM0` | `(chunkX·8, chunkZ·8)` | shipped + chunk grid |
| `cChunkRectMax` | 0x18 | +0x328 | `141e955a9 MOVSD [RBP+0x328],XMM1` | `min + 8` | ditto |
| `cMatIDBlockSize` | 0x20 | +0x330 | `141e955b1 MOV EAX,[R13+0xbc]` / `141e955b8 MOV [RBP+0x330],EAX` | block size | shipped `Terrain/MaterialIDBlockSize`; field identity **INFERRED** (§4.3e) |
| `cCircleRadius` | 0x24 | +0x334 | `141e95504 MULSS XMM7,[RAX]`; `141e955be MOVSS [RBP+0x334],XMM7` | `CEngineSettings[0x8c] · <Radius>` | **runtime setting** × shipped `<Radius>` |
| `cCircleCount` | 0x28 | +0x338 | `141e955e6 MOV [RBP+0x338],RAX` | `(ceil(Δx/2r)+1, ceil(Δz/(0.75√3 r))+1)` | computed |
| `cHexagonOffset` | 0x30 | +0x340 | `141e955c6 MOVSS [RBP+0x340],XMM8`; `141e955cf MOVSS [RBP+0x344],XMM6` | `(2r, 0.75·√3·r)` | computed |
| `cThresholdMin` | 0x38 | +0x348 | `141e955f5 MOVSS XMM0,[RAX+4]` → `141e955fe` | `<ThresholdMin>/255` | `prop_sets.xml` |
| `cThresholdMax` | 0x3c | +0x34c | `141e95606 MOVSS XMM0,[RAX+8]` → `141e9560f` | `<ThresholdMax>/255` | ditto |
| `cVegetateThresholdMin` | 0x40 | +0x350 | `141e95617 MOVSS XMM1,[RAX+0xc]` → `141e95620` | `/255` | ditto |
| `cVegetateThresholdMax` | 0x44 | +0x354 | `141e95628 MOVSS XMM0,[RAX+0x10]` → `141e95631` | `/255` | ditto |

`RAX` in the threshold rows is `param_6`, the `CPropSet` section record (`set + 0x20 + i*0x30`). `255.0` is `0x14550de68`
(`ghidra.ps1 const 14550de68`). Normalised bands: Large 100/250 → `[0.3922, 0.9804]`, Medium 50/70 → `[0.1961, 0.2745]`,
Small 0/10 → `[0, 0.0392]` (density is a `unorm` RG pair, `prop_generate.fx:55-56`).

### 4.3 Call chain and fields (CONFIRMED)

The scatter runs **per chunk, per section**:

```
island prop tick            FUN_141efd4a0(uint* propGrid)                    (0x141efd4a0)
  for each chunk flagged in its 0x18-byte chunk record (+0x10 bit 1)
    FUN_141f028c0(propGrid, chunkX, chunkZ, chunkRecord)                      (0x141f028c0)
      cell   = (float)(uint)propGrid[2]                      ; = 8.0
      min    = (chunkX*cell, chunkZ*cell);  max = min + cell
      chunkObj = FUN_141dccad0(islandMatMap, centre)          ; 8-unit cell lookup
      FUN_141e945b0(mapNode, chunkObj)                        ; upload cbPropTerrainConstants
      FUN_141e949c0(?, &staticPropList, &min, &max)           ; density MRT (techniques 0..3)
      for section i = 0..2:  set + 0x20 + i*0x30
        if (<Radius> > 0 && section has props)
          FUN_141e952a0(?, &out, &min, &max, &centre, section) ; cbPropGenerate + techniques 4,5
```

`FUN_141e952a0` body `141e952a0..141e957a0` (generate), `FUN_141e949c0` `141e949c0..141e952a0` (density); both upload
the same constants, so the density pass also sees `cChunkRectMin/Max` (`vsPropDensity`, `prop_generate.fx:109-115`).
The grid is created by `FUN_141dbe800` (island terrain setup) at `island+0x88`, initialised by `FUN_141efce70`.

**(a) `cTerrainSize`** = island world size:

```
141e95493  MOV EAX,dword ptr [RBX + 0x8]     ; island+0x80 object: size X
141e954a7  CVTSI2SS XMM3,RAX
141e954ac  MOV EAX,dword ptr [RBX + 0xc]     ; size Z
141e954af  CVTSI2SS XMM0,RAX
141e954bb  DIVSS XMM1,XMM3                   ; 1/X   (XMM1 = 1.0, 0x14550d868)
141e954d7  DIVSS XMM2,XMM0                   ; 1/Z
141e954ed  MOVUPS [RBP+0x310],XMM3
```

written by `FUN_141dbe800` with the divisibility test:

```
141dbe8bd  MOV EAX,R14D ; 141dbe8c0 OR EAX,EBP ; 141dbe8c2 TEST AL,0x7 ; 141dbe8c4 JNZ 0x141dbe8d2  (fail: not a multiple of 8)
141dbe8c6  MOV [RBX],RSI ; 141dbe8c9 MOV [RBX+0x8],R14D (sizeX) ; 141dbe8cd MOV [RBX+0xc],EBP (sizeZ) ; 141dbe8dd MOV [RSI+0x80],RBX
```

`param_2/param_3` are `WorldSizeX/WorldSizeY` of `ProcessSessionCreateTerrain` `0x141c63620` (`141c63641 MOV R15D,R8D`,
`141c63644 MOV R12D,EDX`, `141c63842 MOV EDX,R12D`/`141c6383f MOV R8D,R15D` → `141c63848 CALL 0x141dbe800`), the
`0x81` payload (`docs/anno1800/readers/READER-COMMAND-STREAM.md` §7). Unit = WS, three checks: `SampleVegetateMask`
uses `positionWS.xz * cTerrainSize.zw` (`functions_terrain.fxh:196-201`); `FUN_141efce70` derives chunks as
`WorldSize >> 3` (128 WS → 16×16; `GridWidth` 8192 would give 1024² chunks, ~25 MB); and `GridWidth × UnitScale = MapSize`
(`docs/anno117/04-ISLANDS.md` §6.3, 35/35 — an Anno 117 cross-check) with `MapSize` a multiple of 8. Grid allocated by
`FUN_141efc6c0` (call at `0x141dbe9a4`). Example `W = H = 128` for `GridWidth 4096, UnitScale 0.03125`
(`docs/anno1800/audit/AUDIT-MATERIALS.md:159`).

**(b) `cChunkRectMin/Max`** — `FUN_141efce70` (recovered with `--create`): `*propGrid = sizeX >> 3`,
`propGrid[1] = sizeZ >> 3`, `propGrid[2] = 8`, `*(propGrid + 0x10) = island`. `FUN_141f028c0`:
`141f02923 MOV EAX,[RCX+0x8]`, `141f0293e CVTSI2SS`, `141f0294b MULSS XMM11,XMM0`, `141f02950 MULSS XMM9,XMM0`. Rect
`(minX, minZ, maxX, maxZ)` stored at `0x141e95599`/`0x141e955a9`. The shader's `positionWS.z` is the engine Z
(`prop_generate.fx:313`).

**(c) `cCircleRadius`, `cHexagonOffset`:**

```
141e954cf  MOVSS XMM1,[0x14550db48]   ; 3.0
141e954f4  MOVSS XMM7,[RAX + 0x8c]    ; rd3d::CEngineSettings +0x8c  (RAX = [0x1462bc5e8])
141e95504  MULSS XMM7,[RAX_2]         ; * section->Radius
141e95508  MOVAPS XMM8,XMM7 ; 141e9550c ADDSS XMM8,XMM7   ; 2r
141e95516  SQRTSS XMM6,XMM1           ; sqrt(3)  (negative-arg fallback at 0x141e9551c)
141e95535  MULSS XMM6,[0x14550d700]   ; *0.5 -> 0.8660254
141e95541  MULSS XMM6,XMM8 ; 141e95546 MULSS XMM6,[0x14550d7ac]  ; *2r *0.75
141e955be / 141e955c6 / 141e955cf     ; stores r, 2r, 0.75*sqrt(3)*r = 1.29904 r
```

Constants by `ghidra.ps1 const`: `0x14550d868 = 1.0`, `0x14550d700 = 0.5`, `0x14550d7ac = 0.75`, `0x14550db48 = 3.0`; the
ratio is computed, not stored. `CEngineSettings+0x8c` is the **Object quality factor** 3.0/2.5/1.8/1.4/1.0 for tiers
0…4, written at `0x14f8da9bd`, `0x14f8da9e9`, `0x14f8daa06`, `0x14f8daa34`, `0x14f8daa5b`
(`docs/anno1800/engine/ENGINE-SETTINGS-APPLY.md` §7 → `ANNO1800-17-GRAPHICS-SETTINGS.md`). Tier 4 gives `r = Radius`,
tier 0 `3·Radius` (~6× candidate count). **The only live-state input.**

**(d) `cCircleCount` and dispatch:** `141e9553d SUBSS XMM0,[RBX]`, `141e9554e DIVSS XMM0,XMM8`,
`141e95553 CALL 0x14499c1dc` (`ceilf`: `14499c1ac PUSH RDI … CALL 0x144403650 … JMP 0x14499dac4`), `141e95558 CVTTSS2SI`,
`141e95568 INC EDI`, same for Z from `141e9555c`. Dispatch after `BeginTerrainTechnique(set, 5)`:
`(*(device+200))(device, (count+7)>>3, …, 1)`, so **`PROP_GENERATE_THREAD_GROUPS_X/Y = 8`**. The defines come from the
exe: `CPropManager::Create` calls `FUN_141e08cc0(&list, 0, "PROP_GENERATE_THREAD_GROUPS_X", 0x145208cc8)` and `…_Y`
`0x145208cbc` (`LEA`s `0x141e8f863`, `0x141e8f89c`); `hex 145208cb0 0x80`: `cb8=0x10, cbc=0x8, cc0=0x1, cc4=0x10, cc8=0x8`.
`PROP_VEGETATE_THREAD_GROUPS_X/Y = 16/16` (`LEA`s `0x141e8f808`, `0x141e8f82a`), `PROP_VISIBILITY_THREAD_GROUPS_X = 1`
(`0x141e8ee71`). (An older reading named the define strings `0x14520b460`/`0x14520b480` and the call `0x141e08c10`;
superseded, §C.)

**(e) `cMatIDBlockSize`:** `141e955b1 MOV EAX,[R13+0xbc]` with `R13 = FUN_141dccad0(islandMatMap, chunkCentre)` — the
8-WS spatial lookup (`(uint)(x * 0.125f)`, grid `+0x28/+0x2c`, byte index `+0x38`, elements `+0x10/+0x18`) whose record
`+0x00` is the material id keying `propGrid+0x278` (the map `0x141eff7d0` builds). The shader uses it as
`GetMaterialCoverageInfo(texCoord, cMatIDBlockSize)` (`functions_terrain_internal.fxh:106`); the shipped field is
`Terrain/MaterialIDBlockSize` = **2** on every sampled island (`AUDIT-MATERIALS.md:159`, `DECODED-ISLANDS-STUDY.md:31`),
read by `IslandSceneLoader.ReadHeader`. Writer of `+0xbc` **NOT FOUND** (identity INFERRED).

**(f) thresholds:** `section[+4..+0x10] / 255.0`. The vegetate pair is 0 on every shipped set, so vegetate type-1
candidates pass only at exact-zero density (`prop_generate.fx:341-345`) — shipped behaviour, not a viewer choice.

### 4.3a `cPropBlurredVisibilityTex` — creation and clear (PARTIAL, 2026-11-28)

`FUN_141e93760(manager, desc)` creates the texture named **`RT_PROP_VISIBILITY_MAP_BLURRED`** (`0x14520be48`)
with width/height from `desc+8/+0xc`, calls `FUN_141ebe620(manager, name, 0, 0x14)`, and clears UAV slot
`0x15` through `vtable+0x178` (`0x141e93760` decompile; the object is stored at `param_1+0x1c8`). Its
format is **`R8G8B8A8_UNORM`** (EFormat 6 → DXGI 28), depth none, kind 2 (archived RTT table §5 idx 20).

Caller `FUN_141dbe800` (prop render-manager init) calls it at `0x141dbe9fa` after
`FUN_141d18d70`/`FUN_141d19b30`; then:
- `FUN_141f021f0(propRenderer, visibilityObj)` creates **four views** for it (loop `uVar12 < 4`) and
  clears UAV slot `0x15` through `vtable+0x180` (`0x141f021f0`);
- `FUN_141efa2e0` builds the CPU visibility grid from the texture dimensions (`param_1+8/+0xc`, pixel
  count `width*height`, fill 1) and allocates the 0xb8 grid object.

**Effect load (2026-11-28).** `CPropManager::Create` `0x141e8ee40` at `0x141e8ee97` builds the UTF-16
path `data\shaders\fx\prop_visibility.fx` (`0x14520b3b0`) and calls
`FUN_141e9b9b0(0x1462bc728, param_1 + 0x1a8, path, &defines, ...)`; the define list built by
`FUN_141e08cc0` contains `PROP_VISIBILITY_THREAD_GROUPS_X` (`0x14520b388`). The same function resolves the
visibility textures **by name** — `cPropVisibilityTexR` (`+0x1d0`), `cPropVisibilityTexG` (`+0x1d8`),
`cPropVisibilityTexB` (`+0x1e0`), `cPropVisibilityTexA` (`+0x1e8`) and `cPropBlurredVisibilityTex`
(`+0x1f0`) — through `FUN_14004f950` + `FUN_141e676e0` (`0x141e8...` decompile); it does **not** create
them. The only visibility target created here is the blurred RTT (`FUN_141e93760`, `R8G8B8A8_UNORM`); the
R/G/B/A textures come from the global texture manager. The dispatch is not in `Create`; these are the
resources it binds.

**Resource binding (2026-11-28).** `FUN_141e90610` resolves the visibility set into the manager:
`cRWPropVisibilityTexR` → `+0x170`, `cRWPropVisibilityTexG` → `+0x178`, `cRWPropVisibilityTexB` →
`+0x180`, `cRWPropVisibilityTexA` → `+0x188`, `cPropVisibilityObjects` → `+0x200`, `cbPropVisibility` →
`+0x168`. It sets the enable byte `+0x160 = 1` only when all six resolve (otherwise 0). The same function's
second branch binds the material/terrain inputs (`cMaterialIDTex` `+0x218`, `cMaterialAlphaTex` `+0x220`,
`cbPropTerrainConstants` `+0x210`, enable `+0x208`), which is the terrain prop path, not visibility.

**Release (2026-11-28).** `FUN_141e905c0` is the counterpart: when the prop set at `+0x1a0` is replaced it
zeroes `+0x160..+0x198` (the six visibility bindings + enable), and when the material set at `+0x200` is
replaced it zeroes the 0x8158-byte block at `+0x208` (the material/terrain binding block) plus its
`+0x208..+0x217` enable bytes. This is a resource-release path, not a dispatch.

**Manager vtable (2026-11-28).** The `CPropManager` constructor `0x141e8e870` sets the primary vtable
`0x145206fd8` (plus `0x145207488` / `0x1452074a8`). Slots: 3 `0x141e8ee40` (`Create`), 4 `0x141e8fca0`
(release of `+0x1a8` effect, `+0x1b0/+0x1b8/+0x1c0` buffers, `+0x1c8` texture), 8 `0x141e900b0` /
10 `0x141e901c0` (prune), 12 `0x141e90410` (releases the four visibility textures + `+0x1f0`, INFERRED from
the four-pointer loop). **No dispatch slot is in the manager vtable**; the visibility compute dispatch is
not a `CPropManager` virtual.

**Fill and blur passes (CONFIRMED 2026-11-28).** The **fill** is technique 0 in `FUN_141e939a0`:
`FUN_141cdd150(effect, 0)` → per pass `FUN_141cdd240()` (begin pass) → renderer `vtable+0xC8`
(**Dispatch**) → end. `PROP_VISIBILITY_THREAD_GROUPS_X = 1` is the compute shader's one thread group.
The **blur** is technique 1 in `FUN_141e90410` → `FUN_141e93e50`: `FUN_141cdd150(effect, 1)` → per pass
`FUN_141cdd240()` / renderer `vtable+0x98(cmd, 6)` / `FUN_141cdd310()` — a six-vertex `PropVisibilityQuadVB`
draw. The earlier "the executed path is a quad draw, not a compute dispatch" applies to the **blur only**;
the fill is compute. `FUN_141e90410` is the blur/pass executor, not only a release path.

**No live producer (2026-11-28).** The 12-byte command list is appended only by `FUN_141f01310`, and that
builder is called only by the wrapper `FUN_141efed20`. The wrapper has **only `.pdata` references** (no
code/vtable/qword caller, no ICF copy). The list is therefore never appended in the shipped build:
`FUN_141e939a0` runs with `count = 0`, the compute writes nothing, the blur blurs zeros, and
`cPropBlurredVisibilityTex` stays zero. The pipeline is wired but **inactive**; the viewer's
"no writer exists in any capture" is correct, and the neutral wave damping is correct.

**Per-frame update (CONFIRMED 2026-11-28).** The preceding stage is `FUN_141e939a0` (manager
`[0x1462bc738]`): it checks the effect set (`+0x1a8`, `+0x151`) and `cbPropVisibility` (`+0x168`), binds the
four visibility views (`+0x178`), selects effect **technique 0** (`FUN_141cdd150(effect, 0)`), runs the
prop culling/object-buffer update (`+0x1b0`, `+0x1a0`) and sets `+0x1f8 = 1` at `0x141e93e20`. Then
`FUN_141e90410` runs the technique-1 quad fill/blur. So the pass is two techniques: **0 = object/visibility
update**, **1 = six-vertex quad fill/blur**.

### 4.3b Prop-visibility feature — end-to-end (CONFIRMED 2026-11-28: **INACTIVE**, dead producer)

This is the whole feature, not one function: world-position test → per-pixel command list → 4-channel
visibility textures → compute fill → blur → consumer shaders → viewer delivery.

| stage | mechanism | evidence |
|---|---|---|
| 1. Test flag | per-prop vertex attribute bit `PRPF_NO_VISIBILITY_CHECK` (`0x8`); set → no clip | `functions_prop.fxh:85-89` |
| 2. CPU command list | 12-byte `{uint2 Position; uint Action}` records; **builder `FUN_141f01310`** takes rect `{x0,y0,x1,y1}`, optional mask bitset and action 0–7; per-channel bitset/width/height: R `+0x148/+0x14c/+0x158/+0x150`, G `+0x168/+0x16c/+0x178/+0x170`, B `+0x188/+0x18c/+0x198/+0x190`, A `+0x1a8/+0x1ac/+0x1b8/+0x1b0`; dedups set/clear and appends to `+0x1e0..+0x1e8`; wrapper `FUN_141efed20` | `FUN_141f01310` |
| 2b. Rect/action source | caller of wrapper `FUN_141efed20` **not found** — only `.pdata` refs, no ICF copy; **no live producer**, feature inactive | `refs 141efed20`, `refs 141f01310` |
| 3. Upload | `cbPropVisibility { uint Height; uint Count }` at `+0x168`; `cPropVisibilityObjects` `+0x1b0` map/copy/unmap; `+0x1a0` = texture height, `+0x1a4` = count | `FUN_141e939a0`: `+0x1a0/+0x1a4`, `FUN_1443d82b0`, `vtable+0xa0/+0xa8` |
| 4. Compute fill | `csPropVisibilityUpdate`: for each object, flip Y (`height-y-1`), switch `Action` 0–7 = set/clear R/G/B/A; `[numthreads(1,1,1)]` | `prop_visibility.fx:30-54`; `FUN_141e939a0` technique 0, renderer `vtable+0xC8` |
| 5. Blur | `PropVisibilityBlur`: 9-tap 3×3 weights 0.05/0.11/0.22, samples R/G/B/A, writes RGBA to `RTT_PROP_VISIBILITY_MAP_BLURRED`; quad draw 6 | `prop_visibility.fx:121-158,171-185`; `FUN_141e90410`→`FUN_141e93e50` |
| 6. Consumers | `SamplePropVisibilityMap` (point clamp R/G/B/A); `TestPropVisibility` clips if **R>0 or A>0** (`positionWS = 0/0`); blurred `.a` damps waves | `functions_prop.fxh:168-208`; `prop_plant.fx:408,430-432`; `water_ocean.fx:107-113` |
| 7. Viewer | no visibility textures/writer; `Dx12Viewer.Water.cs:418` says no writer (**correct**); neutral 1.0 is correct; props are not clipped (the engine does not clip either in the shipped build) | `WaterPass.cs:419`, `Dx12Viewer.Water.cs:418` |

**Formats.** R/G/B/A are `RWTexture2D<float>` single-channel; their create path is the global texture
manager (name lookups, not created in `FUN_141e8ee40`) → **R8_UNORM INFERRED**. The blurred target is
`R8G8B8A8_UNORM` (format word 6 → DXGI 28) from `FUN_141e93760` (CONFIRMED). Size is the terrain
visibility-map size (`cPropVisibilityTexHeight`, `cTerrainSize`); the exact create width/height come from
`desc+8/+0xc` at `FUN_141e93760`.

**Builder decoded; producer dead.** `FUN_141f01310` is the appender: it rasterizes the rectangle, checks the
optional mask bitset, dedups through the four per-channel bitsets and appends `{x,y,action}`. Observed
appended actions: 0/1 set/clear R, 2/3 set/clear G, case 4 appends 3 (same as clear G), 5 appends 4 (set B),
6/7 set/clear A; the shader's action 5 (clear B) is not emitted by these cases — recorded as observed, not
interpreted. The wrapper is `FUN_141efed20` (builder + `FUN_141f00d60`); it has **no direct caller** (only
`.pdata` refs) and no ICF copy. The list is never appended, so the whole downstream pipeline runs with
`count = 0`: compute writes nothing, blur blurs zeros, the texture stays zero, `TestPropVisibility` never
clips, and the blurred `.a` never damps waves. **The feature is present but inactive in the shipped
build**; the viewer's "no writer exists in any capture" is correct. The per-prop rect/action source is not
just undecoded — it has no live caller.

### 4.4 Density MRT: 128 × 128, two RG targets (CONFIRMED)

`CPropManager::Create` `FUN_141e8ee40`:

```
141e8f9ac  LEA RDX,[0x14520bc48]              ; "RT_PropDensityMRT_0"
141e8f9bc  MOV [RBP+0x40],0x80 ; 141e8f9c3 MOV [RBP+0x44],0x80   ; 128 x 128
141e8f9ca  MOV [RBP+0x50],0x1 ; 141e8f9d1 MOV [RBP+0x54],0x2
141e8f9df  MOV [RBP+0x58],0xc   ; format 12 = R8G8_UNORM (DXGI 49)
141e8f9d8  MOV [RBP+0x60],0x200 ; flag word   (enum not decoded)
141e8fa32  MOV R9D,0x15 ; 141e8fa49 CALL 0x141ebe620 (RegisterTextureGroup) ; 141e8fa4e MOV [RSI+0x8368],RAX
141e8fa70  LEA RDX,[0x14520bc60]  ; "RT_PropDensityMRT_1" ; 141e8faa5 MOV R9D,0x16 ; 141e8fabe MOV [RSI+0x8370],RAX
```

**Formats (2026-11-28).** `R9D = 0x15/0x16` are **RTT indices 21/22**, so `RT_PropDensityMRT_0/1` are
`RTT_PROP_DENSITY_MAP` / `_BLURRED`; the descriptor's format word **`0xc` = EFormat 12 = `R8G8_UNORM`**
(DXGI 49 via `0x1451f5920[12]`), 128×128, two RG targets. The archived RTT table's NOT FOUND for 21/22 is
resolved by the creation site.

Cross-check: `csPropDensityVegetate` divides by `128.0` (`prop_generate.fx:150-152`), vegetate dispatch `8,8,1`, groups
16×16 → 8·16 = 128. One chunk of 8 WS at **16 texels per WS**.

### 4.5 Density contents: one cone per placed prop (CONFIRMED)

`FUN_141e949c0` writes `(x, z, radius, 0)` per static prop into `cStaticPropObjectInstanceData` at `mgr + 0x368 + i*0x10`
(`+0x36c` z, `+0x370` radius, `+0x374` 0.0f), batches of at most **2048** (`if (0x800 < remaining)`, `memcpy` `0x8000`
= 2048·16 = `MAX_NUM_PROP_CONSTANTS`, `constants_prop.fxh:9,12`), draw `(*(device+0xa0))(device, 6, 0, batchSize, 0)`.
Records from `FUN_141f028c0` over the chunk's placed list (`propGrid+0x1f8`, 0x18-byte entries): position
`+0x40`/`+0x48`, `FUN_141d83200(*(lVar14 + 0x30), lVar14 + 0x40, &min2, &max2)` world AABB, keep if
`(flags(+0x78) & 4) || 0.4 <= half-height`, radius `max(halfX, halfZ)`, push if it overlaps the chunk. Every input is
shipped (`PropGrid` + `.rdm` bounds).

Pass order:

```
FUN_141e949c0:  upload cbPropGenerate (rect only)  -> tech 0 gradients -> tech 1 vegetate Dispatch(8,8,1)
                                                   -> tech 2 blur H, tech 3 blur V (6-vertex fullscreen)
FUN_141e952a0:  upload cbPropGenerate (all)        -> tech 4 init Dispatch(1,1,1) -> tech 5 generate Dispatch(ceil(count/8))
                                                   -> read back cGeneratedProps
```

Both density passes sample `cDensityMRT` and render into `RTT_PROP_DENSITY_MAP_BLURRED`; the manager rebinds
`RT_PropDensityMRT_0/1` (`+0x8368`/`+0x8370`) between them — ping-pong direction OPEN.

### 4.6 `cbPropTerrainConstants` (`0xb0` bytes) per chunk (CONFIRMED)

`FUN_141e945b0` fills `manager+0x260` with up to 32 material ids (records stride **0x120**, id `+0x80`, skip when
`+0x84 != 0`), pads with `0xffffffff` (`MemsetBytes(manager + (n + 0x98)*4, 0xffffffff, (0x20-n)*4)`), uploads 0xb0 bytes.
This is `cMaterials[]` walked at `prop_generate.fx:411-445`.

### 4.7 What the viewer can derive

| value | from shipped data? | where |
|---|---|---|
| `cTerrainSize` | yes | `Terrain/GridWidth × Terrain/UnitScale` |
| `cChunkRectMin/Max` | yes | `WorldSize/8` grid, `index·8` |
| `cCircleRadius` | partly | `<Radius>` shipped; ×3.0/2.5/1.8/1.4/1.0 is the live Object quality |
| `cHexagonOffset`, `cCircleCount` | yes, from the two above | §4.3c/d |
| `cThreshold*`, `cVegetateThreshold*` | yes | section floats `/255` |
| `cMatIDBlockSize` | yes | `Terrain/MaterialIDBlockSize` (identity INFERRED) |
| density MRT contents | yes | placed `PropGrid` + `.rdm` bounds |
| `cMaterials` | yes | island material set |

The pass is reproducible deterministically from shipped data plus one printed setting (`CEngineSettings+0x8c`).

### 4.8 Scans run and reproduce

| claim | scan |
|---|---|
| no cbuffer field names in the exe | inventory `strings.tsv` for `cHexagonOffset`, `cCircleRadius`, `cCircleCount`, `cMatIDBlockSize` → 0; only `cbPropGenerate` (`0x14520be20`) and `cGeneratedProps` (`0x14520bcc8`) |
| no technique names | `PropGenerateObjects`, `PropDensityDefault/Blur/Vegetate`, `PropGenerateInit` → 0 (index 0…5) |
| the two passes | `48 8B ?? 68 83 00 00` (`mov reg,[reg+0x8368]`) all sections → 8 hits, all in `0x141e94a1d..0x141e95455` |
| `+0xbc` writer | `89 ?? BC 00 00 00`, `C7 ?? BC 00 00 00` over `0x141d0000..0x141f4000` → 0 (`.text1` not scanned) |
| no hexagon constant | `fsearch 0.8660254` (9 hits, none referenced: `refs 145e57070` → 0 outside `.pdata`), `fsearch 1.7320508` (2), `0.4330127`/`1.1547005` (0) |
| callers | `refs 141e952a0` → `0x141f02e03` only; `refs 141f028c0` → `0x141efd5b6` only; `refs 141efc6c0` → `0x141dbe9a4`, `0x141dbedc3`; `refs 141dbe800` → `0x141c63848`, `0x141c63e76`; `refs 141f1cd50` → `0x141e94aed`, `0x141e95640` |
| decompiled ranges | `corpus range 141e7f000 141ea0300` (173 functions, 0 failed), `141ef0000 141f10000` (362, 0 failed) |

Reproduce (project `ghproj_props`, made by `ghidra.ps1 clone ghproj_anim ghproj_props`): `disasm 141e95460 141e95650`;
`decomp 141f1cd50`; `decomp 141efce70 --create`; `decomp 141f028c0`; `disasm 141f028c0 141f02960`;
`disasm 141e8f960 141e8fae0`; `hex 145208cb0 0x80`; `const 14550de68 14550d868 14550d700 14550d7ac 14550db48`;
`decomp 141e949c0`.

Older parameter-block leads (VEGETATION-SCATTER §6.2, before the recovery): `CPropManager` name string `0x14520b2b8`,
constructor **0x141e8e870**, resource resolver **0x141e90610** (`cbPropGenerate`, `cGeneratedProps`,
`cbPropUpdateDensity` `0x14520be30`, the two density RTs); the `127.5` colour constant sits in `.text1` at `0x1582274a4`.
No capture in `work/captures` has a `PropGenerate*` dispatch (all six are steady-state frames).

## 5. Per-instance prop colour (`<Colors>`) — CONFIRMED from one capture

Capture `work/captures/anno1800_frame100367.rdc` (`*.blocks.jsonl`), `cbProp.cPropInstanceData`, four `float4` per
instance (`include/functions_prop.fxh:11-18`, `fx/prop_plant.fx:398-410`):

| float4 | meaning |
|---|---|
| data0 | `(position.xyz, fadeState)` |
| data1 | rotation quaternion |
| data2 | `(scale.xyz, packed flags)` — `UnpackAdaptTerrainHeight`/`IsTree`/`UseAlphaDithering` |
| data3 | `(packed colour, positionY_OS, ?, ?)` |

`UnpackPropColor(asuint(data3.x))` (`include/functions_prop.fxh:101-110`): `r = ((p>>16)&0xff)/127.5`,
`g = ((p>>8)&0xff)/127.5`, `b = (p&0xff)/127.5`, `a = ((p>>24)&0xff)/255`. A 512-instance slice (`cbProp` offset
65,630,464) holds four prop runs and **12 distinct colours**, e.g.

```
0xff5e7154 -> (0.7373, 0.8863, 0.6588)   0xff454e3c -> (0.5412, 0.6118, 0.4706)
0xff4f7050 -> (0.6196, 0.8784, 0.6275)   0xff474c34 -> (0.5553, 0.5961, 0.4078)
0xff737e58 -> (0.9020, 0.9882, 0.6902)   0x7fc00000 -> NaN (a prop with no <Colors>)
```

Each value is `authored/255*127.5` rounded: `<Colors>` is the per-instance colour, one entry per instance, no blending
(`bush_moderate_01_large.prp` ships `0.803922 / 0.854902 / 0.760784`); alpha 255. A `.prp` without `<Colors>`
(`bush_arctic_01_large.prp`, `grass_moderate_05.prp`) leaves the quiet-NaN `0x7fc00000`. In the same slice 32 instances
are not yaw-only (`data1.x`/`data1.z` ≠ 0) and 40 carry a non-uniform scale (consistent with the `(1, s, 1)` scale of the
primary doc). The palette index is `hash & 0xf` (primary doc); the 2026-11-12 "random draw" verdict is in §C.

## 6. Fade, LOD and cull

### 6.1 Where the numbers live (CONFIRMED)

`0x141c34cd0` builds `CEngineSettings` (`FUN_14004f460(puVar1,"CEngineSettings",0xf)`) and calls
`FUN_141c720f0(param_1 + 0x12)`, so the render block starts at **`CEngineSettings + 0x90`**. Singleton `DAT_1462bc5e8`
(`renderer.c` 34467 `DAT_1462bc5e8 = param_1;`; 49831 reads `+0x90` as `ViewDistance`).

| abs off | field | loader line (`renderer.c`) |
|---|---|---|
| `+0x90` / `+0x94` | `ViewDistance` / square | 65361 / 65432 |
| `+0x98` / `+0x9c` | `ObjectViewDistance` / square | 65362 / 65433 |
| `+0xa0` / `+0xa4` | `ClusterStartDistance` / square | 65363 / 65434 |
| `+0xa8` / `+0xac` | `ClusterViewDistance` / square | 65364 / 65435 |
| `+0xbc` | **`PropFadeDistanceMultiplier`** (never squared) | 65368 |
| `+0xc0..+0xd0` / `+0xd4..+0xe4` | `LOD0..LOD4` / squares | 65374–65387 / 65436–65440 |

Compiled defaults (`0x141c720f0`, 22 stores): `ViewDistance 800`, `ObjectViewDistance 800`, `ClusterStartDistance 200`,
`ClusterViewDistance 800`, `PropFadeDistanceMultiplier 0.01`, `LOD 20/60/140/200/400`. Shipped tiers from
`data/config/engine/enginesettings/default.xml` `QualityLevel0..4`.

The squaring at `renderer.c` 65431–65441 is gated on `*(char *)(param_2 + 0x91) != '\0'`. The 2026-11-07 source read this
as a "stale-square quirk" on the XML path; per `AGENTS.md` (`FUN_141c72190` / `0x141c72190`) `+0x91` is the
**read-vs-write** flag, so the squares are recomputed on every load — see §C row C2. The 800-substituted variant is kept
only in §C.

### 6.2 The per-instance fade pass `0x141da6d90` (CONFIRMED)

Called per frame from `0x141da57b0` for two sub-passes (`FUN_141da6d90(lVar3,2)` at `141da5961`,
`FUN_141da6d90(lVar3,0)` at `141da596b`).

```c
// renderer.c 270369-270380: once per pass
OV2  = *(float *)(DAT_1462bc5e8 + 0x9c);          // ObjectViewDistance²
m    = *(float *)(DAT_1462bc5e8 + 0xbc);          // PropFadeDistanceMultiplier
cell = (float)FUN_141eba140();                    // cluster cell size, 32.0 fallback
R2   = min(cell*cell, OV2 / m);                   // 270370-270378
// 270408-270422: per instance
d2 = |inst->[0x40..0x48] - cam->[0x10..0x18]|²;
if (d2 < R2) {                                    // no else branch
    a = (d2 - R2) / (R2*0.7f - R2);               // 0.7 = 0x3f333333 @ 0x14550d794
    *(float *)((longlong)inst + 0x74) = clamp(a, 0, 1.0f);   // 1.0 @ 0x14550d868
}
```

`alpha = clamp((R² − d²)/(0.3·R²), 0, 1)`: 1 inside `d² ≤ 0.7·R²` (`d ≤ 0.837·R`), linear in d² to 0 at `d = R`. The
fade radius uses `m` for every family.

### 6.3 LOD distance scaling by `Prop/Type` (CONFIRMED on instructions, 2026-11-13)

`.prp` `Type` index name table `PTR_DAT_1451f17f0` (`0x1451f17f0`):
`[0] SimplePBR [1] Plant [2] Grass [3] Pebble [4] Arctic [5] Decal [6] Terrain [7] Decal Detail [8] Impostor`.

| `Prop/Type` | index | `D²` fed to `FUN_141e50380` |
|---|---:|---|
| `Decal Detail` | 7 | `d² · 240` (`0x43700000` @ `0x14550de54`) |
| `Grass`, `Pebble` | 2, 3 | **`d²` unchanged** |
| `SimplePBR`, `Plant`, `Arctic`, `Decal`, `Terrain`, `Impostor` | 0,1,4,5,6,8 | `d² · PropFadeDistanceMultiplier` |

Evidence: `0x141da6fff LEA EAX,[RCX-2]`, `0x141da7002 CMP EAX,1`, `0x141da7005 JBE 0x141da7020` — types 2/3 jump past
`0x141da700e MULSS XMM2,[RAX+0xbc]` (`docs/audit/ENGINE-PERFORMANCE-2026-11-13.md` §4.4(b), now in
`engine/PERFORMANCE.md`). The 2026-11-07 decompile reading (`renderer.c` 270425–270432, `1 < type - 2U` → raw) had it
the other way round, "trees are *not* scaled by the multiplier" — superseded, §C row C1. LOD bits:
`renderer.c` 270450–270452 `inst->[0x10] = (inst->[0x10] & ~0x38) | (lod & 7) << 3;`, call at 270434
`FUN_141e50380(fVar22, ~*(byte *)(lVar3 + 0x21) & 1, fVar23, uVar9, 0)` (`0x7f7fffff` 4th arg) — `alphaOut` is 0, so the
far-fade band below never runs on this path.

PROP-MODELS records 42 `Plant`, 31 `SimplePBR`, 25 `Terrain` among 98 descriptors on one island.

### 6.4 LOD index, cull and far fade `0x141e50380` (CONFIRMED)

```c
pfVar2 = (float *)(DAT_1462bc5e8 + 0xd4);        // LOD0²..LOD4²
LOD index = first i in 0..4 with LOD[i]² > D² (else 4)
if (OV² < D²) { *alphaOut = 0; return 5; }       // cull -> LOD 5
far alpha = 1 − clamp((D² − (OV² − 10000)) / 10000, 0, 1)   // only when alphaOut != 0; returns 5 at 0
```

`10000` is the immediate, in squared units: the band is the last `OV − sqrt(OV²−10000)` WS (≈ 17 at OV 300, ≈ 10 at 500).

### 6.5 Radii per tier and the cluster clamp

`R = OV/√m` (`m` is not squared):

| tier | `OV` | `m` | `R = OV/√m` | alpha 1 up to `0.837·R` | alpha 0 at |
|---|---:|---:|---:|---:|---:|
| 0 | 300 | 120 | 27.4 | 22.9 | 27.4 |
| 1 | 325 | 50 | 46.0 | 38.5 | 46.0 |
| 2 | 350 | 30 | 63.9 | 53.5 | 63.9 |
| 3 | 400 | 20 | 89.4 | 74.9 | 89.4 |
| 4 | 500 | 20 | 111.8 | 93.6 | 111.8 |

Old LOD reading at tier 4 (2026-11-07, LOD/√m, assumed Grass/Pebble scaled): LOD0 < 4.5 m, LOD1 4.5–13.4, LOD2 13.4–31.3,
LOD3 31.3–44.7, LOD4 44.7–111.8, cull 111.8 — after C1 this LOD split applies to the multiplier-scaled types, not to grass.

**`R` is clamped by the cluster cell size, usually the winning term.** `0x141eba140` decompiled:

```c
if (no session / no cluster list) return 32.0;
fVar3 = (float)FUN_144b9b450(*(float *)(_DAT_1462bc808 + 0x13c) * 0.5);   // tan-like (INFERRED)
iVar1 = *(int *)(lVar2 + 0x100);
fVar4 = (float)FUN_141de3b60();                                           // pow2(settings+0x16c)·(512/height), height ≤ 1200
return (float)(uint)(iVar1 << 5) / (fVar4 * (fVar3 + fVar3));
```

`FUN_141de3b60` @ `0x141de3b60`; `FUN_1443fe4c0` pow2-like (INFERRED). `R = min(cellSize(viewHeight, fov, settings+0xb0,
settings+0x16c, cluster level), OV/√m)`; numeric value OPEN (§O). A viewer that drops the clamp fades later than the game
and must say so.

Cluster LOD scale `0x141c72490(float* settings, float d, longlong target)` (`renderer.c` 65449–65468): band edges
`ClusterStartDistance` (`settings[4]`, square `settings[5]`), endpoints `ViewDistance`/`ViewDistance²`
(`settings[0]`/`[1]`), `param_2 *= *(float *)(DAT_1462bc808 + 0x6f8)`; `target[0x1c]` scaled. Meaning INFERRED;
`DAT_1462bc808 + 0x6f8` OPEN.

### 6.6 The shader side: `DitheredClip` (CONFIRMED, `include/functions.fxh:630-640`)

```hlsl
void DitheredClip(float2 screenPos, float alpha, bool invert)
{ float2x2 m = { screenPos.x, 0.9, screenPos.y, 0.4 }; float v = frac(determinant(m));
  v = (invert) ? (alpha - v) : (v - alpha); clip(v); }
```

`v = frac(0.4·x − 0.9·y)` (row-major expansion, derived), period 2.5 px in x and 1.111 px in y; fixed, not per-frame.
`invert` (`cPropFadeType > 0`) → coverage `alpha`; otherwise `1 − alpha`. `prop_culler.fx` has no fade/alpha, only
`SplitDistance` (`prop_culler.fx:157,167,174,178-179,255-256`).

Absence scan over **156** shader files (89 `.fx` + 67 `.fxh`): `PropFadeDistanceMultiplier` 0, `ObjectViewDistance` 0,
`ViewDistance` 0 — the multiplier only reaches the CPU pass of §6.2.

### 6.7 `cbProp` and the per-instance alpha

`include/constants_prop.fxh:17-24`: `shared root_descriptor12 cbuffer cbProp { float4 cPropInstanceData[MAX_NUM_PROP_CONSTANTS]; float cPropFadeType; // 1 = fade in, 0 = fade out }`,
`MAX_NUM_PROP_CONSTANTS 2048` (`:11`). `data0.w` is the fade alpha in every family, `[nointerpolation]`:

| family | reads `data0.w` | interpolant | saturated into PS input |
|---|---|---|---|
| Plant | `prop_plant.fx:405` | `prop_plant.fx:375` | `prop_plant.fx:527` |
| Plant shadow VS | `prop_plant.fx:740` | `prop_plant.fx:701` | `prop_plant.fx:806` |
| Plant normals/depth VS | `prop_plant.fx:913` | `prop_plant.fx:881` | `prop_plant.fx:968` |
| SimplePBR | `prop_simple_pbr.fx:140` | `prop_simple_pbr.fx:91` | `prop_simple_pbr.fx:171` |
| Terrain | `prop_terrain.fx:347` | `prop_terrain.fx:261` | `prop_terrain.fx:376` |
| Grass / Pebble | `prop_terrain_object.fxh:294,540,706` | `:264,513,678` | `:383,611,775` |
| Decal Detail | `prop_decal_detail.fx:212,381,512` | `:188,356,484` | `:270,430,560` |
| Impostor | `prop_impostor.fx:271,402` | `:222,374` | `:296,427` |

### 6.8 `cPropFadeType` = the LOD cross-fade pass index (CONFIRMED)

- Write: `MOVSS dword ptr [R15 + 0x8020],XMM0` @ **`0x141f20845`** in `FUN_141f200c0` (reached from the Props draw
  `0x141f07a90` → `FUN_141f08440` → `FUN_141f200c0`): `*(float *)(param_1 + 0x8020) = (float)iVar9;`, loop
  `do { … } while (iStack_64 < 2);`.
- Offset: the mirror starts at `param_1 + 0x20` (`FUN_141f095e0`: `FUN_1443d82b0(param_1 + 0x20, …, 0x8004)` and
  `(**(code **)(*plVar1 + 0x48))(plVar1, param_1 + 0x20, 0x8004)`); `0x8020 − 0x20 = 0x8000` = 32768 = 2048×16, `+4` =
  32772 = `0x8004` = upload size.
- LOD indices: `FUN_141f08450`: `*param_2 = *(byte *)(param_4 + 0x80) & 7;` (previous),
  `*param_3 = (byte)(*(uint *)(param_4 + 0x80) >> 3) & 7;` (current). If equal, pass 0 gets `uStack_50 = 5` (suppressed).

| pass | `cPropFadeType` | LOD | invert | coverage |
|---:|---:|---|---|---|
| 0 | 0 | `record+0x80 & 7` (previous) | false | `1 − alpha` |
| 1 | 1 | `(record+0x80 >> 3) & 7` (current) | true | `alpha` |

Steady state: one mesh, pass 1, coverage `alpha`. Per-type float4 count per instance: `&UNK_1451fd388 + type*4`
(`FUN_141f200c0`), passed as `param_4` to `FUN_141f08520`; the shipped shaders all use 4.

### 6.9 Fade shape

| question | answer | proof |
|---|---|---|
| linear/smoothstep/dithered | **dithered**, fixed screen pattern | `functions.fxh:634-639` |
| alpha blend or scale? | neither: discards pixels | `clip(v)`; VS writes `output.FadeState`, never moves `positionWS` (`prop_plant.fx:427` vs `:527`, `prop_simple_pbr.fx:145` vs `:171`) |
| per instance or vertex | per-instance alpha, per-pixel threshold | §6.7 |
| distance | §6.2–§6.4 | `0x141da6d90`, `0x141e50380` |

### 6.10 Which pixel shader dithers

| family | colour pass dithers? | where |
|---|---|---|
| SimplePBR | yes | `prop_simple_pbr.fx:183` (first statement of `psProp`) |
| Terrain | yes | `prop_terrain.fx:572` (also `:639`, `:744`) |
| Grass / Pebble | yes | `prop_terrain_object.fxh:657` (also `:805`) |
| Decal Detail | yes | `prop_decal_detail.fx:465` (also `:579`) |
| Impostor | yes | `prop_impostor.fx:308` (also `:461`, `:490`) |
| **Plant** | **no** — `psPlant` (`prop_plant.fx:547-648`) never reads `FadeState` | |
| Plant depth/normals | yes | `prop_plant.fx:1003` (`psPlantNormalsDepth`) |
| Plant shadow | yes | `prop_plant.fx:847`, `:857` (`psPlantShadow`) |

Plant inherits the fade through the Z pre-pass: `renderstateblock sbPlant` (`prop_plant.fx:1027`) "Test depth for
Equal" (`:1029`), `ZFunc = EQUAL` (`:1034`), `ZWriteEnable = FALSE` (`:1035`). A single-pass viewer with `LESS_EQUAL`
must dither Plant in the colour pass and report that as a deviation.

`ApplyAlphaDithering` (`include/functions_prop.fxh:213-217`: `fadeState *= alpha; alpha = 1.0;`), used at
`prop_plant.fx:751`, `prop_terrain_object.fxh:561,727`, gated on `UnpackUseAlphaDithering` = `packed & 0x20`
(`functions_prop.fxh:95-96`); the VS pre-sets `plantColor.a = 1.0` (`prop_plant.fx:413-416`). Viewer form:
`if (useAlphaDithering) { fadeAlpha *= texel.a; texel.a = 1.0; }` before the cutout.

### 6.11 Constants, viewer status and DX12 checklist

| constant | value / role | source |
|---|---|---|
| `0.9`, `0.4` | dither matrix | `functions.fxh:634` |
| `cPropFadeType` | 1 fade in, 0 fade out | `constants_prop.fxh:23`; `0x141f20845` |
| `data0.w` / `inst+0x74` | per-instance alpha | `prop_plant.fx:405`; `0x141da6d90` |
| `0.7` | fade band start | `0x14550d794` = `0x3f333333` |
| `240` | Decal Detail LOD scale | `0x14550de54` = `0x43700000` |
| `PropFadeDistanceMultiplier` | 120 / 50 / 30 / 20 / 20 | `default.xml` `QualityLevel0..4`; compiled `0.01` at `0x141c720f0` |
| `ObjectViewDistance` | 300 / 325 / 350 / 400 / 500 | same; `+0x98`, square `+0x9c` |
| `LOD0..LOD4` | per tier | same; `+0xc0..+0xd0`, squares `+0xd4..+0xe4` |
| `32.0` | no-session cell size | `0x141eba140` |
| `2048`, `0x8004` | float4 count / `cbProp` size | `constants_prop.fxh:11`; `FUN_141f095e0` |

**Viewer status (2026-11-13):** the old omission line
"vegetation fade: PropFadeDistanceMultiplier / ObjectViewDistance fade … is not applied; all instances draw" is
**implemented and removed**: `Dx12Viewer.DrawProps` applies `ObjectViewDistance` (with the type-dependent multiplier /
`240` scale) and `MinimumObjectSizeInPixels` (`ENGINE-GRAPHICS-SETTINGS.md` §5 → `ANNO1800-17-GRAPHICS-SETTINGS.md`). The
per-instance alpha ramp (`renderer.c` 270413–270422) is **not** done — the cull drops instances instead of fading them.

DX12 checklist (from IMPL A.8; current path `Rendering\Dx12Viewer.cs`: one 56-dword root-constant block at `b0`,
`WriteMatrix(constants, 16, world)`, `diffuseColor`/`alphaRef` at dwords 32-35, diffuse table `t1`,
`DrawIndexedInstanced(IndexCount, 1, 0, 0, 0)` per instance, bounding-sphere frustum cull):
1. compute alpha on the CPU per instance per frame (`R = ov/sqrt(m)` or the clamp, `alpha = clamp((R*R − d2)/(0.3f*R*R),0,1)`);
2. skip when `alpha <= 0` (the `D² > OV²` → LOD 5 cull);
3. add `fadeAlpha`/`fadeInvert` root constants (56 of 64 dwords used; failure-marker draw keeps `1.0`, `1`);
4. PS before the cutout: `float2 m2 = float2x2(px.x, 0.9, px.y, 0.4); v = frac(determinant(m2)); clip(fadeInvert > 0.5 ? (fadeAlpha - v) : (v - fadeAlpha));`
   with `fadeInvert = 1` for a single-mesh viewer;
5. clip only, no scale/blend;
6. report the dropped cell clamp, the dropped cross-fade partner, Plant dithered in the colour pass, and that
   `useAlphaDithering` (`PRPF 0x20`) is not derivable from the island document;
7. verify with the all-island gates (`docs/anno1800/audit/ALL-ISLAND-TESTS.md`): at tier 0 ground cover should vanish
   between 22.9 m and 27.4 m with a stipple (after C1: only if the type is multiplier-scaled for LOD; the fade radius
   itself is the same for all).

### 6.12 Layers the viewer needs (INFERRED design, from ENGINE-VEGETATION §4/§5)

Ground types (9 in the 2026-11-07 copy; 15 in data25, §2.2) and the three size layers choose which family fills a patch
at authoring/scatter time. Draw layers by `.prp` directory plus `Type` index:

| viewer layer | source | LOD distance factor (after C1) |
|---|---|---|
| Ground cover | `Type` 2/3, `vegetation/grass`, `vegetation/bushes` | none (`d²`) |
| Forest (trees) | `Type` 1 `Plant` under `vegetation/trees` | `PropFadeDistanceMultiplier` |
| Decals | `Type` 7 `Decal Detail` | `240` |
| Static / terrain props | 0,4,5,6,8 | `PropFadeDistanceMultiplier` |

Proposed viewer changes (2026-11-07): classify each `PropModel` by the `Type` **index** in `PropScene.Load`; emit the
per-instance alpha; draw the forest as its own batch; feed `IslandPropInstance.Color` as the per-instance tint
(`docs/anno1800/island/TINT-COMPOSITION.md`). Constants must trace to `default.xml`, `0x141c720f0`, `0x14550d794`,
`0x14550de54` or the `10000` immediate in `0x141e50380`; anything else is a `RenderOmission`.

## 7. Shading of the vegetation families (Plant, SimplePBR, Terrain, Grass)

General prop pixel formulas live in `ANNO1800-12-PROPS-RENDER.md`; this section keeps what the vegetation work
(IMPL Part B) added. The second old omission line — "prop shading: .prp normal maps, glow, the Plant foliage mask
(COLOR0) and terrain integration are not applied (`ENGINE-PROP-SHADING.md`)" — was still printed on 2026-11-13; it
should be split into four per-family omissions.

### 7.1 Packed-normal divisor = 255 (CONFIRMED, closes the `RdmMesh.cs:355` UNKNOWN)

`src\IslandEditor.Viewer\Assets\RdmMesh.cs:324-355` claimed "the divisor 255 is UNKNOWN". Four facts:

1. The shipped VS is a pure un-bias: `prop_plant.fx:418-420` (`input.NormalOS.xyz * 2.0 - 1.0` etc.);
   `UnBias` in `include/functions.fxh:138-141`, called at `prop_simple_pbr.fx:104,108,111` (`UnpackPropVertexInput`),
   `prop_terrain.fx:274,277,280`, `prop_decal.fx:171,174,177`, `prop_impostor.fx:235,239,242`.
2. The input is a normalised float: `struct VSInputPlant` (`prop_plant.fx:344-349`), `float4 NormalOS : NORMAL(0)`; an
   integer format would be an invalid PSO, so it is `_UNORM`/`_SNORM`.
3. `CEffectFilePass12::BuildInputLayout` @ **`0x141d4d050`** takes the format from `&UNK_1451f4f30[...]`
   (`hex 0x1451f4f30`, 20 dwords `[41, 16, 6, 2, 34, 10, 28, 38, 14, 36, 12, 43, 18, 8, 4, 42, 17, 7, 3, 0]`): index 6 = 28
   = `R8G8B8A8_UNORM` is the only 8-bit entry (no 31 `_SNORM`, 30 `_UINT`, 32 `_SINT`). Semantic names from `&UNK_1451fd4a0`.
4. `_UNORM` 8-bit is `c / 255` → `2·byte/255 − 1`, which `RdmMesh.ReadNormal` computes (`RdmMesh.cs:357`,
   `float x = data[at] * (2f / 255f) - 1f;`).

`UnSwizzle` is commented out at every site (`prop_simple_pbr.fx:105,109,112`, `prop_terrain.fx:275,278,281`,
`prop_decal.fx:172,175,178`, `prop_impostor.fx:236,240,243`): bytes 0,1,2 = x,y,z, byte 3 padding. The `.prp`
`<VertexFormat>` string (`P4h_N4b_G4b_B4b_T2h`) is authoring metadata: ASCII scan of every initialised exe block for
`"P4h_N4b"` → 0 hits, while `"C4u_C4c_C4c"` is at `0x1451e37d0` (control). Action: delete `PackedNormalReported` and its
note in `RdmMesh.cs:324-355`.

### 7.2 Effect table and vertex contract

Effect per type is in `ENGINE-PROP-SHADING.md` §2 (`FUN_141f06ef0` @ `0x141f06ef0`, `renderer.c:503940-503943`, tables
`0x1451fd340` and `0x1451f17f0`) → `ANNO1800-12-PROPS-RENDER.md`.

| family | VS input | fields |
|---|---|---|
| Plant | `VSInputPlant` `prop_plant.fx:344-353` | Position, Normal, Tangent, Bitangent, TexCoord, `Attributes:COLOR(0)`, `LightProbe:COLOR(1)` |
| SimplePBR | `VSInputProp` `prop_simple_pbr.fx:67-74` | no COLOR |
| Terrain | `VSInputProp` `prop_terrain.fx:241-248` | same |
| Grass/Pebble | `VSInputGrass` `include/prop_terrain_object.fxh:238-245` | same |

`C4b` → `byte/255`, not un-biased. UV/position `f16`/`f32` per the `.rdm` descriptor (`PROP-MODELS.md` §4.4). Tangent
handedness differs: Plant `prop_plant.fx:453-454` (`tangentOS / plantScale`), SimplePBR `prop_simple_pbr.fx:165-166`
and Terrain `prop_terrain.fx:372-373` (`-input.Tangent.xyz / propScale`). The normal is divided component-wise by the
scale (`prop_simple_pbr.fx:154`, `prop_plant.fx:435`), no inverse-transpose.

### 7.3 SimplePBR normal / glow / gloss

Defines `prop_simple_pbr.fx:1-30` (`ENABLE_SHADER_AA`, `USE_ALPHA_REF` unless `FORCE_ALPHA_BLEND`, `BRDF_AO`,
`BRDF_SHADOW`, `ENABLE_MODEL_WIND_RIPPLES`, `DISABLE_TERRAIN_ADAPTION`, `DISABLE_SSAO_SAMPLING`,
`DISABLE_SEPARATE_AO_TEXTURE`, `DISABLE_GLOSS_FACTOR`, `DISABLE_MODEL_OPACITY`, `DISABLE_TEXTURE_SCROLL_SPEED`,
`DISABLE_DYE_MASK`, `DISABLE_LOCAL_ENVIRONMENT_BBOX`, `DISABLE_NIGHT_GLOW`); own material block one key
(`prop_simple_pbr.fx:53-62`), rest from `model_materials.fxh` `mModelCommon`. `psProp`: `VSOutModel modelInput`
(`:213`), `TexCoord = float3(input.TexCoord.xy, 1)` (`:216`), `Color = input.ObjectColor` (`:217`),
`psPbrDefault(...)` (`:236`), `CompressLDR` (`:238`). `effectsEnabled = input.TexCoord.z` (`model_common.fxh:469`) is
therefore 1 for props — glow not attenuated (closes ENGINE-PROP-SHADING UNKNOWN #5 for props).

`model_common.fxh:392-463/465-528/530-544`: normal map `cModelNormalTex` (`:424`), glow `FixBC7GlowArtifacts(normalSample.b)`
(`:428-430`), `normalTS.xy = 2·xy−1`, `z = sqrt(1−…)` (`:435-436`), gloss `+= normalSample.a` (`:438`), `NormalWS`
(`:460`), `Glow.rgb = Diffuse.rgb` (`:466`), `glowFactor *= effectsEnabled` (`:472`), `Glow.a` (`:516`),
`*= cEmissiveColor.rgb` (`:520`), `#ifndef GLOW_ENABLED → 0` (`:526-527`), gloss factor (`:532`, compiled out by
`DISABLE_GLOSS_FACTOR`, `prop_simple_pbr.fx:23`), curvature clamp `GetMaxGeometryGloss` (`:536-538`). Glow consumed at
`functions_lighting_base.fxh:178` (`baseColor *= 1 - saturate(Glow.a)`) and `:283` (`+= Glow.rgb·Glow.a·cGlowBrightness`);
BC7 softening `functions.fxh:613-626` (`threshold = 0.35`). Defaults `model_materials.fxh:269-285` (`GLOW_ENABLED`
default true, emissive `color(2.0)`, range 0..4).

### 7.4 Plant foliage mask = `COLOR0.x` only

All seven sites over 156 files read `.x`: `prop_plant.fx:327`, `:422`, `:526`, `:567`, `:780`, `:952`, `:967`;
declared `float4 Attributes : COLOR(0);` (`:351`), carried as a scalar (`:370`). `COLOR1` (`:352`) never read (only the
comment at `:471`; `ComputeAmbientOcclusion` `:262-321` has no call site). The mask selects:

1. grazing-angle thinning `ComputeCameraAngleDependentAlpha` (`prop_plant.fx:325-339`: `pow(|dot(faceNormal, camToVertex)|, edgeAlphaIntensity(1.0) * foliageMask)`),
   used at `:569` and `AlphaTest(diffuseSample.a * cameraAlpha, alphaRef * 0.25)` (`:573`);
2. albedo tint gate `albedo *= foliageMask > 0.0 ? input.ObjectColor.rgb * cDiffuseColor : ToFloat3(1.0);` (`:578`);
3. air-quality modifiers (`isTree && foliageMask > LEAF_THRESHOLD`): `AirQualityAlphaRefModify` (`:570`),
   `AirQualityAlbedoModify` (`:606`), `AirQualityAlphaModify` (`:629`); shape `lerp(1.1, alphaRef, smoothstep(0.1, 0.15, |cAirQuality|))`
   (`functions_environment.fxh:100-111`);
4. leaf wind `leafDeflection = LEAF_WIND_DEFLECTION * plantScale.y * foliageMask` (`:464`), `LEAF_WIND_DEFLECTION 0.06`
   (`:38`).

The cutout is `cAlphaRef` against the diffuse alpha (`:639`). SimplePBR has no mask: the 5 local SimplePBR `.prp` with the
32-byte `…_C4b_C4b` format leave the two channels unbound.

### 7.5 Terrain integration (two mechanisms)

**Terrain props** (`prop_terrain.fx`): normal decode `:405-406`, `tangentMtx = (T, N, B)` (`:409`), `.rbg` swizzle
(`:411-412`); `ENABLE_TERRAIN_MATERIAL` (`:416`): `texCoord = PositionWS / cTerrainTexRepetition` (`:419`), `y` negated
(`:422`), `SampleTerrainTextures` (`:426`) replaces albedo/normal (`:428-429`); `cUseTerrainGrit` → `BlendTerrainGrit`
(`:438-444`); `cAdaptToTerrainNormal`: `LinearStep(terrainHeight + cNormalSkirtHeight, terrainHeight, y)`, `pow(d,4)`
(`:457-464`); high-pass from mip 7 (`:475-477`), `contrast = 8.0` (`:480-482`), blended (`:486`),
`albedo = saturate(albedo * diffuseHighPass * 2)` (`:489`); `USE_TERRAIN_TINT` → `SampleTintMap` (`:564-566`). Traps: the
switch is `USE_TERRAIN_TINT` (not `cUseTerrainTinting`), contrast hardcoded 8.0 (not `cDiffuseTerrainMixContrast`).

**Plant props** sample the tint in the **VS**: `cUseTerrainTinting` (`prop_plant.fx:473`), `SampleTintMap(rigidPositionWS)`
(`:476`), `cBoostTerrainTinting` → `lerp(0.5, tint, 4) * 0.7`, clamp 0..2 (`:478-482`), `lerp(1, tint, cTerrainTintIntensity)`
(`:486`), `plantColor.rgb *= tint` (`:488`); `PROP_TINT_ENABLED` (`:492-504`: `(rigidPositionWS.xz / propTintTexSize) * cPropTintTiling`,
`y = 1 − y`, `cPropTintTex`, `lerp(1, s, cPropTintIntensity)`). `rigidPositionWS` (`:450`) is pre-wind.

**SimplePBR**: no terrain integration — `DISABLE_TERRAIN_ADAPTION` (`prop_simple_pbr.fx:16`), no
`TERRAIN_TINTING_ENABLED`/`TERRAIN_GRIT_ENABLED`, so `functions_pbr.fxh:162-172` compiles out.

Height adaption for all families: `AdjustToTerrainHeight` (`functions_terrain.fxh:295-302`: `h = SampleTerrainHeightMap`,
`dy = h − objectPosY`), called at `prop_simple_pbr.fx:151`, `prop_plant.fx:447`, `prop_terrain.fx:366` under
`UnpackAdaptTerrainHeight` (`packed & 0x01`); viewer omission at `PropModels.cs:222` (2026-11-13).

### 7.6 DX12 checklist — shading (state on 2026-11-13)

Then: `RdmVertex = (Position, Normal, Uv)` (`RdmMesh.cs:55`), 32 B/vertex (`Dx12Viewer.cs:1158-1174`), layout
`POSITION R32G32B32`, `NORMAL R32G32B32`, `TEXCOORD R32G32` (`Dx12Viewer.cs:926-931`), diffuse only
(`PropModels.cs:116-129`), `PropShaderSource` (`Dx12Viewer.cs:267-369`). Proposed:

1. 64-byte layout: `POSITION R32G32B32_FLOAT` 0, `NORMAL/TANGENT/BINORMAL R8G8B8A8_UNORM` 12/16/20, `TEXCOORD R32G32_FLOAT` 24,
   `COLOR0`/`COLOR1 R8G8B8A8_UNORM` 32/36; hand raw bytes through (no double un-bias).
2. diffuse `t0`, normal `t1` by the `<stem>_0.dds` rule (`PropModels.cs:302-313`); metallic only if `METALLIC_TEX_ENABLED`.
3. three PS entry points by `PropModel.Type`; no uber-shader.
4. PSOs: `mesh.DoubleSided` switch was a no-op (`Dx12Viewer.cs:1858`, `:937-949`, line 948 reassigns `CullNone`); per
   `ENGINE-PROP-SHADING.md` §13.3 `Back` (front CW) opaque, `None` when `DOUBLE_SIDED`, `LessEqual` + depth write (report
   vs engine `EQUAL`).
5. Plant PS order: GammaToLinear (`:563`) → mask (`:567`) → cameraAlpha (`:569`) → alphaRef (`:570`) → early clip (`:573`)
   → tint (`:578`) → [dither, viewer deviation] → normal → `clip(diffuse.a − alphaRef)` (`:639`) → `PbrLighting` (`:626`)
   → `out.a = instanceColor.a; rgb *= a` (`:627`, `:645`).
6. keep the §13.4 omission list, split in four.
7. test targets (`ENGINE-PROP-SHADING.md` §13.5): `bush_jungle_02_medium.prp` (Plant, `NORMAL_MAP_ENABLED 1`,
   `DOUBLE_SIDED 1`, `cAlphaRef 0.588`, `cUseTerrainTinting 1`) and `chain_fence_02.prp` (SimplePBR, `GLOW_ENABLED 1`,
   `cAlphaRef 0.5`, cutout hardcoded `0.3`).

### 7.7 LSAO column height (CONFIRMED, shader side)

`Dx12Viewer.OcclusionVolume.cs` printed the `[r15+0x28]` column-height source as NOT FOUND. The lookup does not need it:
`GetProbeSampleCoords` (`functions_lighting_base.fxh:720-731`): `samplePosWS = positionWS + normalWS * PROBE_SAMPLE_OFFSET`
(`functions_probe.fxh:8` = 1.0), `terrainHeight = SampleTerrainHeightMap(samplePosWS) - 0.5`,
`samplePosGS = (x, z, y − terrainHeight)`, `texCoords = (samplePosGS − cProbeTexOriginGS) * cProbeTexSizeRec`, z clamped
at 0. `SampleTerrainHeightMap` (`functions_terrain.fxh:229-236`): `(positionWS.xz + 0.5 / COARSE_HEIGHT_MAP_RESOLUTION) * cTerrainSize.zw`,
`UnpackTerrainHeightSample(h) = h * 256 - 128` (`:206-211`). `cTerrainHeightTex` is `register(t11)` "Terrain height (2
texels per world unit)" (`constants.fxh:318`). The viewer's `_propHeightTexture` already is that field
(`CoarseHeightSampler.TexelsPerWorldUnit = 2f`, `WorldUnitsPerRawStep = 1/256`, `Rendering/Dx12Viewer.Props.cs:1156-1186`,
bound `terrainHeightTex : register(t5)`, sampled `(worldXZ + 0.25) * rec`). So: `worldHeight − 0.5` + the probe transform;
`[r15+0x28]` only affects the CPU bake. Probe constants `OCCLUSION_SH_RANGE (3,1.6,1.6,1.6)`, `PROBE_SAMPLE_OFFSET 1.0`
(`functions_probe.fxh:8,11`); `SampleLSAO` `functions_lighting_base.fxh:735-770`. LSAO detail belongs to
`ANNO1800-14-LIGHTING-ATMOSPHERE-POST.md`.

## 8. Anno 1800 vs Anno 117 vegetation (from both games' shipped HLSL, 2026-11-10)

Sources: `SequenceCore --find "<game>" "data/shaders/fx/"` (1800: 89 `.fx`; 117: 119 `.fx`), `"data/shaders/include/"`
(1800: 67 `.fxh`; 117: 154 `.fxh`), `SequenceCore --extract` one file per call. Anno 1800 side: `prop_plant.fx` (929
lines), `functions.fxh`, `functions_lighting_base.fxh`, `functions_probe.fxh`, `constants.fxh`. Anno 117 files extracted
into `%TEMP%\opencode\shaders117\` (bytes): `fx/model_plant.fx` 2,411; `fx/model_tree.fx` 2,325;
`fx/model_tree_experimental.fx` 2,621; `fx/model_grass.fx` 2,246; `include/functions_vegetation.fxh` 3,712;
`functions_wind.fxh` 16,819; `model_base.fxh` 27,589; `model_common.fxh` 53,820; `functions_model.fxh` 16,076;
`functions_pbr_lighting.fxh` 18,460; `functions_lighting_base.fxh` 60,865; `functions_probe.fxh` 894;
`constants_probe.fxh` 403. **Anno 117 detail belongs in `docs/anno117/`**; kept here only as the labelled comparison.

| term | Anno 1800 | Anno 117 | note |
|---|---|---|---|
| plant / tree / grass | `psPlant` `prop_plant.fx:547` (`SV_IsFrontFace` under `DOUBLE_SIDED`), trees same with `IsTree`; grass `prop_grass.fx` → `prop_terrain_object.fxh`; includes `model_common.fxh`, `functions_pbr.fxh` | `model_plant.fx` → `model_pbr.fxh` (+ `functions_vegetation.fxh`), `model_tree.fx`, `model_grass.fx`; `model_base.fxh` + `model_common.fxh` + `model_pbr.fxh` | no shared shader |
| wind deflection | `TRUNK 0.25` / `LEAF 0.06` (`prop_plant.fx:37-38`) | same (`model_plant.fx:33-34`) | |
| wind call | `ComputeWind(...)` in VS (`:464-467`) | `ENABLE_WIND_MOVEMENT` (`model_base.fxh:173,251`) | |
| sun-lit spot | VS, object space, `pow(saturate(dot(N_OS, L_OS)), 8) * 0.4` (`:516-528`), applied `:611`, ungated | PS, world, `saturate(-dot(N_WS, cLgtDirection))^8 * 1.0` (`functions_vegetation.fxh:53-64`), applied `model_common.fxh:713-722`, gated `MATERIAL_CONSTANT(ModelCommon, cSunLitSpot)` | four differences |
| leaf thinning | multiplier `pow(\|N·V\|, leafMask)` (`:325-339`), `AlphaTest(a * cameraAlpha, ref*0.25)` (`:569-573`) | subtrahend `LinearStep(0.30, 0.10, \|N·V\|) * leafMask` (`functions_vegetation.fxh:28-50`) before `AlphaTest(smoothstep(0,0.9,a), ref)` (`model_common.fxh:576-597`) | 1800 viewer keeps the multiplier |
| alpha dithering | — | `ENABLE_USE_ALPHA_DITHERING` → `DitheredClip(Position.xy, Color.a, true)` (`model_common.fxh:592-595`) | |
| alpha-to-coverage | `SoftwareAlphaToCoverage` under MSAA (`:630-636`) | plant `ALPHA_TO_COVERAGE_ENABLED`; tree disabled for forest flicker (`model_tree.fx:39-41`) | |
| terrain tinting | `cUseTerrainTinting` + `cBoostTerrainTinting` (`:210,218`; define default `{ type = bool, default = true }` `:218-224`), boost `:478-484`, blend `:486` | `ENABLE_TERRAIN_TINTING_MATERIAL_PARAMETERS`, `cTerrainTintTex` (`constants.fxh:414`); consumer not located | |
| prop tint | `PROP_TINT_ENABLED` (`:494-506`) | `ApplyPropTint` (`functions_vegetation.fxh:5-24`) | same formula |
| wetness / sheen / wildfire / river plants | — | `WETNESS_ALBEDO_FACTOR cWetnessBaseColorDarkeningGrassPlant/Tree`, `DISABLE_WETNESS_GLOSS` (`model_plant.fx:36-38`); `ENABLE_SHEEN_MATERIAL_PARAMETERS`; `ENABLE_WILDFIRE_EFFECT` for `MODEL_TREE_SHADER` (`model_common.fxh:597+`); `ENABLE_RIVER_PLANT`, `ComputeRiverMovement` (`functions_vegetation.fxh:68-83`, `model_common.fxh:261-262`) | new in 117 |
| SSAO / envmap / zero-gloss spec | `DISABLE_SSAO_SAMPLING` (`:24`), `BRDF_DISABLE_ENVMAP_REFLECTION` (`:21`), `BRDF_DISABLE_SPEC_ON_ZERO_GLOSS` (`:22`) | same (`model_plant.fx:17`, `:12`, `:13`) | identical |
| per-vertex lighting | `BRDF_ENABLE_PER_VERTEX_LIGHTING` (`:28`), consumed `:613-618` | `DISABLE_GLOBAL_ILLUMINATION_PROBES`; LSAO still present | |
| double-sided flip | `isFrontFace` received (`:549`), never used | none | do not add one |

Sun-lit spot: 1800 object space (`originalNormalOS`, `lightDirOS`), `dot(N, L)`, exponent 8.0, intensity 0.4, ungated;
117 world space, `-dot(N, cLgtDirection)`, 8.0, 1.0, gated; both `albedo * (1 + spot)`.

Binary: `searchbytes` for `Boost Terrain Tinting` and `cBoostTerrainTinting` → **0 hits** in the 1800 image; the
parameter binds through the material document and the shader `define` supplies the default. Missing in the 1800 viewer's
`Shaders/Prop.hlsl` on 2026-11-10 (0 hits each): `cBoostTerrainTinting`, sampling of `cOcclusionProbeTex` (built by
`Rendering/Dx12Viewer.OcclusionVolume.cs`, never read), `sunLitSpot`, `ComputeWind`, A2C under MSAA (needs its own
measurement given 117's tree flicker note). Wind constants `cWindDirection`/`cWindStrength` at `constants.fxh:109-110`.

## 9. Vegetation shading delivery: the sun ×3 (2026-11-12, CONFIRMED)

Scope: why trees/bushes/grass rendered over-bright yellow-green / near-white while terrain, rock and sky looked
plausible, over **all** vegetation. Anno 1800 only (117 is deferred).

**Answer.** Nothing in the texture or colour-space chain was wrong. Every prop on a **shipped effect** (`prop_plant.fx`)
had its **sun term ×3**, because the viewer never wrote `cbShadow::cCloudShadows` / `cInvertCloudShadows` and the shipped
formula returns `1 + 1·(1−0)·(2+0) = 3` for a zero block (`functions_shadow.fxh:174-184`, applied at
`functions_lighting_base.fxh:251` and `:283`). The viewer's own `Shaders/Prop.hlsl` (rocks, buildings, the 12 Plant meshes
per island without a matching `.fxo`) has no cloud term.

| # | finding | shipped evidence | viewer | fix |
|---|---|---|---|---|
| R1 | sun ×3 on shipped-effect props: `CalculateCloudShadow(0,0) = saturate(AbsPow(0 − saturate(lerp(1,0,0)), (2+0)·0)) = 1`, `CalculateInverseCloudShadowFac = 3` | `functions_shadow.fxh:157-184`; `constants_shadow.fxh:26-30`; `functions_lighting_base.fxh:251` (`PerVertexSunIntensity * cLgtDiffuse * diffuseColor * sunAOFactor * shadow`), `:283` (`directionalResult * invCloudShadowFac`); `data/config/engine/ambientsettings/local/Moderate_01.xml` `<CloudShadowParams>` x 2, y 1, z 1.025, w 0.2, `<InvertCloudShadows>0</>`, present in all 89 ambient documents | `Dx12Viewer.ShippedPlants.cs::WriteShippedFrame` left `cCloudShadows`, `cCloudShadowsDeltas`, `cInvertCloudShadows` zero | read them in `Environment/AmbientSettings.cs` (`ParseCloudShadows`), carry on `TerrainMesh.CloudShadowParams/.InvertCloudShadows`, write `cbShadow`; with the unbound cloud texture (noise 0) the factor is **1.0**. `ISLAND_CLOUD_SHADOW_OFF=1` reproduces the old block |
| R2 | sway on the process clock: A/A spread up to 1.4 % of island pixels, mean \|ΔRGB\| 29 | `functions.fxh:728-768` (`ComputeWind`), `prop_plant.fx:464-468`, `TRUNK_WIND_DEFLECTION 0.25` (`:37`); `cTimer` is the phase | `cTimer` from `_overlayClock.Elapsed` | `cTimer = SceneSeconds` (`_frozenSceneSeconds ?? _sceneClock`); `--scene-time 1` twice → identical hash |
| R3 | a viewer default reported as data: `tree_fir_03_var1.prp` has no `<cEmissiveColor>` but Object Info showed `2,2,2` | `model_materials.fxh:277-286` (model-effect default 2.0); `prop_plant.fx:607` `Glow = (0,0,0,0)` | `PropDescriptor.ReadMaterial` `Color3(...) ?? new Vector3(EmissiveDefault)` | `PropMaterial.Emissive` is `Vector3?`; default applied once in `Dx12Viewer.PropEmissiveLinear` for `GLOW_ENABLED` model draws, printed `RO-PROP` |
| R4 | 12 Plant meshes per island without a `.fxo` variant (`NF-SHIPPED-VARIANT`): 15.0 % of pixels, mean \|ΔRGB\| 48.7 at 480×270 | `prop_plant.fx:26-29,540-542`; variant from the `.cfg`/`.prp` define set (`FxoFamily.Find`) | fallback in `Dx12Viewer.ShippedPlants.cs` | reported, not fixed |
| R5 | Grass drawn as a model — fixed 2026-11-14, §10.2 (the cGrassViewDistance claim is corrected in §C) | `prop_grass.fx:1-29` → `prop_terrain_object.fxh:411-474` (`:423` `ObjectColor` only), `constants.fxh:151`, `:206`, `prop_terrain_object.fxh:181`, `:229`; 22 of 335 configurations `Type=Grass` | `PropModels.cs` special-cased only `Terrain`/`Plant` | §10.2 |
| R6 | minified cut-out foliage trends pale: atlas `BC7_UNorm 512×512, 10 mips`, mip-0 mean sRGB (0.274, 0.293, 0.261) incl. background | shipped DDS chain unchanged (`docs/audit/READER-DDS-2026-11-10.md` §6) | — | observed only, OPEN |

Not the cause (checked): colour space (`R8G8B8A8_UNORM` upload in `Dx12Viewer.Props.cs::UploadPropTexture`, single
`GammaToLinear` at `prop_plant.fx:563` / `Prop.hlsl:391` = `functions.fxh:107-108`; atlas `BC7_UNorm`); emissive (Plant
never glows; 5 of 335 configs `GLOW_ENABLED`, all `SimplePBR` dlc03 snow trees authoring `<cEmissiveColor>2,2,2</>`);
`FixBC7GlowArtifacts` (`toneMap.x` 0 without `NORMAL_MAP_ENABLED`, `Prop.hlsl:359-390`); alpha ref (every Plant config
authors `<cAlphaRef>` 0.085…0.99 over 235; `prop_plant.fx:569-573`, `Prop.hlsl:330-347`); terrain tint
(`tree_fir_03_var1.prp:31-33` `<cUseTerrainTinting>1</>`, `<cTerrainTintIntensity>0.5</>`, `<cBoostTerrainTinting>0</>`;
175/335 tinted, 0.4…1.0; `UncompressTintColor` `functions_terrain.fxh:95-126`, UV `:145-153`, `TintColorSettings`,
missing atlas → `propTintParams.w = 0`, `Prop.hlsl:499`); exposure (`post exposure 0.63, tone map 1, max linear 0.8,
white 1.3` unchanged).

**Inventory** (`IslandViewer --veg-inventory "<game>" work/veg-diagnostics/veg-inventory.csv`, same reader as the
render): islands **301 / 301 / 0** (walked/decoded/failed); **335** configurations over **334** descriptors;
**2,082,706** placements; 10,749 `.prp` rows; mesh / diffuse NOT FOUND **0 / 0**; tinted 175; `GLOW_ENABLED` 5; authored
emissive 5; Plant normal map 2. Family: `Plant` 235, `Terrain` 73, `Grass` 22, `SimplePBR` 5. Region rows: `data` 6,321;
`dlc12` 1,357; `scenario03` 1,004; `dlc06` 589; `dlc03` 554; `dlc01` 370; `eoy21` 219; `scenario02` 217; `scenario04` 118.
Every placement has `Color = (1,1,1,1)` (`distinctColours = 1`); the `.prp` `<Colors>` palette was not consumed
(`RO-PROP prop-colors`). Files: `work/veg-diagnostics/veg-inventory.csv`, `veg-inventory.models.csv`.

**Diagnostics** `--debug-veg <mode>` (routes Plant onto `Shaders/Prop.hlsl`, `propAO.w`): `unlit` (`prop_plant.fx:563,578,486,611`),
`diffuse` (`:563`), `material` (`:578`), `no-tint` (`:473-490`), `no-emissive` (`model_common.fxh:428-430,466,516-528`),
`ambient` (`functions_pbr_lighting.fxh:74`), `direct` (`:336`, `functions_lighting_base.fxh:251`). Gallery
`work/veg-diagnostics/region-<region>.png` (camera rule: first placement + 8 WS, distance 55, pitch 38° — viewer
diagnostic rule), `stage-fir-<mode>.png`.

**Frames** (`moderate_l_01_river_01`, 480×270, `--scene-time 1`, `tools/framehash.ps1`, `tools/frame-diff.ps1`):
`--no-props` `93041F9B0132` before = after; props before `C4CD05432D42` (unreproducible); after `4CD7EDA603B7` twice;
A/A before 1,830 of 129,600 px (1.41 %), mean 29.2, max 210; before → after 17,026 of 129,600 (13.14 %), mean 115.9,
max 391, bbox x 84…393, y 51…263; control `ISLAND_SHIPPED_PLANTS=0` `2C085474B7AE` both. Per region (320×180,
`cloud-<region>-before/after.png`, `cloud-hashes.txt`), 9/9 change: `data` 5,941 of 57,600 (10.31 %) 105.1; `dlc12` 6,437
(11.18 %) 68.3; `eoy21` 6,836 (11.87 %) 101.6.

Corrections made then: `DELIVERY-LIGHTING-2026-11-10.md` §24/§48 ("zero block = no cloud shadow") and
`ENGINE-SHADOWS.md` §562 (default `{0,0,1e-4,0}` "off") — both give factor 3 (§C row C6).

Remaining then: `NF-SHIPPED-VARIANT` (R4); `Type=Terrain` vegetation (73 configs) not diagnosed; `cCloudTex` (t9,
`constants_shadow.fxh:314`) has no recovered producer, so cloud shadows cannot darken; wind strength fields not written
(deterministic phase only); R6; dlc03 snow terrain clipping (out of scope). Not verified: per-region framing may miss
the prop (dlc03); the cloud texture bind; the 301-island render gate and omission baseline (they run on
`src/IslandEditor.Viewer/bin/Debug`, not built into).

**`cCloudTex` producer is dead (2026-11-28).** The name string at `0x14520ac80` has **0 references** outside
`.pdata`: no constant binder and no texture producer exist in the shipped code. The cloud texture therefore
cannot be bound, cloud shadows cannot darken, and the viewer's omission is correct. This is a bounded
`NOT FOUND`, not a missing data file.

## 10. Viewer delivery

### 10.1 Prop-set reader and reports (2026-11-12)

- `src/IslandEditor.Sequence/PropSetDocument.cs` reads sections, the five floats, every `<Prop>` (seven fields) and
  `<GroundTypes>`; absent stays `null`. `IslandVegetationPropSet.Set` carries it; `IslandSceneLoader.ReadVegetation`
  parses once per island; `IslandSceneLoader.PropSetLists` unchanged.
- `PropModels.ReportVegetationSet` prints per island the totals, one line per section and per ground type with this
  island's material ids. `RO-PROP-SET` and `RO-PROP` (`prop-colors`) kept.
- `SequenceCore --corpus` appends `vegetationSections`, `vegetationProps`, `vegetationGroundTypes`,
  `vegetationGroundTypesWithoutMaterial` and a "Vegetation scatter inputs" section. No `ISLAND_SCATTER` switch then.
- Gates: build 0/0 (`-p:BaseOutputPath=%TEMP%\opencode\wbuild-scatter\bin\`); tests **430/430** (418 + 12
  `PropSetDocumentTests`, `artifacts\wtest-scatter\bin\`); corpus **301/301**, 6/6 sets parsed, 720 section rows, 443
  prop rows without `<GroundType>`, 0 pairs without material; omission codes vs `OMISSION-BASELINE-2026-11-07-b.json`:
  no new code (`RO-PROP-SET` 1, `RO-PROP` 4); frames `tools\scatter-region-frames.ps1` **9/9 identical** (320×180):
  `moderate_l_01_river_01` `894CFB28E323`, `moderate_c_01` `8070FA4077F5`, `colony03_a01_04` `4B9914A1A8B2`,
  `colony02_m_04` `157BC955B113`, `colony01_c_01` `CABA272C023E`, `ggj_l_01` `F4756780807B`, `scenario02_l_01`
  `70E12B4D2845`, `scenario03_l_04` `752381572075`, `hub_island_01` `24565C94EA37`.
- Population: **110** islands select `Colony` (31 props), **64** `Moderate` (23), **32** `Colony02` (56), **27** `Arctic`
  (7), **3** `DLC10_Scenario02` (10), **4** `None`, **61** none (`RO-PROP-SET`); all 232 with props have a material for
  every ground type.
- `moderate_l_01` report (material set `terra_01.xml`, 25 of 37 materials declare a ground type): set `Moderate`, 3
  sections, 23 props, 15 ground types; Large 7 (Grass 3, Bigbushes 2, Bushes 2, 4 scale ranges), Medium 6 (4/1/1, 2
  ranges), Small 10 (5/3/2, 5 ranges); Bigbushes 6 props on material 16, Bushes 5 on 10, Grass 12 on 11; then
  `RenderOmission … read … but not scattered` (2026-11-12; the generated-prop implementation is in the primary doc).
- Reproduce: `dotnet build src\IslandEditor.Viewer\IslandEditor.Viewer.csproj -c Debug -p:BaseOutputPath="$env:TEMP\opencode\wbuild-scatter\bin\"`;
  `dotnet test tests\IslandEditor.Tests\IslandEditor.Tests.csproj -c Debug -p:BaseOutputPath="artifacts\wtest-scatter\bin\"`;
  `SequenceCore.dll --corpus <game> "$env:TEMP\opencode\corpus-vegetation.md"`; `IslandViewer.dll <game> moderate_l_01 --dump-props`.

### 10.2 Grass on the shipped `prop_grass` effect (2026-11-14)

`Type=Grass` props draw with the compiled `prop_grass` effect through the `FxoFamily` variant path. Code:
`src/IslandEditor.Viewer/Rendering/PropGrassEffect.cs` (new), call sites in `Rendering/Dx12Viewer.Props.cs`, `<GrassTint>`
read in `PropModels.cs`; reuses (does not edit) `Rendering/Dx12Viewer.ShippedPlants.cs` members (`WriteShippedGlobalTables`,
`EnsureShippedFrameResources`, `WriteShippedFrameOnce`, …).

Effect (`prop_grass.fx:1-29` over `include/prop_terrain_object.fxh`): `ENABLE_PROP_Y_SCALING`, `ENABLE_PROP_WIND_MOVEMENT`,
`ENABLE_PROP_VISIBILITY_TEST`, `ENABLE_USE_ALPHA_DITHERING`, `DISABLE_GRASS_NORMAL_MAPPING`, `BRDF_DISABLE_SPEC_LIGHTING`,
no shadow casting (`prop_grass.fx:11-14` leaves `ENABLE_PROP_SHADOW_CASTING` commented — engine behaviour). Technique
`GrassDefault` (`:935`): slot 1 `sbGrassWithoutZPrePass` opaque, slot 2 `sbGrassAlpha` premultiplied during an LOD fade.

| term | line | viewer |
|---|---|---|
| `objectScale.y` = coverage | `:288-291` | from the `.tmc` `<Coverages>` byte |
| `ComputeWind`/`ComputeFieldWind` | `:342-358` | runs; `cbPerFrame cWindDirection/cWindStrength/cAccumulatedWind` from the wind work |
| clip | `:37,419-421` | `min(cAlphaRef * NO_AA_ALPHA_REF_MULTIPLIER, 0.9)`; shipped `cAlphaRef` 0.303, no MSAA → 0.9 |
| albedo | `:423-426` | `AirQualityAlbedoModify(diffuse) * ObjectColor.rgb * ColorBoost`, no `cDiffuseColor` |
| lighting | `:461-474` | `PbrLighting`, gloss 0, no spec/normal map |

**`cGrassTint`** (`constants.fxh:206`, read `prop_terrain_object.fxh:181` as `lowQualityAlbedo`): ambient `<GrassTint><r/><g/><b/>`,
read in `PropScene.ReadGrassTint` from `IslandAmbient.Path`. 3 of 116 extracted `ambientsettings/**` documents carry it
(`local/colony_02_scenario02.xml` → `0.529412 0.376471 0.239216`, `local/colony_02_movie_city_test_oliver.xml`,
`local/south_america_caribic_ggj.xml`); the other 113 → `RO-PROP-GRASS-TINT` and identity `(1,1,1)`, exact because the
consumer `lerp(cGrassTint * albedo, albedo, GetAirQuality())` with `abs(cAirQuality)` = 1 returns the albedo.

**`cGrassViewDistance`** (`constants.fxh:151`): **NOT FOUND** in shipped data. The engine fills it from the terrain-scene
object `0x1462bc758+0x150` (cbPerFrame fill `141e68416`, `docs/anno1800/engine/ANNO1800-CBPERFRAME-FILL.md:33`); its
only consumer `GetDistanceAlpha` (`prop_terrain_object.fxh:219-233`) is called only from commented-out code
(`:487-497`, `:791-801`), so it cannot change a pixel. Written 0, `RO-PROP-GRASS-VIEWDISTANCE`. **No distance fade
exists in this shader version** (§C row C5).

**Conclusion (2026-11-28):** `cGrassViewDistance` is **filled** (`0x1462bc758+0x150`, `141e68416`) but its
only consumer is commented out. It is a dead shader path, not a missing value; the viewer's omission and
`RO-PROP-GRASS-VIEWDISTANCE` are correct, so the row is **not a gap**.

Coverage: `.tmc` pages carry one `<Coverages>` byte per ground object (`TerrainBuilder.MeshPages.cs:177-200`); the
engine stores it in scale **y** (`prop_grass.fx:18`; `prop_pebble.fx:16-18`, "scale.y holds the coverage"). The viewer's
ground-object path had it in colour alpha (`Program.Viewer.cs AddGroundObjects`); `PropGrassEffect.GrassScaleAndColour`
moves it to `objectScale.y` for `GroundObjects` matches. Measured 1,489/1,489 on `colony01_l_06_river_01` (0.063 … 1.0,
mean 0.693), 560/577 on `moderate_l_01` (17 PropGrid instances keep `<Scale>`), 1,373/1,448 on `ggj_l_01`.

Per island (`shipped  prop_grass: <N> Grass mesh(es) … through <V> variant(s); <F> left on the model shader`), meshes /
variants / fallbacks: colony01_l_06_river_01 6/1/0; campaign_moderate_player01_01 9/3/0; moderate_l_01 5/2/0;
moderate_l_01_river_01 5/2/0; colony01_l_04 8/2/0; colony01_c_01 6/2/0; scenario02_s_01 1/1/0; scenario03_m_01 3/1/0;
trader_island_02 3/1/0; colony01_l_08_river_01 6/1/0; colony02_l_06 1/1/1; ggj_l_01 6/1/7. Fallbacks are `.cfg` MODEL
parts typed `Grass` with no `.prp` (`data/eoy21/graphics/buildings/storytelling/ruins/ruined_village_04.cfg`),
`NF-SHIPPED-GRASS-VARIANT` buckets. `Type=Pebble` not wired (`prop_pebble.fx`, `ENABLE_PROP_Y_POSITIONING_BY_SCALE`,
`ENABLE_PROP_SHADOW_CASTING`); 0 of 335 configurations declare it, `RO-PROP-PEBBLE` guard.

**Correction 2026-11-27 — a Grass reached through a placement `.cfg` PROPCONTAINER.** `PlacementGraphic.Walk`'s
`.prp` branch added a `PlacementPart` without the `.prp` it had just read, so `PropModel.DescriptorPath` was the
enclosing `.cfg` and `PropGrassEffect.CreateShippedGrass` rejected it as "no shipped .prp" before it ever matched a
variant. That is the `mining_blocker_colony02_*.cfg` case (the station placement draws its grass through
`grass_moderate_05.prp`, and the model is shared with the `main_left` placement, which is why the report named
`main_left.cfg`). `PlacementPart.PropDescriptorPath` now carries the `.prp`, `PropModel.PropDescriptorPath` records it,
and the resolver reads that document for both the define set and `cbMaterialPropTerrainObject`. Measured on
`colony02_3rdparty10_01` (`--target 84.2,0.9,160.4 --distance 10 --pitch 20 --scene-time 100 --no-water`,
960x540): before 20 Grass mesh(es) / 3 variants / 3 fallbacks (10,970 instances, 2,043 drawn in 6 batches); after
23 / 5 / 0 (11,052, 2,046 in 8). Frame diff 14,782 of 518,400 px = 2.851 %, mean |dRGB| 63.35, bbox x 266..761
y 241..539. The `.prp`'s keys give the local set `{ENABLE_PROP_SHADOW_GPU_CULLING, cUseTerrainTinting}`, which is one
of the 6 shipped `prop_grass` local sets (`engine-shader-cache.tsv`: 576 variants). A `.cfg` MODEL part typed `Grass`
with no `.prp` still falls back, unchanged. The same shape is still in `CreateShippedPlants` (37 Plant mesh(es) report
"no matching .fxo" on that island, first `production_colony02_05_field_01.cfg`; the counter conflates a missing `.prp`
with a genuine variant miss) and was not touched. Population gate: the 145 island renders and the all-island
`--dump-props` were **not** re-run for this correction.

Frames (`--scene-time 100 --size 1280x720`, vs `ISLAND_SHIPPED_GRASS=0`, water off `--no-water`, `ISLAND_NO_WATERFALLS=1`):
colony01_l_06_river_01 `892595B3441295703E7D43EA175F2FE2` vs `ED035A8384EDE53039F7F4226DDAA800`, 2,005 px = 0.218 %, mean
14.84, bbox x 270..937, y 164..609, sky (y<144)/sea 0 px; campaign_moderate_player01_01 `DD9DB6F431EDAA2D7E983FCCD34BD19B`
vs `128A40FBF457CBF4EC2A343BC71631C8`, 3,314 px = 0.360 %, mean 9.37, bbox x 257..1003, y 149..672; close-up
`--target 108.5,6,27.5 --distance 10 --pitch 30` 932 px = 0.101 %, mean 47.06, x 549..748, y 617..719. Deterministic.
1,489 cards on a 320 WS island, ~2.6 x 0.7 WS each. Water was off because `CreateWater step 'pso' E_INVALIDARG` and
`Waterfall.hlsl:152:10` implicit-truncation warning aborted device creation in that tree.

Gates: build 0/0 (`%TEMP%\opencode\wbuild-grass5\bin\`); `--debug-device` on `moderate_l_01 --size 320x180`: 9 messages all
`d3d12:989`, 0 ERROR/CORRUPTION; 12 islands 64x64: 39 meshes shipped, 8 fallbacks. Not run: all-island gates, omission
baseline (adds `RO-PROP-GRASS-TINT`, `RO-PROP-GRASS-VIEWDISTANCE`, `RO-PROP-PEBBLE`, `NF-SHIPPED-GRASS-VARIANT`/`-PSO`/`-MATERIAL`/`-CONST`,
removes `RO-PROP-GRASS`). `cbProp.cPropFadeType` (`constants_prop.fxh:23`) still never written by the viewer, so
`sbGrassAlpha` is only reached during an LOD fade.

## 11. Evidence index

| address | role | proving line |
|---|---|---|
| `0x141e029a0` | `CPropSets` serializer | `renderer.c` 331510–331511, 331573, 331868 |
| `0x141e03c50` | `CPropSet::Load` | decompile; `ptrstr 0x1451fa138` |
| `0x141e03a00` / `0x141e03950` | layer / prop loader | `renderer.c` 332147–332151 / 332111–332117 |
| `0x141e038a0` | `Find(name)` | `renderer.c` 332060–332101 |
| `0x141e94360` / `0x141e91ed0` | FileName → `.prp` / loader | `*(lVar10 + 0x20) = FUN_141e91ed0(...)` |
| `0x141eff7d0` / `0x141eff420` | apply set / install containers | `*(lVar8 + 0x48) = puVar6`; `renderer.c` 141eff420..141eff7c1 |
| `0x141c62d70` / `0x141dbe330` | name caller / `"Default"` fallback | `FUN_141eff7d0(*(lVar5 + 0x88), param_2)`; `&DAT_14506b408` |
| `0x141171990` | reads `VegetationPropSetName` | `0x141171bc3`, `0x141171f67` |
| `0x141c34cd0` / `0x141c720f0` / `0x141c72190` | settings ctor / defaults / XML loader + squaring | `FUN_141c720f0(param_1 + 0x12)`; 22 stores; `renderer.c` 65361–65368, 65431–65441 |
| `DAT_1462bc5e8` | `CEngineSettings` singleton | `renderer.c` 34467, 49831 |
| `0x141da57b0` / `0x141da6d90` | per-frame caller / fade+LOD | `141da5961`, `141da596b`; `renderer.c` 270369–270380, 270408–270452; `0x141da6fff`..`0x141da7020` |
| `0x141e50380` | LOD index, far fade, cull | `DAT_1462bc5e8+0xd4`, `10000` |
| `0x141eba140` / `0x141c72490` | cell size / cluster scale | decompiled; `renderer.c` 65449–65468 |
| `0x141f20845` / `0x141f08450` / `0x141f08520` / `0x141f095e0` | `cPropFadeType` / LOD pair / mirror fill / upload | §6.8 |
| `0x141d4d050`, `0x1451f4f30` | input-layout builder, DXGI table | §7.1 |
| `0x141efd4a0`, `0x141f028c0`, `0x141e949c0`, `0x141e952a0`, `0x141e945b0`, `0x141f1cd50`, `0x141e8ee40` | scatter chain | §4 |
| `0x1451f17f0`, `0x1450b8fd0`, `0x14506b408`, `0x14550d794`, `0x14550de54`, `0x145150d40` | strings / constants | `ptrstr` / `hex` / `xref` |

IMPL reproduce (project `ghproj_cfg`, disposable; `ANNO_LOCK_WAIT=180`): `RdaConsole.exe extract $game "data/shaders/fx"`
and `"data/shaders/include"` into `%TEMP%\opencode\propre-src`; `hex 1451f4f30 80`; `decomp 141d4d050`;
`decomp 141da6d90 141e50380 141eba140 141de3b60`; `decomp 141f200c0 141f08450 141f08520 141f095e0`;
`disasm 141f200c0 141f20900`; `Select-String` scans over the 156 files. No debugger was attached.

## 12. Additional carried detail

- **DXGI table `0x1451f4f30`** (`DXGI_FORMAT` by index, `(&UNK_1451f4f30)[…]`): 0 `R32_FLOAT`(41), 1 `R32G32_FLOAT`(16),
  2 `R32G32B32_FLOAT`(6), 3 `R32G32B32A32_FLOAT`(2), 4 `R16G16_FLOAT`(34), 5 `R16G16B16A16_FLOAT`(10),
  **6 `R8G8B8A8_UNORM`(28)** (`[6]=28=R8G8B8A8_UNORM`), 7 `R16G16_SINT`(38), 8 `R16G16B16A16_SINT`(14), 9 `R16G16_UINT`(36),
  10 `R16G16B16A16_UINT`(12), 11 `R32_SINT`(43), 12 `R32G32_SINT`(18), 13 `R32G32B32_SINT`(8), 14 `R32G32B32A32_SINT`(4),
  15 `R32_UINT`(42), 16 `R32G32_UINT`(17), 17 `R32G32B32_UINT`(7), 18 `R32G32B32A32_UINT`(3), 19 terminator. Absent:
  `R8G8B8A8_SNORM`, `R8G8B8A8_UINT`, `R8G8B8A8_SINT`; IA does the `c/255`.
- **`DitheredClip` matrix**: `m[0]=(a,b)`, `m[1]=(c,d)` (row-major); `px = input.position.xy` = `SV_Position.xy`, pixel centre.
- **`cbProp` mirror**: `GetPropInstanceData` (`functions_prop.fxh:11-19`) reads `instanceID * 4 + 0..3`; `cPropFadeType` at
  `include/constants_prop.fxh:23` is the float after the array (`constants_prop.fxh:18-24`, `constants_prop.fxh:21-23`).
- **Stale square value**: with the old C2 reading `+0x9c` would hold `800² = 640000`. `<ObjectViewDistance>` writes
  `CEngineSettings+0x98` (`renderer.c:65362`); `LOD0..4` at `CEngineSettings+0xc0..+0xd0`; LOD bits `renderer.c:270450-270452`;
  `FUN_141e50380` call `renderer.c:270434`. Split: the `d²·m` / `d²·240` choice is LOD/cull only.
- **Cluster cell**: `FUN_141de3b60` = `pow2(settings+0x16c)·512/height`.
- **`0x141e94360` helpers**: `FUN_140051850(auStack_38,L"test_data")` and `FUN_140051a30(lVar10,auStack_38) == -1` (not a
  test prop). Other carried tokens: layer `Radius` at `layer+0x00`, `Probability` at `Prop+0x4c`, size layers at
  `CPropSet+0x20/+0x50/+0x80`, `FUN_140077c70(param_2,"FileName",param_1)`, `FUN_14008c250(auStack_428,"GroundTypes",0)`,
  `ClusterStartDistance²`, `ClusterViewDistance²`, `settings[1]`, `param_5` (alphaOut of `0x141e50380`); viewer input
  `scene.PropFiles` + `scene.PropInstances` in `src\IslandEditor.Viewer\PropModels.cs`, classification by `descriptor.Type`.
  Evidence was gathered from `<game>\maindata`.
- **Generated buffers**: `FUN_141f028c0` queues a 0x28-byte record per (chunk, section) at `propGrid+0x290`; `FUN_141efd4a0`
  consumes up to 6 per frame through `FUN_141f02fa0`; `FUN_141e952a0` returns the generated buffer and its staging buffer
  (`0x8378`/`0x8390` vectors in the manager). Density MRT handle `manager+0x8368`; `cbPropGenerate` lives at
  `CPropManager+0x310`; rect args are two `float2*`; the vegetate dispatch is `(*(device+200))(plVar3,8,8,1)`;
  `cTerrainSize.zw` is `1/extent`; vegetate thresholds `<VegetateThresholdMin>/255`, `<VegetateThresholdMax>/255` (the
  document omits `<VegetateThresholdMin/Max>`); the hexagon ratio is `sqrtf(3.0)*0.5*0.75`, no constant in `.rdata`;
  `GeneratedProp.Material` is the slot index; `MAX_NUM_PROP_CONSTANTS` from `include/constants_prop.fxh:9,12`;
  block walk `include/functions_terrain_internal.fxh:106`. Object-quality multiply site `0x141e954f4`.
- **Palette test (superseded, §C C4)**: tested candidates `floor(x)%n`, `floor(z)%n`, `(floor(x)+floor(z))%n`,
  `(floor(x)^floor(z))%n`, `TeaRand(x*100, z*100) % n` etc. (`include/functions.fxh:645-658`), `i % n`; best 57.5 % vs
  55.5 % baseline (two-entry), 50.9 % index-modulo; 348 / 121 / 34 instances of two/three/four-entry props. Palette
  colours are `n/255` in the `.prp`.
- **Delivery-vegetation extras**: `<cDiffuseColor>` multiplies on the model path only; `prop_terrain_object.fxh:423`
  (`ObjectColor` only) and `prop_terrain_object.fxh:229` (the old `cGrassViewDistance` use, §C C5); tint UV
  `functions_terrain.fxh:145-153`; the inventory walks every `.a7m` through `IslandSceneLoader`, resolves with
  `PropScene.ResolveDescriptor`/`ResolveTexture`; R4 path also runs `PbrLightingPerVertex`; `GammaToLinear(cPropDiffuseTex)`
  = `diffuse` mode; Object Info prints `(none)` for absent emissive; `PropGlowEnabled` requires Glow **and** a model
  family (`Type=SimplePBR` snow trees); `toneMap.x` set in `Dx12Viewer.Props.cs::WriteInstanceConstants`;
  `FixBC7GlowArtifacts(normal.b)` not reached — the foliage mask is `COLOR0.x`, not `normal.b`; atlas is not `_SRGB`;
  `<GLOW_ENABLED>1</>` 5, `<cNormalMapEnabled>` / `NORMAL_ENABLED` 2. Frame files `work/veg-diagnostics/cloud-<region>-before.png`
  / `-after.png`, `work/veg-diagnostics/cloud-hashes.txt`, `work/veg-diagnostics/stage-fir-<mode>.png`,
  `work/veg-diagnostics/veg-inventory.models.csv`; corrected docs `docs/audit/DELIVERY-LIGHTING-2026-11-10.md`,
  `docs/anno1800/engine/ENGINE-SHADOWS.md`.
- **Grass extras**: the validation advisory is `CheckFeatureSupport`; the `<GrassTint>` survey was over
  `data/config/engine/ambientsettings/**`; `enginesettings/default.xml`, `material_sets/*.xml` and ambient documents carry
  no grass view distance; supersedes the R5 row of `docs/audit/DELIVERY-VEGETATION-2026-11-12.md`.
- **Scatter gates extras**: omission comparison of `summary.json` `codes` against
  `docs/evidence/1800/audit/OMISSION-BASELINE-2026-11-07-b.json`; frames via `tools\framehash.ps1` vs stored
  `work\veg-diagnostics\cloud-<region>-after.png`. CBPROPGENERATE answered the question left open by
  `docs/anno1800/scene/VEGETATION-SCATTER-2026-11-12.md` §6.1/§6.2 and `docs/audit/ISLAND-DRESSING-AND-WATER-GAPS-2026-11-12.md` §1.
- **Shading extras**: `UnpackVertexInput` (`prop_terrain.fx`), `UploadRdmMesh`, `RasterizerDescription.CullNone`
  (`Dx12Viewer.cs:937-949`), `src\IslandEditor.Viewer\Rendering\Dx12Viewer.cs`, `PropMaterial.NormalPath`, `MetallicPath`;
  SimplePBR gloss is `normalTex.a` alone (`cGlossinessFactor` dead); `psBaseDiffuse` reads `VSOutModel.TexCoord` z;
  `InitPbr` reads `cModelMetallicTex.r/.a`; `cGlowBrightness` declared at `include/constants.fxh:127`; BC7 softening
  `include/functions.fxh:613-626`; air quality `include/functions_environment.fxh:100-111`; dithering bit
  `include/functions_prop.fxh:95-96`; glow chain `include/model_common.fxh:392-463`, `include/model_common.fxh:469`,
  defaults `include/model_materials.fxh:269-285` (`include/model_materials.fxh`); tangent forms `(T,B,N)` Plant and
  `(T,N,B)`+`.rbg` Terrain; channels `.y/.z/.w` never read (scan of `Attributes.<channel>`, only `Attributes.x`); absence
  scan pattern `\bterm\b` over `data/shaders/fx/*.fx` and `data/shaders/include/*.fxh` (`include/functions.fxh:634`
  matrix). A dead `.prp` key becomes an unused `#define`. Scan frames were `RSP`/`RBP`. Viewer `clamp(...)` yields 0 outside `R²`.
- **Cross-game extras**: Anno 1800 source `data/shaders/fx/prop_plant.fx`; `clip()` vs A2C; boost `lerp(0.5,tint,4)*0.7`,
  blend `lerp(1,tint,intensity)`; the `define` block `prop_plant.fx:218-224`; 117 files `include/model_base.fxh`,
  `include/model_common.fxh`, `include/functions_model.fxh`, `include/functions_pbr_lighting.fxh`,
  `include/functions_lighting_base.fxh`, `include/functions_wind.fxh`, `include/functions_probe.fxh`,
  `include/constants_probe.fxh` (Anno 117, `docs/anno117/`); the viewer's height texture is the `CoarseHeightMap`.

## C. Corrections

| # | older claim | newer claim (body) | evidence that decided | dates |
|---|---|---|---|---|
| C1 | `PropFadeDistanceMultiplier` scales LOD distance **only** for Grass (2) / Pebble (3); trees (Plant) use raw `d²` (ENGINE-VEGETATION §0/§3.2, decompile `renderer.c` 270430–270432) | types 2/3 use raw `d²`; 0,1,4,5,6,8 are ×multiplier; 7 ×240 (§6.3) | instructions `0x141da6fff LEA EAX,[RCX-2]` / `0x141da7002 CMP EAX,1` / `0x141da7005 JBE 0x141da7020` skip `0x141da700e MULSS XMM2,[RAX+0xbc]` (IMPL A.5, `ENGINE-PERFORMANCE-2026-11-13.md` §4.4(b)) | 2026-11-07 → 2026-11-13 |
| C2 | "stale-square quirk": `+0x91` gates squaring to the binary path, so XML leaves `+0x94/+0x9c/+0xa4/+0xac/+0xd4..` at 800/800/200/800, 20/60/140/200/400; tier radii with `OV = 800`: `73.0 / 113.1 / 146.1 / 178.9 / 178.9` (ENGINE-VEGETATION §3.1/§3.4, IMPL A.2/A-4) | `+0x91` is read-vs-write; squares recomputed every load (§6.1) | `AGENTS.md` worked example: `FUN_140090960` formats vs `strtod` on `+0x91` in `FUN_141c72190`; `ENGINE-GRAPHICS-SETTINGS.md` corrected | 2026-11-07 → later (AGENTS.md) |
| C3 | the scatter's CPU parameter block is NOT recovered; "do not ship a scatter" (VEGETATION-SCATTER §0/§6.1) | every `cbPropGenerate` field located (§4.2) | writer instructions `141e954ed`…`141e95631` | 2026-11-12 (same day, later doc) |
| C4 | palette entry is a random draw with an unseen seed; prop pick / scale / yaw not located (VEGETATION-SCATTER §6.3/§6.4, CBPROPGENERATE §5.1) | deterministic 4-round `TeaRand` hash of the record position; palette `hash & 0xf` | `FUN_141f02fa0` instructions (primary `GENERATED-PROP-PLACEMENT-2026-11-27.md`); the old test used one round | 2026-11-12 → 2026-11-27 |
| C5 | `cGrassViewDistance` drives `fadeEndDistance = f * cGrassViewDistance`, beyond which grass is drawn as the flat `cGrassTint` (DELIVERY-VEGETATION R5) | `GetDistanceAlpha` is only called from commented-out code; no distance fade in this shader version | `prop_terrain_object.fxh:219-233`, `:487-497`, `:791-801` (DELIVERY-GRASS §2) | 2026-11-12 → 2026-11-14 |
| C6 | a zero cloud-shadow block means factor 1 / "cloud shadows off" (`DELIVERY-LIGHTING-2026-11-10.md` §24/§48, `ENGINE-SHADOWS.md` §562 default `{0,0,1e-4,0}`) | factor is 3 | `functions_shadow.fxh:157-184` (DELIVERY-VEGETATION §7) | 2026-11-10 → 2026-11-12 |
| C7 | `prop_sets.xml` has 5 PropSets and 9 GroundTypes (ENGINE-VEGETATION §1.4/§4) | 12 sets, 15 ground types in the resolved data25 copy (61,715 B) | archive census over nine copies (VEGETATION-SCATTER §1); the 2026-11-07 count matches an older copy | 2026-11-07 → 2026-11-12 |
| C8 | packed-normal divisor 255 UNKNOWN (`RdmMesh.cs:355`) | 255 | §7.1 four facts | → 2026-11-13 |
| C9 | thread-group define strings `0x14520b460` (X) / `0x14520b480` (Y) passed to `0x141e08c10` (VEGETATION-SCATTER §6.2) | `FUN_141e08cc0(&list, 0, "PROP_GENERATE_THREAD_GROUPS_X", 0x145208cc8)` / `…_Y` `0x145208cbc`, `LEA`s `0x141e8f863`/`0x141e8f89c` | CBPROPGENERATE §2.4 instructions; both kept, the later one in the body | 2026-11-12 |
| C10 | `FUN_141eba140` returns "a cell-size expression with a 32.0 fallback; `<<5`/FOV term not decoded" (ENGINE-VEGETATION §6) | fully decompiled, 32.0 only on the no-session branch (§6.5) | IMPL A.5 | 2026-11-07 → 2026-11-13 |
| C11 | fade/LOD "trees do not disappear at the ground-cover radius" (IMPL A.8 step 7, based on the old C1 reading) | the fade radius `R` uses `m` for every family; only the LOD/cull `D²` differs by type | §6.2/§6.3 | 2026-11-13 |

## O. Open

| # | item | what was tried |
|---|---|---|
| O1 | consumer of the layer `Radius`/`Threshold*` outside `prop_generate.fx` (2026-11-07 said none found; the GPU pass now consumes them via `cbPropGenerate`) | closed for the scatter; `CreateVegetateMask` `rd3d::CSessionTerrain::CreateVegetateMask` @ `0x141dcd7b0` (`L"TerrainVegetateMask"`, `SessionTerrain.cpp:0x2c2`) — the mask producer — not traced |
| O2 | numeric cluster cell size `FUN_141eba140()` | decompiled; runtime inputs (`viewHeight ≤ 1200`, `settings+0xb0`, `+0x16c`, cluster levels) not captured; `FUN_144b9b450`/`FUN_1443fe4c0` identity INFERRED; no debugger |
| O3 | copy of `inst+0x74` into `*(DAT_1462bc688 + 0x90)` | `FUN_141f08520` copies `param_4` float4s from `*(DAT_1462bc688+0x90) + idx*0x10`, `idx` from `FUN_141da0e70` (`(end−begin)/0x18 * 4`), resized by `FUN_141da0910`; writer not found. Scans `MOVSS …[reg+0x74]`: `0x141d80000–0x141db0000` 3 hits (all in `0x141da6d90`), `0x141e00000–0x141e80000` 3 (incl. `0x141e3c0e5` `MOVSS XMM2,[RDI+0x74]` → `[R14+RCX*8+0x28/0x68/0xa8/0xe8]`, not shown to be props), `0x141e80000–0x141f10000` 16 (all frames); corpus grep 5 hits none in the draw |
| O4 | alpha outside `R²` (no `else` in `0x141da6d90`) | read as "not re-evaluated"; live check not done |
| O5 | writer of previous-LOD bits (`record+0x80 & 7`) | `0x141da6d90` clears only `0x38`; not located |
| O6 | `DAT_1462bc808 + 0x6f8` scale in `0x141c72490` | not traced |
| O7 | writer of material record `+0xbc` (`cMatIDBlockSize` identity) | byte scans §4.8, 0 hits; `.text1` not scanned |
| O8 | which of `CPropManager+0x2e0`/`+0x2e8` wraps `cbPropGenerate`: resolver writes `+0x2e0` (`141e91290 MOV [R14+0x2e0],RSI` after `141e911c4 LEA RDX,[0x14520be20]`) and `cTerrainHeightTex` to `+0x2e8` (`141e90f44 MOV [RAX+0x2e8],R15`), upload uses `141e95639 MOV RCX,[RBP+0x2e8]` + `141e9557b LEA RDX,[RBP+0x2e0]` | data unambiguous; wiring detail open |
| O9 | density MRT descriptor enums (`+0x58 = 0xc`, `+0x60 = 0x200`, `+0x50 = 1`, `+0x54 = 2`) and ping-pong direction | recorded as read |
| O10 | `FUN_141eff210` / `manager+0x1fb` post-process branch in `FUN_141f028c0` | not traced |
| O11 | free-cell bit grid producer (`this+0x1b8`), palette modulo vs clamp | primary doc "Still open" |
| O12 | per-frame wind phase writer (both games); Anno 117 terrain-tint consumer; whether `model_tree_experimental.fx` is used | CROSSGAME §6 (Anno 117 items → `docs/anno117/`) |
| O13 | `cGlowBrightness` value (`constants.fxh:127`), `.prp` key filtering (`FUN_141e9b9b0(path, &defines, …)`, `renderer.c:503940`; matters for `rock_ice_17/19/20` `USE_TERRAIN_TINT 0`), `METALLIC_TEX_ENABLED` on shipped props (`InitPbr` `functions_pbr.fxh:186`), exporter `interpretation` codes 2 vs 6 | IMPL B-1…B-5; B-3 (`P4h_N4b`) closed as authoring metadata |
| O14 | R6 pale minified foliage; cloud texture `cCloudTex` producer; `Type=Terrain` vegetation; per-instance fade alpha ramp in the viewer | §9, §6.11 |
| O15 | all-island gates for the grass change; omission baseline | §10.2 |

## Z. Proposed ledger rows

| item | state | evidence | owner |
|---|---|---|---|
| prop_sets.xml reader (`PropSetDocument`) | have | §2, §10.1, 301/301 corpus | VW |
| `cbPropGenerate` fill from shipped data + Object quality | have (recovered) | §4.2 | VW |
| generated-prop placement (hash pick/scale/yaw/palette) | have (primary doc) | `FUN_141f02fa0` | VW |
| per-instance `<Colors>` palette | have via `hash & 0xf` (primary) | §5 | VW |
| distance cull `ObjectViewDistance` + type scale | have | §6.11 | VW |
| per-instance fade alpha ramp + `DitheredClip` | missing | §6.2, §6.6 | VW |
| cluster cell-size clamp on `R` | missing (value OPEN) | §6.5, O2 | VW |
| cloud-shadow block from ambient | have (factor 1, no cloud texture) | §9 R1 | VW |
| `cCloudTex` producer | missing / NOT FOUND | §9 | DS |
| `prop_grass` effect | have (39/47 meshes on 12 islands) | §10.2 | VW |
| `cGrassViewDistance` | NOT FOUND (no pixel effect) | §10.2 | — |
| `Type=Pebble` effect | missing (0 configs use it) | §10.2 | VW |
| Plant meshes without `.fxo` variant (`NF-SHIPPED-VARIANT`) | missing | §9 R4 | VW |
| packed-normal divisor 255 | have | §7.1 | VW |
| `TerrainVegetateMask` producer | missing | O1 | DS |

## N. Not carried

| tokens | reason |
|---|---|
| `constants_prop.fxh:19` `constants_prop.fxh:20` `constants_prop.fxh:22` `constants_prop.fxh:24` `functions.fxh:140` `functions.fxh:141` `functions.fxh:631` `functions.fxh:632` `functions.fxh:633` `functions.fxh:635` `functions.fxh:636` `functions.fxh:637` `functions.fxh:638` `functions.fxh:639` `functions.fxh:640` `functions_lighting_base.fxh:283` `functions_prop.fxh:214` `functions_prop.fxh:215` `functions_prop.fxh:216` `functions_prop.fxh:217` `functions_terrain.fxh:297` `functions_terrain.fxh:300` `functions_terrain.fxh:302` `model_common.fxh:394` `model_common.fxh:424` `model_common.fxh:430` `model_common.fxh:433` `model_common.fxh:435` `model_common.fxh:436` `model_common.fxh:438` `model_common.fxh:460` `model_common.fxh:466` `model_common.fxh:472` `model_common.fxh:516` `model_common.fxh:520` `model_common.fxh:526` `model_common.fxh:527` `model_common.fxh:532` `model_common.fxh:536` `model_common.fxh:538` `model_plant.fx:12` `model_plant.fx:13` `prop_plant.fx:1029` `prop_plant.fx:1034` `prop_plant.fx:1035` `prop_plant.fx:262-321` `prop_plant.fx:330` `prop_plant.fx:331` `prop_plant.fx:332` `prop_plant.fx:334` `prop_plant.fx:336` `prop_plant.fx:338` `prop_plant.fx:346` `prop_plant.fx:347` `prop_plant.fx:348` `prop_plant.fx:349` `prop_plant.fx:351` `prop_plant.fx:352` `prop_plant.fx:370` `prop_plant.fx:38` `prop_plant.fx:419` `prop_plant.fx:420` `prop_plant.fx:422` `prop_plant.fx:450` `prop_plant.fx:454` `prop_plant.fx:471` `prop_plant.fx:476` `prop_plant.fx:478` `prop_plant.fx:480` `prop_plant.fx:481` `prop_plant.fx:482` `prop_plant.fx:486` `prop_plant.fx:488` `prop_plant.fx:492` `prop_plant.fx:496` `prop_plant.fx:498` `prop_plant.fx:500` `prop_plant.fx:502` `prop_plant.fx:504` `prop_plant.fx:526` `prop_plant.fx:567` `prop_plant.fx:570` `prop_plant.fx:573` `prop_plant.fx:578` `prop_plant.fx:639` `prop_plant.fx:780` `prop_plant.fx:952` `prop_plant.fx:967` `prop_simple_pbr.fx:166` `prop_simple_pbr.fx:213` `prop_simple_pbr.fx:216` `prop_simple_pbr.fx:217` `prop_simple_pbr.fx:236` `prop_simple_pbr.fx:238` `prop_terrain.fx:373` `prop_terrain.fx:405` `prop_terrain.fx:406` `prop_terrain.fx:409` `prop_terrain.fx:411` `prop_terrain.fx:412` `prop_terrain.fx:416` `prop_terrain.fx:419` `prop_terrain.fx:422` `prop_terrain.fx:426` `prop_terrain.fx:428` `prop_terrain.fx:429` `prop_terrain.fx:438` `prop_terrain.fx:444` `prop_terrain.fx:457` `prop_terrain.fx:462` `prop_terrain.fx:464` `prop_terrain.fx:475` `prop_terrain.fx:477` `prop_terrain.fx:480` `prop_terrain.fx:482` `prop_terrain.fx:486` `prop_terrain.fx:489` `prop_terrain.fx:564` `prop_terrain.fx:566`  | **duplicate in short form**: each single-line cite is carried in §6–§8 as `file:line` once and then `(:line)` / a range after the same file name (e.g. `prop_plant.fx:578` appears as `(:578)` in §7.4, `model_common.fxh:430` inside `:428-430`, `prop_plant.fx:262-321` as `ComputeAmbientOcclusion` `:262-321`, `model_plant.fx:12`/`:13` in the §8 table). The Anno 117 cites stay in `docs/anno117/` / the source |
| renderer.c lines 270371, 270377, 270409, 270410, 270411, 270414, 270416, 270421, 270426, 270431 | duplicate: the same decompile is cited by range `renderer.c` 270369–270380, 270408–270452 in §6.2/§6.3 |
| `+0x94/+0x9c/+0xa4/+0xac/+0xd4..+0xe4` | superseded (C2 stale-square reading), the offsets are in the §6.1 table |
| 1180 | typo in the source for "1800" (`SequenceCore --find` comment) |
| 847857 | not a number: the cite pair `prop_plant.fx:847,857` (§6.10) |
| `docs/anno1800/engine/ENGINE-VEGETATION.md`, `docs/anno1800/engine/ENGINE-PROP-SHADING.md`, `docs/anno1800/engine/ENGINE-GRAPHICS-SETTINGS.md` | cross-links between the merged sources; replaced by this doc / `ANNO1800-12-PROPS-RENDER.md` / `ANNO1800-17-GRAPHICS-SETTINGS.md` |

