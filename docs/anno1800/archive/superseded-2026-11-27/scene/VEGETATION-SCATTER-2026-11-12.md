# Vegetation scatter and the per-instance prop colour

Game: 1800        Topic: scene
Status: current
Last verified: 2026-11-12 (mtime)
Supersedes: -        Superseded by: -

Recovered 2026-11-12 from the shipped data, `Anno1800.exe` (SHA-256
`c323fd6be31bef2cfd30a80cc6585818ba01e99799dc48e47862ab5a150da1e7`) and one RenderDoc capture.
Evidence is tagged **verified** (an instruction, a shipped line, or a capture value), **observed**
(seen in samples) and **inferred**.

## 0. Result in one table

| item | status | where |
|---|---|---|
| `prop_sets.xml` structure and field order | **verified** | `CPropSet::Load` 0x141e03c50, section reader 0x141e03a00, prop reader 0x141e03950 |
| reader implemented in the viewer | **done** | `IslandEditor.Sequence/PropSetDocument.cs`, reported per island |
| `<GroundType>` → terrain material link | **verified** | material set `<Material><GroundType>`; index mapping 0x141eff7d0 |
| how the set is handed to the island | **verified** | message `0x7d` `PROPGRID_ASSIGN_PROPSET` → 0x141c62d70 → 0x141eff7d0 |
| the scatter algorithm | **verified** | `data/shaders/fx/prop_generate.fx` (GPU compute) |
| the scatter's CPU parameter block | **NOT recovered** | `CPropManager`; see §7 |
| per-instance palette colour | **verified it is `<Colors>`** | `UnpackPropColor`, capture `cPropInstanceData` |
| which palette entry an instance gets | **NOT recovered** | see §6.4 |
| scatter shipped in the viewer | **no** — deliberately | §8 |

The scatter is **not** a CPU loop that a reader function could reproduce: it is a compute shader
(`csPropGenerateExecute`) whose inputs a `CPropManager` instance writes into `cbPropGenerate`, and
those values are not in any shipped file. Per the project rule, no plausible scatter was shipped.

## 1. The document

`data/config/engine/prop_sets/prop_sets.xml` ships in **nine** archives (data0 21,864 B …
data25 **61,715 B**, the highest order and therefore the one the index resolves). 61,715 B is the
document below; the smaller copies are older revisions (data0 lacks the `Medium` sections).

| fact | value |
|---|---:|
| `<PropSet>` entries | 12 — `Default`, `Moderate`, `Colony`, `Arctic`, `Colony02`, `DLC10_Scenario02`, `Debug`, `ls_si_test_01`, `ls_sb_test_01`, `ls_ni_test_01`, `ls_ni_si_combined_test_01`, `None` |
| `<GroundTypes>` entries | 15 — `All`, `None`, `Grass`, `Bushes`, `Bigbushes`, `Soil`, `Sand`, `Rock`, `Pebble`, `GrassDry`, `GrassDryHigher`, `GrassDryBushes`, `GrassGreen`, `GrassGreenHigher`, `GrassGreenBushes` |
| `<Prop>` entries | 227, every one with `<AdaptTerrainHeight>1</>`, 28 with `<Vegetate>1</>`, 22 with an empty `<GroundType>`, 16 without a complete `MinScaleFactor`/`MaxScaleFactor` pair |
| distinct `<FileName>` | 68, of which 22 are `test_data\…` (not in the install): 46 shipped `.prp` |
| prop ground types | Grass 54, GrassDryBushes 29, Bigbushes 26, (empty) 22, GrassGreenBushes 21, Bushes 20, GrassDry 19, All 15, GrassDryHigher 9, GrassGreen 5, Soil 4, GrassGreenHigher 3 |

Example (`Moderate`, the set the Old World islands select):

```
<PropSet><Name>Moderate</>
  <Large>   <Radius>0.7</> <ThresholdMin>100</> <ThresholdMax>250</>
    7 × <Prop>…</>
  <Medium>  <Radius>1</>   <ThresholdMin>50</>  <ThresholdMax>70</>  6 × <Prop>
  <Small>   <Radius>0.8</> <ThresholdMin>0</>   <ThresholdMax>10</>  10 × <Prop>
```

One `<Prop>` is one `.prp` plus its selection weight and scale band:

```
<Prop><FileName>data\…\grass_moderate_02.prp</><GroundType>Grass</>
      <Probability>50</><MinScaleFactor>0.6</><MaxScaleFactor>0.8</><AdaptTerrainHeight>1</>
```

## 2. The engine reader — **verified**

`CPropSet::Load` **0x141e03c50** (`.pdata` 0x141e03c50..0x141e03da7) walks a fixed three-entry
`char*` table at **0x1451fa138** and stores section *i* at `set + 0x20 + i*0x30`:

| slot | pointer | string |
|---|---|---|
| 0 | 0x14520293c | `Large` |
| 1 | 0x145054de0 | `Medium` |
| 2 | 0x145202998 | `Small` |

The section reader **0x141e03a00** then reads five float properties, in this order and at these
offsets, then every child element whose name is the four characters `Prop` (immediate at
0x1450d6210, compared with length 4 at 0x141e03a54):

| offset | property name string | field |
|---|---|---|
| +0x00 | 0x1450b8fd0 `Radius` | section radius |
| +0x04 | 0x145202988 `ThresholdMin` | density band, low |
| +0x08 | 0x145202978 `ThresholdMax` | density band, high |
| +0x0c | 0x1452029b8 `VegetateThresholdMin` | band used when the vegetate mask selects type 1 |
| +0x10 | 0x1452029a0 `VegetateThresholdMax` | ditto |

Each `<Prop>` becomes a **0x60**-byte record read by **0x141e03950**:

| offset | property | note |
|---|---|---|
| +0x00 | `FileName` (0x145050f88) | std::string, 0x20 bytes |
| +0x28 | `GroundType` (0x1451f5dc8) | std::string |
| +0x4c | `Probability` (0x145112ba8) | 4 bytes, read by `FUN_1400903e0` (not the float reader); shipped values are integers |
| +0x50 | `MinScaleFactor` (0x145202968) | float |
| +0x54 | `MaxScaleFactor` (0x145202958) | float |
| +0x58 | `AdaptTerrainHeight` (0x1451ea018) | bool |
| +0x59 | `Vegetate` (0x145202948) | bool |

The document reader is **0x141e029a0** (`<PropSets>` 0x145202b88, `<GroundTypes>` 0x145202b78,
`<PropSet>` 0x145202b70): it opens `GroundTypes`, compares each child's name to the ten characters
`GroundType` (0x1451f5dc8) and appends that child's `<Name>` to the string vector at
`document+0x40` — `0x141e03251 CALL 0x1401f3d80` with `RCX = [R14+0x40]`, then
`0x141e0323e ADD qword ptr [R14+0x48], 0x20` (0x20 is one `std::string`) — and then reads one
`CPropSet` per `<PropSet>` child (`0x141e03444 CALL 0x141e03c50`).

**Absent versus zero.** Every one of those calls takes a default, so a field the document omits
becomes the default instead of the shipped value. The viewer's model therefore keeps `null`
(`PropSetDocument.cs`), and the report prints how many props are affected. The two booleans are the
exception: the engine's default for a bool is `0`, which *is* the engine's answer, so they are plain
`false`.

## 3. How the set reaches the island — **verified**

The island does not name a `.prp`; it names a **set**, in `gamedata.data`
`GameSessionManager/SessionSettings/VegetationPropSetName` (0x145150d40), which the viewer already
read (`IslandSceneLoader.ReadVegetation`). The set object is then bound to the terrain through the
engine's render-message queue:

```
opcode 0x7d  PROPGRID_ASSIGN_PROPSET      name table 0x1451f0d10[125] = 0x1451e5e08
  dispatcher 0x141c53648 + 125*4 = 0x141c4b34f (case body inside 0x141c46150)
  payload: (char* set name, int32 a, int32 b)          0x141c4b357-0x141c4b3f6
  -> 0x141c62d70  finds the chunk own view record whose +0xf8[0] == a, then
                  0x141eff7d0(chunk->propGrid(+0x88), name)
  -> 0x141eff7d0  FUN_141e038a0(document, name) looks the set up by ordinal name
                  (map at document+0x58), then for every terrain material record
                  (vector at [view+0x10]+0x80 -> object +0x2d8..+0x2e0, stride 0x120,
                   ground-type string at +0xb0) finds that string's index in the
                  document+0x40 GroundTypes vector and appends the index to the
                  per-material record's vector<int> at +0x50, storing the set
                  pointer at +0x48.
```

So the ground-type link is **a name match**: the terrain material carries its own `<GroundType>`
string and the set's props carry theirs, both drawn from the same 15-entry vocabulary. In the
shipped material sets the field is right there:

```
<Material><ID>11</><Type>0</><FileName>…</><Repetition>4.000000</><AlphaSharpness>5.000000</>
          <GroundType>Bushes</><ObjectFileName></>…
```

`IslandMaterial.GroundType` in the viewer already read it. Corpus check: over **301/301** islands
(§9) every ground type a selected set uses is declared by at least one material of that island's
material set — 0 unmatched pairs.

## 4. The scatter, as the engine runs it — **verified** (`prop_generate.fx`)

`data/shaders/fx/prop_generate.fx` ships as source, so the whole placement rule is readable. Five
techniques: `PropDensityDefault` (per-prop gradient), `PropDensityVegetate` (the vegetate mask),
`PropDensityBlurH`/`PropDensityBlurV` (separable Gaussian), `PropGenerateInit`,
`PropGenerateObjects` (`csPropGenerateExecute`).

1. **Density map.** For every *static prop object* the pass draws one quad at its world position
   with radius `cStaticPropObjectInstanceData[i].z` and writes `r = 1 - dist/radius`, `g = 1`
   (`vsPropDensity:102-121`, `psPropDensity:125-139`) with `ONE_ON_ONE_RGBA_BLEND_STATES(0)`
   ("Sum up gradient values", `:468`) into `RTT_PROP_DENSITY_MAP` — i.e. both channels accumulate
   and saturate at 1 on a `unorm` target. The map is then blurred by the 7-tap (or 18-tap) kernel,
   `r` from the blurred copy, `g` from the unblurred one (`:261`).
2. **Vegetate pass.** `csPropDensityVegetate:143-162` writes
   `max(existing, (SampleVegetateMask(p), SampleVegetateMask(p) > 0 ? 1 : 0))`.
3. **Candidate lattice.** `csPropGenerateExecute:275-325`: a **hexagonal** lattice whose spacing is
   `cHexagonOffset` (world units), first circle centre at `startIndex*cHexagonOffset + cCircleRadius`
   with every second row shifted by `cCircleRadius` (`:303-309`), bounded by
   `cChunkRectMin/Max` and `cCircleCount`. Positions outside the chunk rect are dropped.
4. **Density band.** `density = sample(r) * sample(g)` (`:336`); the candidate is kept only when
   `ThresholdMin <= density <= ThresholdMax` (`:345`), where the `VegetateThreshold*` pair replaces
   the pair when `SampleVegetateMask(p) > 0.7` (`:339-342`). `SampleVegetateMask` is
   `cTerrainVegetateMask` (`include/functions_terrain.fxh:196-201`), a mask texture the terrain
   shader also uses for its vegetated-halo blend (`fx/terrain.fxh:1326-1371`).
5. **Water and slope.** The height is sampled at the centre and at ±`cCircleRadius` on both axes;
   any of the four under `minHeight = 0` rejects the candidate (`:350-365`), and a slope difference
   `100/cCircleRadius * |h_side - h_centre|` larger than **35** between the centre and any side
   rejects it (`:367-390`).
6. **Material.** `positionWS.y = hc`, the position is transformed to object space and the terrain
   material map is read with `cMatIDBlockSize`; the dominant material is found by walking
   `cMaterials[MAX_NUM_MATERIAL_CONSTANTS]` (32 material ids) with the coverage weights from
   `GetMaterialCoverageInfo`/`GetCoverageFromInfo` (`:403-445`).
7. **Output.** One `GeneratedProp { uint Type; float3 Position; uint Material; }` appended through
   `InterlockedAdd(cGeneratedProps[0].Type, 1, idx)` (`:447-454`), with `Type = 0` or `1` from the
   vegetate mask and `Material` the *slot index* in `cMaterials`, not the material id.

What the pass does **not** do: it never touches a `.prp`, a `<Probability>`, a scale or a colour.
It produces positions plus a material slot. The prop pick, the scale in
`[MinScaleFactor, MaxScaleFactor]`, the rotation and the instance colour happen afterwards, and
that code was not located (§7).

## 5. What the island frame actually contains — **observed** (capture, not a file)

One Anno 1800 capture (`work/captures/anno1800_frame100367.rdc`, extracted as
`*.blocks.jsonl`) carries the prop instance constant buffer `cbProp`: `cPropInstanceData`, four
`float4` per instance, the layout the shaders read (`include/functions_prop.fxh:11-18`,
`fx/prop_plant.fx:398-410`):

| float4 | meaning |
|---|---|
| data0 | `(position.xyz, fadeState)` |
| data1 | rotation quaternion |
| data2 | `(scale.xyz, packed flags)` — `UnpackAdaptTerrainHeight`/`IsTree`/`UseAlphaDithering` |
| data3 | `(packed colour, positionY_OS, ?, ?)` |

`UnpackPropColor(asuint(data3.x))` (`include/functions_prop.fxh:101-110`) gives
`r = ((p>>16)&0xff)/127.5`, `g = ((p>>8)&0xff)/127.5`, `b = (p&0xff)/127.5`,
`a = ((p>>24)&0xff)/255`.

A 512-instance slice of that buffer (`cbProp` offset 65,630,464) holds four prop runs and **12
distinct colours**, decoded:

```
0xff5e7154 -> (0.7373, 0.8863, 0.6588) a=1.0     0xff454e3c -> (0.5412, 0.6118, 0.4706)
0xff4f7050 -> (0.6196, 0.8784, 0.6275) a=1.0     0xff474c34 -> (0.5553, 0.5961, 0.4078)
0xff737e58 -> (0.9020, 0.9882, 0.6902) a=1.0     0x7fc00000 -> NaN (a prop with no <Colors>)
```

Every value is `authored/255*127.5` rounded, which is the shader's inverse: the palette colours are
`n/255` in the `.prp` (`bush_moderate_01_large.prp` ships `0.803922 / 0.854902 / 0.760784`) and the
byte is that value × 127.5. So **`<Colors>` is the per-instance colour** and one instance carries
exactly one palette entry — no blending. Alpha is 255 (1.0) for every palette colour; a `.prp`
without `<Colors>` (`bush_arctic_01_large.prp`, `grass_moderate_05.prp`) leaves `0x7fc00000`, the
quiet-NaN bit pattern, in `data3.x`.

## 6. The remaining unknowns

### 6.1 Do not ship a scatter

The candidate *positions* need `cHexagonOffset`, `cCircleRadius`, `cCircleCount`,
`cMatIDBlockSize`, the density MRT's size and contents (which "static prop objects" are drawn into
it, in which space, with which radius) and the scale applied to `ThresholdMin/Max` before the band
test (a `unorm` density is 0..1, the document's thresholds are 100..250). None of those is in a
shipped file and none was recovered from `CPropManager`, so any combination would be invented.

### 6.2 Where the parameter block lives

`CPropManager` (name string 0x14520b2b8) — constructor **0x141e8e870**; its `Create`-side function
**0x141e8ee40** passes `PROP_GENERATE_THREAD_GROUPS_X` (0x14520b460) to 0x141e08c10, with
0x14520b480 for the Y group, and **0x141e90610** resolves the resource names `cbPropGenerate`
(0x14520be20), `cGeneratedProps` (0x14520bcc8), `cbPropUpdateDensity` (0x14520be30) and the density
RTs (`RT_PropDensityMRT_0/1` 0x14520bc48/0x14520bc60) by string. The *value-filling* code (the
writer of `cHexagonOffset`, `cCircleRadius`, `cCircleCount` and of
`cStaticPropObjectInstanceData`) is in a function that does not reference those strings, and the
`127.5` constant that the colour packing needs is present in `.text1` (0x1582274a4) where this
project's analysis is weakest. This is the next place to look: break on the constant-buffer write
of `cbPropGenerate` in a capture taken while an island loads (no capture in `work/captures` has a
`PropGenerate*` dispatch — all six are steady-state frames).

### 6.3 The prop pick and the transform

`<Probability>` is a weight, `MinScaleFactor`/`MaxScaleFactor` a uniform-scale band, and the
instance rotation is a quaternion. Careful: the captured buffer mixes authored and generated
instances, so it does not pin the scatter's own distribution — in the 512-instance slice above,
32 instances are not yaw-only (`data1.x` or `data1.z` ≠ 0) and 40 carry a non-uniform scale, which
a scatter that only yaws and only scales uniformly cannot produce. Which prop a generated position
gets, and the draws that produce scale and yaw, were not located.

### 6.4 The palette index

The palette entry is chosen **per instance** — proven by one prop run carrying several of its own
entries. It is **not** a function of anything the frame exposes. Tested against the capture
(`tools` scratch script, 348 instances of a two-entry prop, 121 of a three-entry one, 34 of a
four-entry one): the entry index is uncorrelated with

* the instance's position — `floor(x)%n`, `floor(z)%n`, `(floor(x)+floor(z))%n`,
  `(floor(x)^floor(z))%n`, all ≈ 1/n;
* `TeaRand(x*100, z*100) % n`, `TeaRand(x*10, z*10) % n`, `TeaRand(x, z) % n`, `>>8` variants
  (`include/functions.fxh:645-658`), ≈ 1/n;
* the instance's own index — `i % n`, `TeaRand(i, 0/1/7) % n`, ≈ 1/n.

Every candidate scores at or near the "always pick the most common entry" baseline — the best is
57.5 % against a 55.5 % baseline for a two-entry prop, and 50.9 % (the index modulo the count) for
the same prop — and none reaches the ~100 %/0 % a real rule would produce under a palette
permutation. So the pick is a random draw whose stream (seed) is not in the frame; the viewer keeps
the omission instead of choosing an entry.

## 7. What the viewer does now

* `src/IslandEditor.Sequence/PropSetDocument.cs` — the set read with the engine's element order:
  sections `Large`/`Medium`/`Small`, the five section floats, every `<Prop>` (all seven fields) and
  the document's `<GroundTypes>` list. Absent fields stay `null`.
* `IslandVegetationPropSet.Set` carries it; `IslandSceneLoader.ReadVegetation` parses it once per
  island; `IslandSceneLoader.PropSetLists` (the membership test) is unchanged.
* `PropModels.ReportVegetationSet` prints, per island: the set's section/prop/ground-type totals,
  one line per section (radius, threshold band, vegetate band, props per ground type, scale ranges),
  and one line per ground type naming the material ids of *this island's* material set that declare
  it (or saying none does).
* `PropModels`' `RO-PROP-SET` omission and `PropDescriptor`'s `RO-PROP` (`prop-colors`) omission are
  kept, now naming the exact unknown instead of "not implemented"/"no consumer".

`PropSetDocument` is also read by `SequenceCore --corpus`, which appends four columns
(`vegetationSections`, `vegetationProps`, `vegetationGroundTypes`,
`vegetationGroundTypesWithoutMaterial`) and a "Vegetation scatter inputs" report section, so the
whole population can be gated without a render.

**A/B:** there is no `ISLAND_SCATTER` switch because there is no scatter to switch — the flag would
gate nothing. The frame is unchanged by construction (no shader, pass, geometry or camera file was
touched) and that was checked, not assumed: §9.4.

## 8. Gates run

| gate | command | result |
|---|---|---|
| build | `dotnet build src\IslandEditor.Viewer … -p:BaseOutputPath=%TEMP%\opencode\wbuild-scatter\bin\` | 0 warnings, 0 errors |
| tests | `dotnet test tests\IslandEditor.Tests … -p:BaseOutputPath=artifacts\wtest-scatter\bin\` | **430/430 passed** (418 before + 12 new `PropSetDocumentTests`) |
| reader/model, all islands | `SequenceCore --corpus <game> …` | **301/301 decoded, 0 failed**; 6/6 selected sets parsed; 720 section rows; 443 prop rows (island × prop) without `<GroundType>`; **0** island/ground-type pairs with no material |
| omission codes | run `moderate_l_01`, compare `summary.json` `codes` with `docs/anno1800/audit/OMISSION-BASELINE-2026-11-07-b.json` | no new code: `RO-PROP-SET` 1 and `RO-PROP` 4, as in the baseline (16 codes the baseline still lists were fixed by later work; fewer is not a failure) |
| frames | `tools\scatter-region-frames.ps1` + `tools\framehash.ps1`, compared with the stored `work\veg-diagnostics\cloud-<region>-after.png` | **9/9 identical** |

Per island, from the corpus CSV: **110** select `Colony` (31 props), **64** `Moderate` (23), **32**
`Colony02` (56), **27** `Arctic` (7), **3** `DLC10_Scenario02` (10), **4** `None` (three empty
sections, so nothing to scatter), and **61** declare no `VegetationPropSetName` at all — the
`RO-PROP-SET` "no vegetation set is selected" line. All 232 islands that select a set with props
have a material for every ground type that set names.

### 8.1 Frame hashes (320×180, `--scene-time 1`, same camera as the previous A/B)

| region | island | before (stored frame) | after (this change) |
|---|---|---|---|
| data | `moderate_l_01_river_01` | `894CFB28E323` | `894CFB28E323` |
| dlc01 | `moderate_c_01` | `8070FA4077F5` | `8070FA4077F5` |
| dlc03 | `colony03_a01_04` | `4B9914A1A8B2` | `4B9914A1A8B2` |
| dlc06 | `colony02_m_04` | `157BC955B113` | `157BC955B113` |
| dlc12 | `colony01_c_01` | `CABA272C023E` | `CABA272C023E` |
| eoy21 | `ggj_l_01` | `F4756780807B` | `F4756780807B` |
| scenario02 | `scenario02_l_01` | `70E12B4D2845` | `70E12B4D2845` |
| scenario03 | `scenario03_l_04` | `752381572075` | `752381572075` |
| scenario04 | `hub_island_01` | `24565C94EA37` | `24565C94EA37` |

## 9. Reproduce

```powershell
# build (never bin\Debug: the all-island gate owns it)
dotnet build src\IslandEditor.Viewer\IslandEditor.Viewer.csproj -c Debug `
  -p:BaseOutputPath="$env:TEMP\opencode\wbuild-scatter\bin\"

# tests (in-repo output: AgilityRuntimeTests walks up for third_party)
dotnet test tests\IslandEditor.Tests\IslandEditor.Tests.csproj -c Debug `
  -p:BaseOutputPath="artifacts\wtest-scatter\bin\" --results-directory "artifacts\wtest-scatter\results"

# all-island vegetation counts (no GPU, one process)
dotnet "$env:TEMP\opencode\wbuild-scatter\bin\Debug\net10.0\SequenceCore.dll" --corpus `
  "C:\Program Files (x86)\Steam\steamapps\common\Anno 1800" "$env:TEMP\opencode\corpus-vegetation.md"

# one island's report
dotnet "$env:TEMP\opencode\wbuild-scatter\bin\Debug\net10.0-windows\IslandViewer.dll" `
  "C:\Program Files (x86)\Steam\steamapps\common\Anno 1800" moderate_l_01 --dump-props
```

The island report reads, for `moderate_l_01` (material set `terra_01.xml`, 25 of 37 materials
declare a ground type):

```
props    vegetation set 'Moderate' (data/config/engine/prop_sets/prop_sets.xml) 3 section(s), 23 prop(s),
         15 <GroundTypes> entr(ies); 23 prop(s) AdaptTerrainHeight, 0 <Vegetate>; 0 without <GroundType>,
         6 without a complete MinScaleFactor/MaxScaleFactor
props    vegetation set Large: Radius 0.7 Threshold [100, 250] VegetateThreshold absent  7 prop(s)
         (Grass 3, Bigbushes 2, Bushes 2)  scale varies (4 ranges)
props    vegetation set Medium: Radius 1 Threshold [50, 70] VegetateThreshold absent  6 prop(s)
         (Grass 4, Bigbushes 1, Bushes 1)  scale varies (2 ranges)
props    vegetation set Small: Radius 0.8 Threshold [0, 10] VegetateThreshold absent  10 prop(s)
         (Grass 5, Bigbushes 3, Bushes 2)  scale varies (5 ranges)
props    vegetation set ground types: the material set 'terra_01.xml' declares a <GroundType> on 25/37 material(s)
props    vegetation ground type Bigbushes: 6 prop(s) on material id(s) 16
props    vegetation ground type Bushes: 5 prop(s) on material id(s) 10
props    vegetation ground type Grass: 12 prop(s) on material id(s) 11
RenderOmission  vegetation set 'Moderate' (prop_sets.xml lists it) is read (3 section(s), 23 prop(s) above)
  but not scattered …
```
