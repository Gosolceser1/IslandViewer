# Viewer vs. reference preview — island reader audit

Game: 1800        Topic: audit
Status: current
Last verified: 2026-11-08 (mtime)
Supersedes: -        Superseded by: -

Audit of our island reader against the decompiled Python reference pull. One row per item, then the
evidence, then a prioritized fix list. **No source file was changed by this audit.**

## Sources

Reference (bytecode disassembly, `.py` line numbers are the ones the disassembler prints):

| file | module | what it gives |
|---|---|---|
| `…\pydecomp\dis\othergames__island1800.dis.txt` | `anno2070_to_117\othergames\island1800.py` | the 1800 `.a7m` reader: members, heights, material maps, objects |
| `…\pydecomp\dis\islands__islandview.dis.txt` | `anno2070_to_117\islands\islandview.py` | material set/textures, `coverage`/`weights`/`albedo`, the 117 renderer |
| `…\pydecomp\dis\islands__islandgrid.dis.txt` | `anno2070_to_117\islands\islandgrid.py` | `HEIGHT_UNITS`, bit grids |

Ours: `IslandSceneLoader.cs`, `IslandScene.cs`, `GameDataTree.cs`, `Terrain.cs`,
`TerrainMaterialColors.cs`, `PropTerrainHeight.cs`, `TerrainHeightPages.cs`, plus the shader source in
`Dx12Viewer.cs` (the HLSL lives in that file as a string; there are no `.hlsl` files in `src`).

Ground truth used for the data questions (not just the reference): the shipped
`moderate_3rdparty06_01` island decoded at
`reference\decoded\native-islands\moderate_3rdparty06_01__interpreted_20261105_193524_97ec3614.zip`
(`rd3d.xml`, `gamedata.xml`, `_gamedata/…` file list) and the viewer's own run logs
`workspace\diagnostics\frame-4k.log` / `frame-non3p-4k.log`. **Those logs predate the per-pixel
material path** (they still print an `albedo … CPU XZ bake` line), so they are quoted only for *data*
facts — grid and map sizes, the material-set source, how many materials declare `Repetition` — never
for how the surface is composed today. Where a claim rests on only one island, the row says so.

Not re-verified here: the shipped `.fx`/`.fxh` text is not in this repository. Every `terrain_baking.fx`
/ `functions_terrain.fxh` line number below is inherited from `docs\anno1800\engine\TERRAIN-BAKE.md:109-131` and
`docs\anno1800\engine\ENGINE-TERRAIN-SPLAT.md:159-185`, which quote those files.

## Summary table

| # | Item | Reference | Ours | Verdict |
|---|---|---|---|---|
| 1 | `.a7m` members | `Island1800.__init__` `island1800.py:69-74` — temp-file → `RdaArchive`, reads `gamedata.data`, `rd3d.data`; `.a7minfo` is a **sibling** file | `IslandSceneLoader.cs:40-41` reads `<bundle>\|rd3d.data` and `<bundle>\|gamedata.data`; `.a7minfo` sibling via `IslandCatalog.cs:60-74` | **Match** (same three documents, same sibling relation) |
| 2 | Height scale | `island1800.py:79` `raw/64`, then `heights()` `:102` `/HEIGHT_UNITS` with `HEIGHT_UNITS = 4.0` (`islandgrid.py:10,45-46`) ⇒ **raw/256** | `CoarseHeightSampler.cs:44` `1f/256f`; `HeightPageTerrain.cs:63` `256f`; `NuggetVertexCodec.cs:81` `/256f - 128f` | **Match — all render paths are raw/256.** The editor-side gamedata decode keeps an unproven `1/128` (`TerrainHeightEncoding.cs:11`), off the render path. |
| 3 | `size=(width-1)/2`, material-map world mapping | `island1800.py:80` `size=(w-1)//2`; `islandview.py:203` `mgrid/(n/size)` ⇒ world = texel·size/MaterialMapWidth | `TerrainMaterialColors.cs:431-432` `world/(GridWidth·UnitScale)·mapWidth`; `Dx12Viewer.cs:5386` | **Match on both measured islands** (identity holds; see §3) |
| 4 | Material-map shapes / block / 6×5-bit | `island1800.py:92-98` — `m = n//blockSize`, ids `(m,m)` u32, alphas `(n,n)` u32, 5-bit slots | `TerrainMaterialMap.cs:22-28,33-34`; `TerrainMaterialPackEncoding.cs:79-87`; shader `Dx12Viewer.cs:374-390` | **Match** (one non-divisible-map edge case, §4) |
| 5 | Material set choice | `island1800.py:83-84` — field if present, else `DEFAULT_MATERIAL_SET = terra_01.xml` (`:28`) | `IslandSceneLoader.cs:488-493` field first, `GameProfiles.cs:36` `terra_01.xml` fallback | **Match, one latent path bug** (§5) |
| 6 | Diffuse/normal/spec resolution | `islandview.py:144` `.psd`→`_0.dds`; `:153` resize; `:154` /255; `:153` `convert('RGB')` | `IslandSceneLoader.cs:534-549` `_N.dds` chain; `TerrainMaterialColors.cs:297-362` `DdsTexture` → `GpuTextureDecode`; arrays keep the shipped edges (`Dx12Viewer.cs:5433-5457`) | **Ours is higher fidelity** (no 128 downscale, alpha kept, no fixed edge) |
| 7 | Object groups | `island1800.py:29,122-128` — `GameObject`, `EditorObject`, `NaturePreset`, `Prop` from **all** `AreaManagerData` `#1` entries | `GameDataTree.cs:69-97` — **every** container under `AreaObjectManager`, all `None` repeats | **No group missing; ours is a superset.** One wrapper-path gap (§7) |
| 8 | Material composite | `islandview.py:178-192` `weights()` = slot-5→0 residual with `alpha[0]=1`; `:195-217` `albedo()` = linear weighted sum | shader `Dx12Viewer.cs:395-407` coverage sum + `:524` `BlendSplat` + `:511-529` sequential over in set order | **Ours is the engine's rule** (`terrain_baking.fx`); the reference is the approximation. Do **not** "fix" toward the reference |
| 9 | Map images | not read by the reference at all (0 hits across all 114 `.dis.txt` modules) | `IslandSceneLoader.cs:87-115`, `IslandScene.cs:37-48` | **All 4 resolve, in the right folder** (§9) |
| 10 | Fields read by reference, not by us | see §10 | — | 4 fields; **none can move terrain/rock geometry** |

## 1. `.a7m` member reading

Reference `_members(a7m)` (`island1800.py:50-57`, dis L399-474) writes the bundle to a
`NamedTemporaryFile(suffix='.a7m')`, opens `RdaArchive(name)` and returns
`(arc, {e.path: arc.read(e) for e in arc})`. `__init__` then takes `members['gamedata.data']` (`:72`)
and `members['rd3d.data']` (`:73`). Note the info document is **not** a member: `:74` reads
`files.read(self.folder + self.name + '.a7minfo')`, i.e. a sibling of the `.a7m`, with
`folder = path.rsplit('/',1)[0] + '/'` (`:67`) and `name = Path(path).stem` (`:66`).

Ours: `IslandSceneLoader.cs:40-41` (`islandPath + "|rd3d.data"`, `"|gamedata.data"`) resolved through
`IGameDataSource` → `RdaFileSystem` (`ArchiveGameDataSource.cs:31-49`). The `…a7m|member` convention is
documented in `docs\anno1800\engine\ENGINE-FILE-RULES.md:60` and is what the run log prints
(`frame-4k.log:48` `…moderate_3rdparty06_01.a7m|rd3d.data`). `.a7minfo` is resolved as a sibling in
`IslandCatalog.cs:60-74` (`path[..^".a7minfo".Length] + ".a7m"`, `:74`). Same three documents, same
folder relation. Only the plumbing differs (reference: temp file + `RdaArchive`; ours: index path).

## 2. Height scale — **raw/256 in every path, no divisor defect**

Reference, in order:

```
island1800.py:79   hm   = np.frombuffer(ch.find('map').data, '<i2').reshape(w,w).astype(float32) / 64
island1800.py:100-102   heights(): return self.hm / HEIGHT_UNITS
islandgrid.py:10   HEIGHT_UNITS = 4.0
```

`64 × 4 = 256`, so the render height is `raw / 256`. `HEIGHT_SCALE = 64 * HEIGHT_UNITS` (`:32`) is only
used by `game_heights()` (`:104-108`, `raw / HEIGHT_SCALE / 2` = raw/512) — a different field, see §10.

Ours, all four height paths:

| path | file:line | expression |
|---|---|---|
| coarse map constant | `src\IslandEditor.Core\Data\CoarseHeightSampler.cs:44` | `public const float WorldUnitsPerRawStep = 1f / 256f;` |
| coarse nearest | `CoarseHeightSampler.cs:65` | `return raw * WorldUnitsPerRawStep;` |
| coarse bilinear | `CoarseHeightSampler.cs:107` | `return raw == int.MinValue ? MissingMapHeight : raw * WorldUnitsPerRawStep;` |
| prop sampler | `PropTerrainHeight.cs:80` | `float sampled = CoarseHeightSampler.GetHeightBilinear(Map, x, z);` |
| coarse → GPU texture | `Dx12Viewer.cs:6079` | `world[i] = raw[i] * CoarseHeightSampler.WorldUnitsPerRawStep;` |
| `.ctt` page | `TerrainHeightPages.cs:145` | `return (float)((raw - HeightPageTerrain.PageRawZero) / HeightPageTerrain.RawUnitsPerWorldUnit);` |
| page constants | `HeightPageTerrain.cs:59,63` | `PageRawZero = 32768`, `RawUnitsPerWorldUnit = 256f` |
| `.tmc` mesh vertex | `NuggetVertexCodec.cs:81` | `new(x * unitScale, heightRaw / 256f - 128f, z * unitScale)` |

`grep` over all of `src` for `/ 64f`, `/64`, `/ 128f`, `128f` finds **no height scaling at 64 or
128 on the render path** (the `128f` hits are `heightRaw/256f - 128f` in the mesh unpack and the
same in `Probe.cs:101,108`). The editor-side gamedata decode keeps `GameDataUnitsPerRawStep = 1f/128f`
(`TerrainHeightEncoding.cs:11`), which is UNKNOWN and not used by the renderer.

Consistency of the two independent shipped sources is also checked at runtime:
`Terrain.cs:1178` → `TerrainHeader.ReportHeightAgreement` (`Terrain.cs:354-402`). **A wrong divisor
cannot explain wrong mountains: there is none.**

One caveat that is *not* a divisor: the near terrain grid takes its Y from the `.ctt` page
reconstruction (`Terrain.cs:1225-1238`), not from the coarse map, so the page reconstruction
(`TerrainHeightPages.cs:138-146`) is what actually shapes the ground; the coarse map is the fallback
and the cross-check.

## 3. `size = (width-1)/2` and the material-map world mapping

Reference:

```
island1800.py:80   self.size   = (w - 1) // 2        # w = CoarseHeightMap/width
island1800.py:81   self.texels = MaterialMapWidth // self.size
islandview.py:203  yy, xx = (np.mgrid[0:n,0:n].astype(float32) / (n / self.size))   # 0..size
```

so material texel `i` sits at world `i · size / MaterialMapWidth`, i.e. `2` texels per world unit for a
128 WS island with `MaterialMapWidth = 256`.

Ours:

```
TerrainMaterialColors.cs:431  float mapX = MathF.Min(world.X / (_gridWidth * _unitScale) * _map.Width, _map.Width - 1f);
TerrainMaterialColors.cs:432  float mapY = MathF.Min(world.Z / (_gridHeight * _unitScale) * _map.Height, _map.Height - 1f);
Dx12Viewer.cs:5386            _materialTexelScale = new Vector2(map.Width / gridX, map.Height / gridZ);
```

`gridX = GridWidth · UnitScale` (`Dx12Viewer.cs:5383`), so ours is `texel = world · MaterialMapWidth /
(GridWidth·UnitScale)` — the same map if and only if `GridWidth·UnitScale == (coarseWidth−1)/2`.
Measured, both islands:

| island | `.a7minfo` `MapSize` | `GridWidth·UnitScale` | `CoarseHeightMap/width` | `(w−1)/2` | `MaterialMapWidth` |
|---|---|---|---|---|---|
| `moderate_3rdparty06_01` | 128×128 WS | 4096·0.03125 = **128** | **257** | **128** | 256 |
| `moderate_l_01` | 384×384 WS | 12288·0.03125 = **384** | **769** | **384** | 768 |

(sources: `rd3d.xml:4,7,8` and `rd3d.xml:289` of the decoded island; `frame-4k.log:1,20` and
`frame-non3p-4k.log:1,20`). The identity holds because the coarse map is
`2·cells·unitScale + 1` (`CoarseHeightSampler.cs:140-143`). **No discrepancy on the measured data.**
It would break only if a coarse map were truncated or its declared width disagreed with `GridWidth`,
and then only ours is affected (the reference derives `size` from the map it actually read).

## 4. Material-map shapes, block size, 6×5-bit packing

Reference `material_maps()` (`island1800.py:88-98`, dis L916-1022):

* `n = Terrain/MaterialMapWidth`, `m = n // Terrain/MaterialIDBlockSize`;
* valid only if `len(MaterialIDs2) == 4·m·m` **and** `len(MaterialAlphas2) == 4·n·n`, else it falls back
  to the 117 DDS path (`matid.dds`/`matalpha.dds`, `islandview.py:158-165`);
* ids → `<u4` reshaped `(m,m)`; alphas → `<u4` reshaped `(n,n)`.
* Slots: `coverage()`/`weights()` take `(word >> 5·s) & 31` for `s = 0..5`, alpha `/31`
  (`islandview.py:174-175`, dis L2032-2092).

Ours: `TerrainMaterialMap.cs:22-28` (`BlockWidth = ceil(Width/BlockSize)`,
`ExpectedPackedMaterialIdCount = BlockWidth·BlockHeight`, `ExpectedPackedAlphaCount = Width·Height`),
`:33-34` (`PackedMaterialIds[GetMaterialIdBlockIndex]`, `PackedMaterialAlphas[GetAlphaIndex]`),
`TerrainMaterialPackEncoding.cs:79-87` (`(packed >> i*5) & 0x1F`), shader `Dx12Viewer.cs:378-390`
(ids `>>5·k & 31`, alphas `/31.0f`), block expansion `Dx12Viewer.cs:374`
(`min(t / matIDBlockSize, blockGridSize-1)`).

Measured: `material map 256x256 block 2 ids 16384/16384 alphas 65536/65536` (`frame-4k.log:20`) =
`128·128` blocks and `256·256` texels, exactly the reference's `m²`/`n²`.

One edge case: the reference **rejects** the rd3d maps unless the sizes divide exactly (`n // blockSize`
truncates, then the length check fails); ours accepts `ceil(Width/BlockSize)`. It only differs on a
non-divisible map; neither measured island is one (`256/2` and `768/2` both divide exactly), and no
sample beyond those two was taken here.

## 5. Material set choice

Reference: `ms = t.find('MaterialSetFileName')`; `material_set = ms.data.decode('utf-16-le')` when
present, else `DEFAULT_MATERIAL_SET = 'data/config/engine/material_sets/terra_01.xml'`
(`island1800.py:83-84`, `:28`). `islandview.py:108` is the 117 variant and always decodes the field
(it never falls back).

Ours: `IslandSceneLoader.cs:155` reads the field into `IslandSceneHeader.MaterialSetFileName`;
`IslandSceneLoader.cs:494-501`:

```csharp
string? named = header.MaterialSetFileName?.Replace('\\', '/');
string? name  = named != null ? Path.GetFileName(named) : profile.DefaultMaterialSetName;
string? file  = named != null
    ? (paths.IsGamePath(named) ? named : paths.GamePath(named))
    : (name == null ? null : paths.GamePath(paths.MaterialSetFile(name)));
```

`profile.DefaultMaterialSetName == "terra_01.xml"` (`GameProfiles.cs:36`), and `MaterialSetsFolder` is
`config/engine/material_sets` (`GameProfiles.cs:20`), so the fallback is
`data/config/engine/material_sets/terra_01.xml` — the same file the reference names. The field **is**
read and **is** preferred; `profile` is a fallback only. This is not "profile ignores the field".

Shipped distribution (stated in the comments of the existing verifier, not recomputed here): 203 of 301
islands carry the field as a complete game path, 98 carry nothing (`SequenceVerification.cs:70-88`).
`moderate_3rdparty06_01` is in the 98: `Select-String MaterialSetFileName` over its `rd3d.xml` returns
**0** hits, and the run log says
`material set  data/config/engine/material_sets/terra_01.xml  37 material(s)  (profile default)`
(`frame-4k.log:22`). So on the islands measured, both implementations pick the same file.

**Latent bug (the only code defect found in items 1-5):** in the `named != null` branch a *bare* file
name is resolved as `paths.GamePath(named)` → `data/<name>.xml`, not
`paths.GamePath(paths.MaterialSetFile(named))` → `data/config/engine/material_sets/<name>.xml`.
`GamePathTable.MaterialSetFile` exists precisely for this (`GamePathTable.cs:108-112`: "Most islands
store a complete path here; only a bare file name needs the folder prefix"), and the verifier already
does it correctly (`SequenceVerification.cs:77`). Today the branch is only exercised with full paths,
so the bug is latent — but if it triggers, `source.TryFind` fails, `ReadMaterialSet` returns
`Path == null`, `TerrainMaterialColors.Load` returns `null` (`TerrainMaterialColors.cs:203-207`) and the
**whole per-pixel material path is switched off** (`Terrain.cs:1202-1217` falls back to vertex
colours).

## 6. Material diffuse / normal / spec texture resolution

Reference `texture(psd_path, size=128)` (`islandview.py:136-156`, dis L1674-1800):

* `dds_path = re.sub(r'\.(psd|png|tga)$', '_0.dds', psd_path)` (`:144`);
* read, write to a temp file, `dds_to_png`, `Image.open(...).convert('RGB').resize((size, size))`
  (`:150-153`) — **note `convert('RGB')`: the reference throws the diffuse alpha away**;
* `np.asarray(img, dtype=float32) / 255` (`:154`);
* only `m['diffuse']` is ever passed to it (`islandview.py:206`), so the reference has no normal or
  spec map in its render at all.

Ours: `IslandSceneLoader.cs:534-549` walks `DiffuseFileName`, `HeightFileName`, `SpecFileName`,
`NormalFileName` and resolves each `<stem>_N.dds` chain (mip 0 first, stops at the first gap);
`TerrainMaterialColors.cs:297-311` decodes with `DdsTexture` (CPU) and falls back to
`GpuTextureDecode` (D3D12) for BC7; normals `:332-343`, spec `:353-362`. There is no downscale to
128 and no fixed cap: each array edge is the largest shipped map edge of that slot
(`Dx12Viewer.cs:5433-5457`), and the log prints the source edge next to the array edge. Ours keeps
alpha, which the shader needs (`Dx12Viewer.cs:524`
`BlendSplat(diff.a, coverage, sharpness)` and `:440` `GetTriPlanarWeights(..., diffX.a, ...)`).

So: same `_0.dds` rule, no resize, alpha retained. The differences are all in our favour and none of
them can make terrain *wrong*; the 128-texel resize is a preview-only speed measure.

## 7. Objects — which groups are read

Reference (`island1800.py:29`, `:119-129`, `_object` `:132-141`):

```
OBJECT_GROUPS = ('GameObject', 'EditorObject', 'NaturePreset', 'Prop')          # :29
for area in gm.path('AreaManagerData').findall('#1'):                          # :122
    doc = filedb.read(area.find('Data').data)                                  # :123
    for group in OBJECT_GROUPS:                                                # :124
        objs = doc.path('AreaObjectManager/'+group+'/objects')                 # :125
               or doc.path(group+'/objects')                                   # :125 fallback
        for o in objs.children:  if Tag and o.find('Position') is not None: …   # :126-128
```

Ours (`GameDataTree.cs:69-97`): `AreaManagerData → None → Data → Content → AreaObjectManager`, then
**every** child container of `AreaObjectManager` and **every** `<objects>/<None>` in it, carrying the
container name (`:97`, `:124`). No name filter at all.

**No group is missing.** Measured on `moderate_3rdparty06_01` (`gamedata.xml`), the 5 `<objects>` arrays
and their container tags are: `GameObject` 90, `EditorObject` 30, `GameObject` 1116, `EditorObject` 24,
`Prop` 4 — 1,264 records, all inside one `<AreaManagerData>` element that carries two `<None>` repeats
(`gamedata.xml:3283`, `:3288`, `:5994`), no `NaturePreset`. Both readers take all 5; the reference's
4-name list and our name-free list select the same set here.

Two differences, both in the direction of ours being broader, except for one:

* ours does **not** require a `<Position>` child (reference `:126`); records without one become
  placements with `Position == null` instead of being skipped. Harmless for drawing, but it inflates
  counts.
* ours has **no `<group>/objects` fallback**: if an island stores an object list directly under
  `<Group>/objects` without the `AreaObjectManager` wrapper, the reference still finds it and we lose
  it. The wrapper was present in the one island inspected, so this is latent.

The per-object fields the reference reads and we do read: `guid` (`:136`), `Position` (`:137`),
`Mesh/Orientation` (`:133`, `<4f`), `Mesh/Scale` (`:133`, `<f`), `Prop` overrides, `Color`,
`DyeColorDetail` (`GameDataTree.cs:106-124`). We read more (`ObjectFolderID`, `Direction`, `Variation`,
`SkinGuid`). The one field we do **not** read is `DynamicVariation/ConfigFilename` — see §10.

## 8. Material composite — ours is the engine's, the reference is the approximation

Reference, two different rules in the same class:

```
islandview.py:178-192  weights():  alpha[0] = 1
                                   for s in range(5,-1,-1):
                                       wts[s]   = alpha[s] * remaining
                                       remaining -= wts[s]
islandview.py:195-217  albedo():   wsum = where(mids==mid, wts, 0).sum(axis=0)
                                   out += colour * wsum[..., None]
```

That is a slot-order "alpha-over" residual (slot 5 first, slot 0 taking the remainder), with no
texture alpha and no sharpening. The module's own docstring calls it an approximation
(`coverage()` `islandview.py:167`: "no layering: the game sums a material's alphas over the slots and
lays the materials down in the set's order").

Ours (the current per-pixel path, no CPU bake):

```
Dx12Viewer.cs:395-407  GetCoverageFromInfo: coverage = Σ over 4 bilinear texels Σ over 6 slots of
                        (id == materialID) · alpha/31 · bilerp        <- functions_terrain_internal.fxh:147-170
Dx12Viewer.cs:303-306  BlendSplat(a, cov, s) = saturate(s·(saturate(a)-1) + (s+1)·cov)
Dx12Viewer.cs:511-529  for each slot in set order:
                           a = BlendSplat(diff.a, coverage, sharpness)
                           materialAlbedo = lerp(materialAlbedo, diff.rgb, a)     <- sequential "over"
```

which is `terrain_baking.fx` `finalAlpha = BlendSplat(diff.a, coverage, alphaSharpness)` plus the
descriptor-order over (`docs\anno1800\engine\TERRAIN-BAKE.md:109-131`, `docs\anno1800\engine\ENGINE-TERRAIN-SPLAT.md:159-185`), and the
set order is the engine's two walks — `GritEnabled == 0` first, `GritEnabled == 1` second
(`TerrainMaterialColors.cs:69-72,369-374`, slot sort in `Dx12Viewer.cs:482-504`).

**Conclusion: ours is closer to the engine.** A material boundary that differs between our frame and
`top.png` is expected and is *not* a viewer bug; do not change the composite toward `weights()`.
The reference also has no cliff/grit layer and no specular gloss, both of which we do composite
(`Dx12Viewer.cs:531-586`), so "rocks look different from the preview" is likewise expected.

## 9. Map images

The reference reads **none** of them: `activemapimage`, `gamemapimage`, `mapimage` produce zero hits
across the whole disassembly pull (114 `.dis.txt` modules, `Select-String` for all three names: 0
matches).

Ours: `IslandSceneLoader.cs:87-115` resolves `activemapimage.png`, `gamemapimage_0.dds`,
`mapimage_0.dds` and the first `mapimage*.png`; names from `IslandPreviewAssets.cs:5-13`; the folder is
`pageFolder` = `GameIsland.PageFolder`.

Folder confirmed: `GameIsland.cs:68` builds `directory + "/_gamedata/" + name + "/"`, i.e. the same
`_gamedata/<island>/` folder the reference calls `gamedata_dir` (`island1800.py:67-68`). The shipped
file set in that folder, from the decoded island:

```
_gamedata/moderate_3rdparty06_01/activemapimage.png      2,163,558 B
_gamedata/moderate_3rdparty06_01/activemapimage_0.dds    1,398,276 B
_gamedata/moderate_3rdparty06_01/gamemapimage.png           76,722 B
_gamedata/moderate_3rdparty06_01/gamemapimage_0.dds        349,700 B
_gamedata/moderate_3rdparty06_01/mapimage.png              475,804 B
_gamedata/moderate_3rdparty06_01/mapimage_0.dds            349,700 B
```

All four of our patterns hit a real file. We do not resolve `activemapimage_0.dds` or
`gamemapimage.png`; the reference resolves neither, so there is no reference gap. `IslandScene.cs:31-36`
states correctly that the 3D frame does not sample them.

## 10. Fields the reference reads that we do not

| field | reference | ours | used by the reference's *preview image*? |
|---|---|---|---|
| `GameSessionManager/TerrainManager/HeightMap` → `Width`, `HeightMap` (int16, `reshape(-1, Width)`, `/HEIGHT_SCALE/2` = raw/512) | `island1800.py:104-108` (dis L1089-1137) | not read. Only `Width`/`Height` are read, for a consistency check, in `IslandGeometryAudit.cs:322-326`; the samples are never read | **No** — `game_heights` is defined and never referenced anywhere else in the pull (grep for `game_heights`: class body + definition only) |
| `GameSessionManager/WorldManager/Water` bit grid (land mask) | `island1800.py:82` → `self.land` | not read (`grep WorldManager/Water` in `src`: 0 hits) | **No** — `land` is used only by `check_rivers` / `check_coast_area` / `check_herds` / `page_deviation` (dis L6105, 7048, 7275, 7693, 7812) |
| `.a7minfo` `ActiveMapRect` (`<4i` x0,x1,z0,z1) | `island1800.py:110-112` | not read. `IslandCatalog.cs:80-102` reads `MapSize`, `ActiveMapGrid/x,y`, `Version/…/FileVersion`, `MapSource/SourceMap` | **No** — feeds `size_class()` (Small/Medium/Large label) only |
| object `DynamicVariation/ConfigFilename` (utf-16-le) | `island1800.py:133`, `:140` → the object's `cfg` | not read: neither `GameDataTree.cs:106-124` (which does read the `Prop` and `Mesh` transforms) nor `IslandAssetIndex.Resolve` (`:144-207`, resolves config from assets.xml GUID + `Variation` only) | **No** — the reference's renderer draws no objects at all; the field only feeds its object list |

Also read by the reference and read by us: `Terrain/CoarseHeightMap/{width,map}`,
`Terrain/MaterialMapWidth`, `MaterialIDBlockSize`, `MaterialIDs2`, `MaterialAlphas2`,
`Terrain/MaterialSetFileName`, the material set's `<ID>`/`<FileName>`/`<Repetition>`/`<AlphaSharpness>`,
the material document's `<DiffuseFileName>` and `*FileName` slots, `.prp` `MeshFileName` and
`cModel*/cProp*` texture keys (`PropDescriptor.cs:109-110`), and `assets.xml` `<GUID>`/`<Filename>`/
`<Template>`/`<Name>` (`IslandAssetIndex.cs:120-135`).

## Prioritized discrepancies

Ordered by "could this make the picture wrong, and how widely". None of them is a height divisor.

**P1 — `IslandSceneLoader.cs:500`: a bare `Terrain/MaterialSetFileName` resolves to `data/<name>.xml`.**
Fix: replace `paths.GamePath(named)` with `paths.GamePath(paths.MaterialSetFile(named))` (the form
`SequenceVerification.cs:84` already uses; contract in `GamePathTable.cs:108-112`). Impact when it
triggers: material set NOT FOUND → `TerrainMaterialColors.Load` returns `null` →
`Terrain.cs:1202-1217` drops the entire per-pixel material path and the ground renders as vertex
colours. Latent on the measured islands (full path or absent field only), but it is the only hard code
defect found in items 1-5.

**P2 — `GameDataTree.cs:93-97`: no `<group>/objects` fallback.**
The reference tries `AreaObjectManager/<group>/objects` **then** `<group>/objects`
(`island1800.py:125`). Fix location: add the fallback when enumerating containers. Impact: on an island
that stores an object list outside the `AreaObjectManager` wrapper, every object in it is silently
absent (no prop, no building). Not observed on the one island whose `gamedata.xml` was inspected.

**P3 — `DynamicVariation/ConfigFilename` is not read (`GameDataTree.cs:106-124`,
`IslandAssetIndex.cs:144-207`).**
The reference uses it as the object's config (`island1800.py:133,140`), overriding the assets.xml
variant. Impact: an object whose model is overridden per instance draws the asset's default variant
instead. How many shipped objects carry the field was **not** measured here — this is the one object
field with a plausible visual effect, and it needs a count before it is worth changing.

**P4 — `TerrainMaterialColors.cs:1376-1377,1400,1407` default `<Repetition>`/`<AlphaSharpness>` to 0,
and `:363` then refuses the material.**
The reference defaults to `'4'` and `'1'` (`islandview.py:121-122`). Effect of ours: a set that omits
either tag loses that material entirely (repetition 0) or loses its splat sharpening (sharpness 0 →
`BlendSplat` degenerates to linear coverage). Measured: `28 have Repetition/AlphaSharpness`
(`frame-4k.log:60`, 28/28 terrain materials of `terra_01.xml`), so this is latent, not current. If the
defaults are added they must be declared as the reference's documented default, not as a game value
picked by us.

**P5 — unread fields (`TerrainManager/HeightMap`, `WorldManager/Water`, `ActiveMapRect`).**
All three are read by the reference but used only by its checks and its size-class label, never by its
preview image. They cannot explain wrong mountains, rocks or shading. Worth reading only as extra
cross-checks (the `HeightMap` samples in particular would be a third independent height source next to
`Terrain.cs:1178`).

> **Correction 2026-11-08.** The `ActiveMapRect` row above gives the order as `<4i x0,x1,z0,z1`.
> Decoding all **301** `.a7minfo` shows the order is **`x0, y0, x1, y1`** (interleaved): valid on
> 301/301, while the split reading is invalid on **142**. **252/301** rects are smaller than the map.
> Evidence: `docs/anno1800/engine/engine-a7minfo-activemaprect.tsv`. The field is still not read by our
> code.

**Do not change (recorded so it is not "fixed" backwards):**
* the composite (row 8): ours is `terrain_baking.fx`; the reference's `weights()` is the approximation.
* the texture path (row 6): we keep the diffuse alpha and do not downscale to 128; the reference drops
  both.
* the height scale (row 2): raw/256 on every path, verified in all four places and against the
  reference's `64 × HEIGHT_UNITS`.
