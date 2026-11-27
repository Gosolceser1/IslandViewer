# ENGINE-VEGETATION — how the engine places and fades vegetation

Game: 1800        Topic: engine
Status: current
Last verified: 2026-11-07 (mtime)
Supersedes: -        Superseded by: -

Scope: the terrain vegetation / forest system of `Anno1800.exe` as shipped in `<game>\maindata`, and
what the viewer must change to draw the forest as its own layer.

Every claim below is either **proven** (address + the line that proves it) or explicitly marked
**inferred** / **UNKNOWN**. Evidence came from `ghproj_session` (PyGhidra, 272,473 functions) and
from the dumps in `%TEMP%\opencode\annore\corpus\` (`named.c`, `renderer.c`).

---

## 0. Summary — the two things that matter

1. **The forest is data, not a runtime scatter.** Every prop the engine draws on an island is a
   record in the island document's `PropGrid` (`FileNames[i]` + `Instances[j]`), which the viewer
   already reads (`IslandSceneLoader.ReadPropGrid`). `prop_sets.xml` is the *palette* for the
   ground-cover scatter and for regrowth — it does **not** decide where a shipped tree stands.
2. **`PropFadeDistanceMultiplier` does not scale all vegetation.** It is applied **only to prop
   types `Grass` (2) and `Pebble` (3)**. Trees are type `Plant` (1) and are *not* scaled by it.
   A third constant, `240`, is applied to type `Decal Detail` (7). Everything else uses raw
   distance.

Both are address-proven below.

---

## 1. The chain: `VegetationPropSetName` → prop set → prop files

### 1.1 `prop_sets.xml` → `CPropSets` (map of name → prop set)

| Address | What it is | Proof |
|---|---|---|
| `0x141e029a0` | `CPropSets` serializer (vtable `0x1451fa158` slot 6) | `renderer.c` 331510–331511: `FUN_14008c250(auStack_428,"PropSets",0)` and `FUN_14008c250(auStack_428,"GroundTypes",0)` must both succeed before anything is parsed |
| `0x141e038a0` | `CPropSets::Find(name)` | `renderer.c` 332070–332101: `std::map` lower_bound over `param_1+0x58`, returns `node+8` |
| `0x141e03c50` | `CPropSet::Load` | `renderer.c` 331573 `FUN_1443d8d00(puVar8,"PropSet",uVar20)` selects the `PropSet` child, then see below |

`CPropSet::Load` @ `0x141e03c50` is the three-layer proof:

```
FUN_140077b40(param_2,&DAT_145050348,param_1);      // <Name>  → propSet+0x00
ppuVar9 = &PTR_s_Large_1451fa138;                    // 3 names
lVar10  = 3;
do { ... FUN_141e03a00(lVar7,param_2); ...           // load one layer
     lVar7  = lVar7 + 0x30;                          // layer stride 0x30
     ppuVar9 = ppuVar9 + 1;
     lVar10 = lVar10 + -1; } while (lVar10 != 0);
```

`ptrstr 0x1451fa138`:

```
[0] 0x1451fa138 -> "Large"
[1] 0x1451fa140 -> "Medium"
[2] 0x1451fa148 -> "Small"
```

So `CPropSet` = `{ std::string Name @0x00; Layer Large @0x20; Layer Medium @0x50; Layer Small @0x80 }`,
stride 0x30 each.

### 1.2 Layer and per-prop fields

`0x141e03a00` (`renderer.c` 332147–332151) — the layer record:

| Line | Code | Field |
|---|---|---|
| 332147 | `FUN_140090960(param_2,&DAT_1450b8fd0,param_1,param_4,0)` | `Radius` → layer+0x00 |
| 332148 | `FUN_140090960(param_2,"ThresholdMin",param_1 + 4)` | → +0x04 |
| 332149 | `FUN_140090960(param_2,"ThresholdMax",param_1 + 8)` | → +0x08 |
| 332150 | `FUN_140090960(param_2,"VegetateThresholdMin",param_1 + 0xc)` | → +0x0c |
| 332151 | `FUN_140090960(param_2,"VegetateThresholdMax",param_1 + 0x10)` | → +0x10 |

`hex 0x1450b8fd0` = `Radius`. The remaining 0x18 bytes of the 0x30 stride are the
`std::vector<Prop>` (begin/end/cap).

`0x141e03950` (`renderer.c` 332111–332117) — one prop entry, stride **0x60**:

| Line | Code | Field |
|---|---|---|
| 332111 | `FUN_140077c70(param_2,"FileName",param_1)` | `FileName` std::string → +0x00 |
| 332112 | `FUN_140077b40(param_2,"GroundType",param_1 + 0x28)` | `GroundType` std::string → +0x28 |
| 332113 | `FUN_1400903e0(param_2,"Probability",param_1 + 0x4c,0)` | `Probability` int → +0x4c |
| 332114 | `FUN_140090960(param_2,"MinScaleFactor",param_1 + 0x50)` | → +0x50 |
| 332115 | `FUN_140090960(param_2,"MaxScaleFactor",param_1 + 0x54)` | → +0x54 |
| 332116 | `FUN_140077d90(param_2,"AdaptTerrainHeight",param_1 + 0x58,0)` | bool → +0x58 |
| 332117 | `FUN_140077d90(param_2,"Vegetate",param_1 + 0x59,0)` | bool → +0x59 |

`Prop+0x20` is the *resolved* `.prp` pointer, filled by `0x141e94360`: it walks three consecutive
`vector<Prop>` and resolves each entry's `FileName`.

```
plVar11 = plVar8 + 0xf;
do { for (lVar10 = *plVar11; lVar10 != plVar11[1]; lVar10 = lVar10 + 0x60) {
         FUN_140051850(auStack_38,L"test_data");
         if (FUN_140051a30(lVar10,auStack_38) == -1)                  // not a test prop
             *(undefined8 *)(lVar10 + 0x20) = FUN_141e91ed0(param_1,lVar10);
     }
     plVar9 = plVar11 + 3; plVar11 = plVar11 + 6;
} while (plVar9 != plVar8 + 0x1e);
```

Two independent facts come out of this loop: `Prop` stride is **0x60**, and the layer count is
**three** (`+0xf`, `+0x15`, `+0x1b` → `Large`, `Medium`, `Small`), matching the pointer table in
§1.1. `FUN_141e91ed0` is the `.prp` loader.

### 1.3 Name → prop set at island time

| Address | What it is | Proof |
|---|---|---|
| `0x141eff7d0` | "apply this prop-set name to this island's prop layer" | `puVar6 = FUN_141e038a0(lVar1)` (the `CPropSets` singleton) then `*(longlong **)(lVar8 + 0x48) = puVar6;` — the resolved `CPropSet*` is stored on the layer record |
| `0x141c62d70` | caller that passes a **name string** | tail: `FUN_141eff7d0(*(longlong *)(lVar5 + 0x88),param_2);` where `param_2` is the `char*` name |
| `0x141dbe330` | caller with the **fallback** | `FUN_141eff7d0(*(undefined8 *)(param_1 + 0x88),&DAT_14506b408, **(undefined4 **)(uStack_118 + 0xf8));` — `hex 0x14506b408` = `"Default"`. Applied only when the island chunk's `+0x110` is 0, i.e. the island names no prop set |

`0x141dbe330` also applies an island-supplied prop set when one exists:
`FUN_141eff420(*(param_1 + 0x88), *(uStack_118 + 0x110), *(uStack_118 + 0xf8) + 0x30)`.

`VegetationPropSetName` itself is read at `0x141171990`:

```
141171bc3: MOVUPS XMM0,xmmword ptr [0x145150d40]     ; "VegetationPropSetNam"
141171bcd: MOV    ECX,dword ptr  [0x145150d50]       ; "e"
141171bd6: MOVZX  ECX,byte ptr  [0x145150d54]        ; NUL  → 21-byte std::string
141171f67: MOVUPS XMM0,xmmword ptr [0x145150d40]     ; second construction site
```

The 21-byte literal is built into a `std::string` twice and used as a lookup key
(`FUN_1443d8d00` bounded compares, 3 call sites).

### 1.4 The three layers, measured from the shipped XML

`data/config/engine/prop_sets/prop_sets.xml` (the engine's abbreviated `</>` dialect) parses to
5 `PropSet`s, 9 `GroundType`s, and per set three layers:

| PropSet | Layer | Radius | ThresholdMin | ThresholdMax | props | ground types used |
|---|---|---|---|---|---|---|
| `Default` | Large | 0.7 | 100 | 250 | 7 | Grass 12, Bushes 5, Bigbushes 6 |
| | Medium | 1.0 | 50 | 70 | 6 | |
| | Small | 0.8 | 0 | 10 | 10 | |
| `Moderate` | Large | 0.7 | 100 | 250 | 7 | Grass 12, Bushes 5, Bigbushes 6 |
| | Medium | 1.0 | 50 | 70 | 6 | |
| | Small | 0.8 | 0 | 10 | 10 | |
| `Colony` | Large | 0.7 | 100 | 250 | 10 | Bigbushes 13, Bushes 9, Grass 9 |
| | Medium | 1.0 | 1 | 80 | 10 | |
| | Small | 0.8 | 0 | 10 | 11 | |
| `Debug` | Large | 0.6 | 80 | 250 | 5 | Grass/Soil/Sand/Rock/Pebble 3 each |
| | Medium | 0.4 | 50 | 70 | 5 | |
| | Small | 1.0 | 0 | 10 | 5 | |
| `None` | — | — | — | — | 0 | (empty set — the "no vegetation" switch) |

`GroundTypes` (order is the engine's index order): `All, None, Grass, Bushes, Bigbushes, Soil,
Sand, Rock, Pebble`.

`VegetateThresholdMin/Max` and `Vegetate` are read by the binary but **absent from the shipped
XML** — they are optional and fall back to the struct defaults.

### 1.5 The layer that actually holds the forest

`prop_sets.xml` only ever names **grass and bushes** (file dirs `vegetation/grass` 10–12 files,
`vegetation/bushes` 13–25 files). It contains **no tree**. Trees ship separately:

```
data/graphics/props/terrain_props/vegetation/trees/...   88 tree_*.prp in colony01_m_06
data/graphics/props/terrain_props/vegetation/grass/...
data/graphics/props/terrain_props/vegetation/bushes/...
data/graphics/props/terrain_props/vegetation/water/...
```

Trees reach the island through `PropGrid`, not through the prop set. `docs/anno1800/island/PROP-MODELS.md`
measures one shipped island at **1,848 `PropGrid/Instances`, 99 distinct `PropGrid/FileNames`**,
including `tree_moderate_var05_02_lod0.rdm` and `tree_city_cypress_01_lod0.rdm`.

So the viewer's forest layer is a **classification of `PropGrid` instances**, not a scatter.

---

## 2. The instance data

`0x141eff420` is the function that installs an island's prop containers. Container layout
(`plVar6`):

| Offset | Content | Proof |
|---|---|---|
| `+0x18` / `+0x20` | `std::vector` of 0x20-byte `FileName` strings; count `(end-begin)>>5` | `uVar13 = plVar6[4] - plVar6[3] >> 5;` then `FUN_141e91ed0(..., uVar11*0x20 + plVar6[3])` |
| `+0x30` / `+0x38` | `std::vector` of loaded `.prp` pointers, same count | `*(undefined8 *)(plVar6[6] + uVar11 * 8) = uVar10;` |
| `+0x00` / `+0x08` | instance array, stride **0x58** | `lVar16 += 0x58`, `pfVar15 += 0x16` (22 floats) |
| `+0x48` / `+0x50` | instance array, stride **0x40** | `lVar16 += 0x40`, `pfVar15 += 0x10` |

Per-instance record (proven from the transform loop): position at `+0x20`, orientation
quaternion at `+0x2c`, both transformed by the island matrix (`param_3+0x14..0x28`).
The island object holds the container vector at `+0x220` (`*(param_1 + 0x228)`,
`*(param_1 + 0x230)`), and `+0x238` is the running instance count.

This maps one-to-one onto the FileDB the viewer already reads:
`PropGrid/Instances/None/{Index,Position,Rotation,Scale,Color}` →
`IslandPropInstance(FileIndex, Position, Rotation, Scale, Color)`.

---

## 3. The fade and LOD rule

### 3.1 Where the numbers live

`0x141c34cd0` builds `CEngineSettings` (`FUN_14004f460(puVar1,"CEngineSettings",0xf)`) and calls
`FUN_141c720f0(param_1 + 0x12)` — so the render block begins at **`CEngineSettings + 0x90`**.

The singleton is `DAT_1462bc5e8` (`renderer.c` 34467 `DAT_1462bc5e8 = param_1;`; `renderer.c`
49831 reads `DAT_1462bc5e8 + 0x90` as `ViewDistance`).

| Absolute offset | Field | Loader |
|---|---|---|
| `+0x90` | `ViewDistance` | `renderer.c` 65361 |
| `+0x94` | `ViewDistance²` (cache) | 65432 |
| `+0x98` | `ObjectViewDistance` | 65362 |
| `+0x9c` | `ObjectViewDistance²` (cache) | 65433 |
| `+0xa0` | `ClusterStartDistance` | 65363 |
| `+0xa4` | `ClusterStartDistance²` | 65434 |
| `+0xa8` | `ClusterViewDistance` | 65364 |
| `+0xac` | `ClusterViewDistance²` | 65435 |
| `+0xbc` | **`PropFadeDistanceMultiplier`** | 65368 |
| `+0xc0..+0xd0` | `LOD0..LOD4` (linear) | 65374–65387 |
| `+0xd4..+0xe4` | `LOD0²..LOD4²` | 65436–65440 |

Compiled defaults (`0x141c720f0`): `ViewDistance 800`, `ObjectViewDistance 800`,
`ClusterStartDistance 200`, `ClusterViewDistance 800`, `PropFadeDistanceMultiplier 0.01`,
`LOD 20/60/140/200/400`.

> **Quirk (proven, worth knowing).** The squaring at `renderer.c` 65431–65441 runs **only** when
> `*(char *)(param_2 + 0x91) != '\0'`, i.e. on the binary-deserialise path. On the **XML** path
> the squared caches keep whatever the constructor wrote. `0x141c72190` never recomputes them.
> Consequence: with `enginesettings/default.xml` the *linear* fields take the XML values while
> `+0x94/+0x9c/+0xa4/+0xac/+0xd4..+0xe4` stay at the 800/800/200/800 and 20/60/140/200/400
> defaults. Not found in the code paths examined: any later recompute.

### 3.2 The per-instance LOD + fade pass

`0x141da6d90` is called per frame from `0x141da57b0` for two sub-passes
(`FUN_141da6d90(lVar3,2)` at `141da5961`, `FUN_141da6d90(lVar3,0)` at `141da596b`).

Radius:

```c
270370:  fVar23 = *(float *)(DAT_1462bc5e8 + 0x9c) / *(float *)(DAT_1462bc5e8 + 0xbc);
270371:  fVar19 = (float)FUN_141eba140();          // cluster cell size, 32.0 fallback
270377:  fVar24 = fVar19 * fVar19;
270378:  if (fVar23 <= fVar19 * fVar19) { fVar24 = fVar23; }
```

→ `R² = min(cellSize², ObjectViewDistance² / PropFadeDistanceMultiplier)`

Squared distance and alpha:

```c
270408:  fVar22 = inst->[0x44] - cam->[0x14];
270409:  fVar23 = inst->[0x40] - cam->[0x10];
270410:  fVar19 = inst->[0x48] - cam->[0x18];
270411:  fVar19 = fVar22*fVar22 + fVar23*fVar23 + fVar19*fVar19;   // d²
270413:  fVar22 = fVar24 * 0.7f - fVar24;                          // DAT_14550d794 = 0.7
270414:  fVar21 = (fVar19 - fVar24) / fVar22;
270416-270421: clamp(fVar21, 0, 1.0f)                             // DAT_14550d868 = 1.0
270422:  *(float *)((longlong)plVar5 + 0x74) = fVar23;            // per-instance alpha
```

With `fVar22 = -0.3·R²`, the clamp collapses to:

```
alpha = clamp( (R² − d²) / (0.3 · R²), 0, 1 )
```

i.e. alpha is 1 inside `d² ≤ 0.7·R²` (`d ≤ 0.837·R`), ramps linearly **in d²** to 0 at `d = R`.

LOD distance scaling — **the key discriminator**:

```c
270425:  if (*(int *)(lVar3 + 0x18) == 7)                    // type "Decal Detail"
270426:      fVar23 = fVar19 * fVar8;                        // DAT_14550de54 = 240.0
270430:  else if (1 < *(int *)(lVar3 + 0x1c) - 2U)            // NOT type 2 or 3
270431:      fVar23 = fVar19;                                // raw d²
270432:  else fVar23 = fVar19 * *(float *)(DAT_1462bc5e8 + 0xbc);   // × PropFadeDistanceMultiplier
270434:  uVar11 = FUN_141e50380(fVar22, ~*(byte *)(lVar3 + 0x21) & 1, fVar23, uVar9, 0);
270450-270452:  inst->[0x10] = (inst->[0x10] & ~0x38) | (lod & 7) << 3;
```

`*(int *)(lVar3 + 0x18)` is the `.prp` `Type` index; the 9-entry name table is
`PTR_DAT_1451f17f0`:

```
[0] SimplePBR   [1] Plant    [2] Grass   [3] Pebble  [4] Arctic
[5] Decal       [6] Terrain  [7] Decal Detail      [8] Impostor
```

So:

| Prop `Type` | index | LOD/fade distance D² |
|---|---|---|
| `Decal Detail` | 7 | `d² × 240` |
| `Grass` | 2 | `d² × PropFadeDistanceMultiplier` |
| `Pebble` | 3 | `d² × PropFadeDistanceMultiplier` |
| everything else (`SimplePBR`, `Plant`, `Arctic`, `Decal`, `Terrain`, `Impostor`) | 0,1,4,5,6,8 | `d²` |

**Trees are `Plant` (1) and therefore are *not* scaled by `PropFadeDistanceMultiplier`.**
`docs/anno1800/island/PROP-MODELS.md` records 42 `Plant`, 31 `SimplePBR`, 25 `Terrain` among the 98 descriptors.

### 3.3 LOD index and the far fade

`0x141e50380(param_1, param_2 flag, param_3 = D², param_4, param_5 alphaOut)`:

```c
pfVar2 = (float *)(DAT_1462bc5e8 + 0xd4);        // LOD0²..LOD4²
do { if (param_3 < *pfVar2) { iVar5 = iVar4; break; }
     iVar4++; pfVar2++; } while (lVar3 < 5);

fVar7 = *(float *)(DAT_1462bc5e8 + 0x9c);        // ObjectViewDistance²
fVar6 = fVar7 - 10000.0;
if (fVar7 < param_3) { *param_5 = 0.0; return 5; }        // cull → LOD 5
if (param_3 <= fVar6) { fVar7 = *param_5; }
else { fVar7 = 1.0 - clamp((param_3 - fVar6) / 10000.0, 0, 1); *param_5 = fVar7; }
if (fVar7 == 0.0) return 5;
```

So the **global** rule (used when `param_5` is non-null; in `0x141da6d90` it is passed as `0`,
so only the LOD index is taken there):

```
LOD index  = first i in 0..4 with  LOD[i]² > D²   (else 4)
cull       = D² > ObjectViewDistance²             (returns 5)
far alpha  = 1 − clamp( (D² − (OV² − 10000)) / 10000, 0, 1 )
```

The `10000` is in **squared** units: the far fade band is the last `OV − sqrt(OV²−10000)` world
units (≈ 17 units at `OV = 300`, ≈ 10 at `OV = 500`).

### 3.4 Effective prop draw radius per quality tier

For `Grass`/`Pebble` the multiplier compresses distance, so the draw radius is
`OV / sqrt(multiplier)`. Using the shipped `enginesettings/default.xml` tiers:

| Tier | ViewDistance / ObjectViewDistance | PropFadeDistanceMultiplier | grass/pebble radius `OV/√m` |
|---|---|---|---|
| 0 | 300 | 120 | **27.4** |
| 1 | 325 | 50 | **46.0** |
| 2 | 350 | 30 | **63.9** |
| 3 | 400 | 20 | **89.4** |
| 4 | 500 | 20 | **111.8** |

If the stale-square quirk of §3.1 applies (XML path), substitute `OV = 800`:
`73.0 / 113.1 / 146.1 / 178.9 / 178.9`.

Prop LOD switch distances are `LOD[i] / sqrt(multiplier)`; at tier 4 that gives
LOD0 < 4.5 m, LOD1 4.5–13.4, LOD2 13.4–31.3, LOD3 31.3–44.7, LOD4 44.7–111.8, cull at 111.8.

### 3.5 Cluster distance

`0x141c72490(float* settings, float d, longlong target)` is the cluster LOD scale — it uses
`ClusterStartDistance` (`settings[4]`) and its square (`settings[5]`) as the band edges and
`ViewDistance`/`ViewDistance²` (`settings[0]`, `settings[1]`) as the endpoints:

```c
fVar1 = param_1[5];                                  // ClusterStartDistance²
param_2 = param_2 * *(float *)(DAT_1462bc808 + 0x6f8);
if (param_2 <= fVar1)  { target[0x1c] *= param_1[1]; return; }        // ViewDistance²
if (param_2 <= param_1[4]) { /* lerp fVar1 .. param_1[4] between settings[1] and settings[0] */ }
target[0x1c] *= *param_1;                                             // ViewDistance
```

**Inferred:** this scales the cluster object's LOD distance by the view distance across the
`ClusterStartDistance` band. The exact meaning of the `DAT_1462bc808 + 0x6f8` scale factor is
**UNKNOWN**.

---

## 4. Which layers exist

Two independent layer sets, and the viewer needs both:

**Ground types** (9, engine index order, `prop_sets.xml` `GroundTypes`):
`All, None, Grass, Bushes, Bigbushes, Soil, Sand, Rock, Pebble`.

**Prop size layers** (3, `CPropSet+0x20/+0x50/+0x80`, names at `0x1451fa138`):
`Large`, `Medium`, `Small` — each with its own `Radius`, `ThresholdMin/Max`,
`VegetateThresholdMin/Max` and prop list. These choose *which prop family* fills a ground patch
at authoring time.

**Draw layers** (derived, what the viewer should use) — by the shipped `.prp` directory plus the
`Type` index:

| Viewer layer | Source | Fade constant |
|---|---|---|
| Ground cover (grass, pebbles) | `Type` 2/3, `vegetation/grass`, `vegetation/bushes` | `PropFadeDistanceMultiplier` |
| **Forest (trees)** | `Type` 1 `Plant` under `vegetation/trees` | none (raw distance) |
| Decals | `Type` 7 `Decal Detail` | `240` |
| Static / terrain props | `Type` 0,4,5,6,8 | none |

---

## 5. What the viewer must change

`src\IslandEditor.Viewer\PropModels.cs` already builds one flat `PropScene` from
`scene.PropFiles` + `scene.PropInstances`. The forest needs three additions — **no new file
format, no re-scatter**:

1. **Classify.** In `PropScene.Load`, after the descriptor is read, record a `Layer` per
   `PropModel` from `descriptor.Type` (string) mapped to the index table in §3.2, refined by the
   `.prp` directory (`vegetation/trees` → `Forest`). Keep the index, not just the string — the
   fade rule keys off the **index**, not the name.

2. **Emit per-instance alpha with the proven formula.** For each instance compute
   `d² = |Position − camera|²` and
   `alpha = clamp((R² − d²) / (0.3·R²), 0, 1)` with `R² = min(cell², OV²/multiplier)`,
   where `multiplier` applies **only** to `Grass`/`Pebble` and `240` only to `Decal Detail`.
   Do **not** apply the multiplier to `Plant` (trees) — that is the single most likely wrong
   assumption, and it is disproven at `renderer.c` 270430–270432.

3. **Draw the forest as its own batch.** `PropScene` should expose the instances grouped by
   `Layer`; the tree batch is then one draw with its own material set, independent of the
   ground-cover batch. `Color` on `IslandPropInstance` is the per-instance tint and should feed
   the shader as it does for the engine (see `docs/anno1800/island/TINT-COMPOSITION.md`).

Any constant used must trace to an address or a shipped file. `ViewDistance`,
`ObjectViewDistance`, `ClusterStartDistance`, `ClusterViewDistance`, `PropFadeDistanceMultiplier`
and `LOD0..LOD4` all come from `data/config/engine/enginesettings/default.xml` (shipped) with the
compiled defaults at `0x141c720f0`. The `0.7` fade ratio is `0x3f333333` @ `0x14550d794`; the
`240` is `0x43700000` @ `0x14550de54`; the `10000` is the immediate at `0x141e50380`. Anything
not on that list must be printed as `RenderOmission`.

---

## 6. UNKNOWN / not proven

* **The consumer of `ThresholdMin` / `ThresholdMax` / `VegetateThresholdMin` /
  `VegetateThresholdMax`.** The fields are proven loaded (§1.2) but no function was found that
  compares them against a ground-type or density value. They are almost certainly the ground
  scatter density window (0..250 scale, cf. the `TerrainVegetateMask` texture created by
  `rd3d::CSessionTerrain::CreateVegetateMask` @ `0x141dcd7b0` — `FUN_140051850(auStack_58,
  L"TerrainVegetateMask")`, `SessionTerrain.cpp:0x2c2`), but that is **inferred, not proven**.
  The viewer does not need them while it draws the shipped `PropGrid`.
* **`Radius`'s consumer** — likewise loaded (`layer+0x00`) with no proven reader.
* **`Probability`'s consumer** — loaded to `Prop+0x4c`; the roll site was not located.
* **`FUN_141eba140`'s exact return** — a cell-size expression with a `32.0` fallback; the
  `<<5` / FOV term was not fully decoded.
* **Whether instances outside `R²` are culled or merely not re-evaluated.** `0x141da6d90` has no
  `else` branch for them, so their `+0x74` alpha is left untouched. Read as "not re-evaluated"
  here; a live-value check would settle it (and was not done — no debugger attached, per
  `AGENTS.md`).
* **The `DAT_1462bc808 + 0x6f8` scale factor** in `0x141c72490`.
* **Whether the shipped `enginesettings/default.xml` or a binary settings cache is used at
  runtime.** This decides whether the stale-square quirk of §3.1 is live. Both variants are
  given in §3.4.

---

## 7. Evidence index

| Address | Symbol / role | Proving line |
|---|---|---|
| `0x141e029a0` | `CPropSets` serializer | `renderer.c` 331510–331511, 331573, 331868 |
| `0x141e03c50` | `CPropSet::Load`, 3 layers × 0x30 | Ghidra decompile; `ptrstr 0x1451fa138` |
| `0x141e03a00` | layer loader | `renderer.c` 332147–332151 |
| `0x141e03950` | prop-entry loader | `renderer.c` 332111–332117 |
| `0x141e038a0` | `CPropSets::Find(name)` | `renderer.c` 332060–332101 |
| `0x141e94360` | `FileName` → `.prp`, 3 vectors of 0x60 | `*(lVar10 + 0x20) = FUN_141e91ed0(...)` |
| `0x141e91ed0` | load a `.prp` by name | 12 callers, incl. `0x141eff420`, `0x141e94360` |
| `0x141eff7d0` | apply prop set by name | `*(lVar8 + 0x48) = puVar6` |
| `0x141eff420` | install island prop containers | `renderer.c` 141eff420..141eff7c1 |
| `0x141c62d70` | prop-set-name caller | `FUN_141eff7d0(*(lVar5 + 0x88), param_2)` |
| `0x141dbe330` | fallback `"Default"` | `&DAT_14506b408` = `Default` |
| `0x141171990` | reads `VegetationPropSetName` | `0x141171bc3`, `0x141171f67` |
| `0x141c34cd0` | `CEngineSettings` ctor, render block `+0x90` | `FUN_141c720f0(param_1 + 0x12)` |
| `0x141c720f0` | compiled defaults | 22 stores |
| `0x141c72190` | XML loader + squaring | `renderer.c` 65361–65368, 65431–65441 |
| `DAT_1462bc5e8` | `CEngineSettings` singleton | `renderer.c` 34467, 49831 |
| `0x141da57b0` | per-frame caller (passes 2 and 0) | `141da5961`, `141da596b` |
| `0x141da6d90` | per-instance LOD + fade | `renderer.c` 270369–270380, 270408–270452 |
| `0x141e50380` | LOD index + far fade + cull | LOD² table `DAT_1462bc5e8+0xd4`, band `10000` |
| `0x141eba140` | cluster cell size, `32.0` fallback | decompiled |
| `0x141c72490` | cluster LOD scale | `renderer.c` 65449–65468 |
| `0x1451fa138` | `Large`/`Medium`/`Small` | `ptrstr` |
| `0x1451f17f0` | 9 `Prop/Type` names | `ptrstr` |
| `0x1450b8fd0` | `Radius` | `hex` |
| `0x14506b408` | `Default` | `hex` |
| `0x14550d794` | `0.7` (`0x3f333333`) | `hex` |
| `0x14550de54` | `240.0` (`0x43700000`) | `hex` |
| `0x145150d40` | `VegetationPropSetName` (21 B) | `xref` |
