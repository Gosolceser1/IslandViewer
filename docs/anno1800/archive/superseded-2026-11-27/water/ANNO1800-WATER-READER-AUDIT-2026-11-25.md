# Anno 1800 water reader and loader audit (2026-11-25)

Game: Anno 1800        Topic: water / readers
Status: current
Last verified: 2026-11-25 (all 301 islands, all 89 ambient documents with `<Water>`, all 6 waterfall configs, 20 waterfall `.rdp`)

Scope: the data side of the Anno 1800 viewer's water - what each shipped water source carries, what
the reader reads, and what is left. Rendering code (`Rendering/`, `Passes/`, `Shaders/`) was not
changed and its consumption is cited only where a reader field ends. Every count below was measured
in this audit; nothing is carried over from `ANNO1800-WATER.md` without a re-count.

## How it was measured

| what | command / tool | output |
|---|---|---|
| every field under every `BezierPath` / `River` / `Lake` / `CoastLine` object of every island, the four water grids, every ambient `<Water>` block | scratch census `%TEMP%\claude\wateraudit-tool` (reads through `GameDataTree.Read` + `IslandWater.Read`, the reader under audit), `python -I tools/run_limited.py -- WaterCensus.exe "<game>" %TEMP%\claude\wateraudit-out` | `water-object-fields.tsv`, `bezier-knots.tsv` (29,150 knots), `water-grids.tsv`, `water-kind-values.tsv`, `ambient-water.tsv`, `anomalies.tsv` |
| BezierPath kinds, Min/Max, tangent rule | `%TEMP%\claude\wateraudit-scripts\bezier.py` over `bezier-knots.tsv` | printed (numbers below) |
| waterfall `.cfg` / `.rdp` fields | 38 files extracted with `SequenceCore --extract` to `%TEMP%\claude\wateraudit-extract`, walked by `wateraudit-scripts\pxml.py` (byte reader with the `CDATA[`+u32 rule) | printed (tables below) |
| waterfall population | `SequenceCore --waterfalls "<game>"` | 100 islands, 3,113 placements, 8,749 streams over 5 configs, 0 decode failures |
| reader before / after | `SequenceCore --water-audit "<game>"` (seqbuild8 vs `%TEMP%\claude\build-wateraudit\seq`) | `water-audit-before.csv` / `-after.csv` / `-after.log`: 301 read, 0 failed, CSV identical |
| loader | `%TEMP%\claude\load-islands-auto\references.tsv` (886,720 refs), `unresolved.tsv` | below |
| shader consumers | `water_inland_water.fx`, `water_ocean.fx`, `functions_water.fxh`, `constants_water.fxh`, `constants_inland_water.fxh` extracted to `%TEMP%\claude\wateraudit-shaders` | cited `file:line` |

Line references to `src/` are to the tree after this audit's edits.

## Summary

| source | shipped field paths | read | not read, now printed | bugs found | fixed |
|---|---|---|---|---|---|
| 1. island water objects (River/Lake/CoastLine) | 24 leaf paths (River 12, Lake 6, CoastLine 6) | 16 | 8 (`Minimum`/`Maximum` on each kind, CoastLine `d`, River `PathColor`) | 1 (Lake `WaterColor` byte order) + 3 silent shapes | all |
| 1b. BezierPath, every object kind | 3,125 paths / 10 GUIDs; 10 point/path fields ship (`Closed`, `SegmentMinimum`, `SegmentThreshold`: 0) | p, i, o, w, u0 | `Minimum`, `Maximum`, `TangentScale`, `d`, `PathColor` | 0 new (tangent rule cross-checked) | - |
| 2. WaterInfos / WaterFlow / gamedata grids | 12 | 12 | 0 | 0 | - |
| 3. waterfall `.cfg` / `.rdp` | 6 cfg (19 PARTICLE emitters), 20 rdp (26 materials) | every emitter, transformer and rdp key but 3 | 3 transformer keys (were dropped) + MAIN mesh/sequence keys and `MaxSH` (were kept, never printed by the viewer) | 1 (exception filter) + 2 silent skips | all |
| 4. ambient `<Water>` | 11 on 88 docs (+21 on 1 test doc) | 11 (+2 outside `<Water>`) | the 21 (already printed) | 1 (vector component -> 0) | yes |
| 5. engine water textures | 13 exe names | 13/13 ship and resolve | - | 0 | - |
| 6. loader | water references in 886,720 | 0 water reference unresolved | ambient document not reached by the loader | 0 | gap open |

## 1. Island water objects (`gamedata.data` `AreaObjectManager/*/objects`)

Reader: `src/IslandEditor.Sequence/IslandWater.cs` `ReadSplines` (`:196-276`). Objects come from every
`AreaObjectManager` container (`GameDataTree.cs:65-131`). Population: 521 + 15 rivers (EditorObject +
GameObject, 112 + 5 islands), 6 lakes (6 islands), 369 coastlines (159 islands); 0 objects carry a water
kind without a `BezierPath`, 0 carry two kinds, 0 knots malformed.

| field path (kind / ...) | occ. | islands | read by | consumer | verdict |
|---|---|---|---|---|---|
| `River/BezierPath/Path/BezierCurve/None/p` | 8,357 | 113 | `IslandWater.cs:238` | `RiverMesh.cs`, `RiverSpline.cs:77` | OK |
| `.../None/i`, `.../None/o` | 8,229 each | 113 | `:246-247` | `RiverSpline.cs:77-79` (absent = zero handle, counted) | OK - absent on 128 knots = 10 whole paths with no handles stored |
| `.../None/w` | 8,357 (752 written as integer `10`) | 113 | `:248` | `RiverMesh.cs` ribbon width | OK (`float.Parse` reads the integer form) |
| `.../None/u0` | 8,340 | 113 | `:249` | `RiverFlowMap.cs:389` (vertex `FlowSpeed`, `water_inland_water.fx:220`) | OK - absent on 17 knots (14 of them a path end), printed `NF-WATER-RIVER water.river.flowmap.speeds` |
| `River/BezierPath/Path/Minimum`, `Maximum` | 536 each | 114 | **not read** | none (no shader input; see 1b) | gap reported (printed, `RenderOmission water reader`) |
| `River/BezierPath/Path/PathColor` | 1 | 1 | **not read** | none (editor display colour per the trunk lead, not verified) | gap reported (printed) |
| `River/River/WaterColor` | 515 (decimal Int32, all alpha 0xFF) | 112 | `:204`, `ParseWaterColor :341` | `RiverMesh.cs:221` -> `cInlandWaterColor` (`constants_inland_water.fxh:16`, `water_inland_water.fx:904`) | OK |
| `River/River/Turbidity` | 258 (Int32 = IEEE-754 bits; 12 distinct: 0.4 ... 3.0, 0.5 on 160) | 51 | `:229` `FloatBits` | `RiverMesh.cs:267` -> `cInlandWaterTurbidity` (`water_inland_water.fx:1036`) | OK (already known) |
| `River/River/RenderFlags` | 306 (values 0 x138, 1 x11, 2 x157) | 80 | `:230` | `RiverMesh.cs:275` -> `cInlandWaterFlags` (`water_inland_water.fx:630-638`) | OK |
| `River/River/RenderOrder` | 350 (1 ... 52) | 76 | `:231` | `RiverFlowMap.cs:348` (draw order) | OK |
| `River/River` empty node | 10 | - | - | defaults | OK |
| `River/BezierPath/Path/BezierCurve` empty | 2 | - | - | `RiverMesh` reports "degenerate" | OK |
| `Lake/BezierPath/Path/BezierCurve/None/p,i,o` | 59 each | 6 | `:238-247` | `RiverMesh` lake branch | OK |
| `Lake/BezierPath/Path/Minimum`, `Maximum` | 6 each | 6 | **not read** | none | gap reported (printed) |
| `Lake/Lake/WaterColor` | 2 (8 hex digits `321C03FF`) | 2 | `ParseWaterColor :341` | `RiverMesh.cs:221` | **bug, fixed** (below) |
| `Lake/Lake/LakeType` | **0** | 0 | - | technique `LakeDefault` vs `SwampDefault` (`water_inland_water.fx:1391/1458`) | NOT FOUND: no lake stores it; which technique a lake uses is not decided by shipped data in the paths examined |
| `CoastLine/BezierPath/Path/BezierCurve/None/p,i,o` | 2,968 / 2,659 / 2,659 | 159 | `:238-247` | none (CoastLine has no water pass) | OK (known: reported, not drawn) |
| `CoastLine/.../None/d` | 2,968 (2 floats, e.g. `0 -1`) | 159 | **not read** | none | gap reported (printed) |
| `CoastLine/BezierPath/Path/Minimum`, `Maximum` | 369 each | 159 | **not read** | none | gap reported (printed) |
| `CoastLine/CoastLine` | 369 empty nodes | 159 | - | - | OK |

Anno 117 kind fields (`ScatterColor`, `ColorDeep`, ... `AbsorptionShallow`, `IslandWater.cs:209-225`) ship 0
times in Anno 1800; they are in the read set so a 117 island does not report them as unread.

### Bug 1 (fixed): Lake `WaterColor` read big-endian

- **What:** the island schema types `…/River/WaterColor` as `Int32`
  (`IslandEditor.Formats.FileDb.Schemas.Anno1800Island.GameData.xml:143/206`) but has no entry for
  `…/Lake/WaterColor`, so the converter prints that field's raw bytes in file order
  (`FileDbXmlConverter.cs:64`, `Convert.ToHexString`). `ParseWaterColor` read `321C03FF` as the number
  `0x321C03FF`: alpha 0x32, RGB (0x1C, 0x03, 0xFF) - a pure blue - on both hex lakes
  (`colony01_3rdparty04_01`, `scenario03_3rdparty04_01`).
- **Evidence (two independent checks):** (1) the bytes `32 1C 03 FF` as a little-endian Int32 are
  `0xFF031C32` = **-16573390**, exactly the decimal `WaterColor` the River objects of the same two
  islands store; (2) all 515 decimal colours have alpha 0xFF, which the LE read reproduces and the BE
  read does not. The same raw-byte rule decodes the 81 hex `TangentScale` values of EditorObject work
  areas to 0.3 / 0.31 / 0.33 (`9A99993E` = 0.3), the values the typed GameObject copies store as text.
- **Fix:** `IslandWater.cs:341` - 8 hex digits are the little-endian Int32; the unshipped 6-digit and
  `0x` forms are no longer guessed (null, counted). Test
  `WaterReaderAuditTests.RawHexWaterColorIsTheLittleEndianInt32`.
- **Residual risk:** an all-digit raw dump would parse as decimal; none ships (both values contain
  letters). Root fix: a `Lake/WaterColor` `Int32` schema entry (Formats, outside this audit's scope).

### Silent shapes (fixed: now counted and printed)

`IslandWater.Census` (`IslandWater.cs:88`) + `WaterFieldReport.Print` (`:423`), called from every
`IslandWater.Read`: unread field paths with counts, water objects without a `BezierPath` (skipped by
`ReadSplines` with no word before), objects with several water kinds (only the first read), and
`WaterColor` texts that do not parse. Shipped result: one `RenderOmission  water reader:` line per
island with water objects (167 islands); the other three lines never fire on the shipped data. Code
`RO-WATER` (topic "water"), so no new omission code appears in the baseline. Test
`WaterReaderAuditTests.UnreadBezierAndKindFieldsAreCounted`.

## 1b. BezierPath for every object kind (coordinator scope addition)

3,125 paths with 29,150 knots on 301 islands (`bezier-knots.tsv`). Kinds by GUID, measured:

| GUID | object (children) | paths / islands | container | knot fields | path fields |
|---|---|---|---|---|---|
| 1000253 | work area (Building, RandomMapObject) | 995 / 129 | GameObject | p,i,o | Min, Max (995), TangentScale (880: 0.3 x803, 0.4 x21, 0.333 x21, 0.33 x17, 0.35 x11, ...) |
| 100419 | work area | 977 / 118 | GameObject | p,i,o (6 knots p only) | Min, Max, TangentScale (816: 0.3 x770, 0.4 x36, ...) |
| 1001608 | River | 521 / 112 | EditorObject | p,i,o,w,u0 (128 p,w,u0; 17 p,i,o,w) | Min, Max, PathColor (1) |
| 1003910 | CoastLine | 369 / 159 | EditorObject | p,i,o,d (309 p,d) | Min, Max |
| 618 | work area | 121 / 39 | EditorObject | p,i,o (38 p only) | Min, Max, TangentScale (81, raw hex) |
| 1001475 | plain BezierPath (no child) | 83 / 14 | EditorObject | p,i,o (43 p only) | Min, Max |
| 117742 | work area (Blocking, Building) | 37 / 14 | GameObject | p,i,o | Min, Max, TangentScale 0.3 (35) |
| 80066 | River | 15 / 5 | GameObject | p,i,o,w,u0 | Min, Max |
| 1001607 | Lake | 6 / 6 | EditorObject | p,i,o | Min, Max |
| 129384 | work area | 1 / 1 | GameObject | p,i,o | Min, Max, TangentScale 0.3 |

The trunk lead (`anno-editor-trunk/docs/anno1800/WATER.md` §1.2) counts 985/965/520/366/81/37+1 for the
same GUIDs; these counts are higher by 1-12 per GUID because this census includes every island
container (river variants, `_mp` copies). The asset-side `BezierPath` property (`assets.xml`
`Values/BezierPath/CreatedInPathEditor`, `StartPositionDummyName`, `TransformOnlyStartPoint`; 2 files)
is a template property, not a path; the viewer does not read it.

| field | shipped (all kinds) | read by | consumer | verdict |
|---|---|---|---|---|
| `p` | 29,150 | `IslandWater.cs:238` | river/lake mesh, flow map | OK |
| `i`, `o` | 28,630 each; absent on 520 knots = **52 paths with no handle on any knot** (10 River, 34 CoastLine, 2 plain, 6 work area) | `:246-247` (null kept) | `RiverSpline.cs:77-79` treats absent as a zero handle and counts it | OK. Consistent with the trunk lead "every point field defaults to 0 and is not written when equal" (`FUN_141fb5480`, not re-checked in the exe here): a path with no stored handles is a polyline |
| `w` | 8,357 (River only; 752 written as integer `10`) | `:248` | ribbon width | OK |
| `u0` | 8,340 (River only; absent on 17 knots) | `:249` | flow speeds | OK |
| `d` | 2,968 (CoastLine only, float2) | **not read** | none | gap reported (printed) |
| `Minimum`, `Maximum` | 3,123 paths each (2 paths have no knots) | **not read** | none | gap reported. Measured: equal to the bounds of `p` (1e-3) on **3,122 of 3,123**; the exception is `colony01_m_04` GUID 618 (stored Min y/z 2.375/226.0 vs bounds 2.302/225.5) - matches the trunk lead, which also says the exe recomputes them after load (`FUN_141fb5d50`, not re-checked) |
| `TangentScale` | 1,813 paths, **work areas only** (0 on River/Lake/CoastLine/plain) | **not read** (`SceneCapture.cs:143-152` copies the text into captures) | none: the viewer draws no work-area path, and the river tessellator uses the stored handles | gap reported (printed). Measured values 0.25-0.4; 81 in raw hex (EditorObject, untyped in the schema) |
| `PathColor` | 1 (River, `-14600374`) | **not read** | none | gap reported (printed) |
| `Closed` | **0** in every island and in the census of every shipped file | - | - | nothing to read; lakes are stored open (6/6), the mesh closes the polygon by ear-clipping |
| `SegmentMinimum`, `SegmentThreshold` | **0** | - | `RiverSpline.cs` uses 0.1 / 0.001 as the exe defaults (cited there) | OK - no shipped override exists |

**Tangent rule, cross-checked against the data.** Recomputing `i`/`o` with the trunk lead's rule
(`FUN_141fb5e80`: an end gets `(cur - nb)·s` / `(nb - cur)·s`; an interior point gets `prev - next` /
`next - prev`, each **shortened only if longer than** `|nb - cur|·s`; open path; `s` = stored
`TangentScale`, else 1/6) reproduces the stored handles within 2e-3 on **3,122 of 3,123 paths whose
handles are stored** (the exception is the same stale `colony01_m_04` GUID 618 work area, max error
0.167). The "always rescale" variant matches one path fewer. So the stored handles are the engine's
rule output and the viewer, which uses the stored handles and never regenerates them, needs no
tangent code. `IslandEditor.Core/Paths/BezierPath.cs` (an Anno 117 port, `RecomputeTangents`) is not
on the 1800 render path (only referenced in a `RiverSpline.cs` comment); it was not audited further.

## 2. Water grids

| field path | files (census) | islands | shape (all islands) | read by | consumer | verdict |
|---|---|---|---|---|---|---|
| rd3d `WaterInfos/width,height,map` | 602 | 301/301 | `(WS/2)²` cells, 4 B/cell, 1 chunk | `IslandWater.cs:53` | `Dx12Viewer.Water.cs:625` -> `cWaterInfoMap` (`water_ocean.fx:454-455`) | OK |
| rd3d `WaterFlow/width,height,map` | 602 | 301/301 | same | `:54` | `Dx12Viewer.Water.cs:135` (`cWaterFlowMap`, `constants_water.fxh:74`) | OK |
| gamedata `WorldManager/Water/x,y,bits` | 788 | 301/301 | `WS²` bits, 0.125 B/cell; 2 islands all zero | `:55` | none in the viewer; no water shader texture is a gamedata bit grid (`constants_water.fxh:74-90`, `constants_inland_water.fxh:24-31`) | read, not consumed (gameplay grid; engine consumer NOT FOUND in the paths examined) |
| gamedata `WorldManager/RiverGrid/x,y,bits` | 788 | 301/301 | same; 233 islands all zero | `:56` | none | same |
| gamedata `GameSessionManager/WaterManager` | 82 | - | empty node (no attributes) | - | - | nothing ships |

Seven world sizes (64, 128, 192, 256, 320, 384, 768 WS); every grid's byte length equals
`width × height × bytesPerCell` with one data chunk on every island.

## 3. Waterfall effects

Reader: `src/IslandEditor.Sequence/WaterfallEffect.cs`; loader: `src/IslandEditor.Viewer/Water/WaterfallScene.cs`.
6 configs named `*waterfall*`, 9 distinct `.rdp` named by them, 20 waterfall `.rdp` ship;
`--waterfalls`: 0 decode failures.

### `.cfg` (6 files)

| field path | occ. / files | read by | consumer | verdict |
|---|---|---|---|---|
| `MAIN/Center.*`, `Extent.*`, `Radius` | 6/6 | `WaterfallEffect.cs:84-86` | none in the viewer (effect box) | read, not consumed |
| `MAIN/RenderPropertyFlags`, `Mass`, `Drag`, `MeshCenter.*`, `MeshExtent.*`, `MeshRadius` | 6/6 | kept in `WaterfallEffect.UnreadFields` (`:72`) | none | gap reported (now printed per config, `water.waterfall.unread`) |
| `MAIN/Sequences/SEQUENCE/*` | 2/2 | kept (flattened) | none | gap reported |
| `MAIN/AdditionalData` | 1/1 | kept | none | gap reported |
| `MAIN/Models/MODEL/*` (rdm mesh + 46 material keys incl. `cWaterFlowTex`, `cFlowSpeed`) | 1/1 (`effects/animated/waterfall_01.cfg`) | kept | the prop path draws `.cfg` models (not this reader) | gap reported |
| `PARTICLE/FileName`, `Name`, `TimeScale`, `WindImpact`, `ReceiveShadows`, `SoftParticlesEnabled`, `EarlyPass`, `IsEmitterBound`, `UseDepthBias`, `AdaptTerrainHeight` (16), `DelayFadeOut` (16), `AlwaysVisible` (15), `DarkenAtNight` (15), `Color/x,y,z`, `Alpha`, `TextureAtlas` | 19 emitters / 6 | `:110-151` | `WaterfallScene` + rendering side; `EarlyPass`, `DelayFadeOut`, `AdaptTerrainHeight`, `AlwaysVisible`, `Name`, `WindImpact` (all 0 / empty) have no viewer consumer found | read; partly not consumed |
| `PARTICLE/UseVeryHighDepthBias` | 0 | `:144` | `particle.fx:218` | nothing ships |
| `PARTICLE/Transformer/ORIENTATION_TRANSFORM/Position.*`, `Rotation.*`, `Scale` | 19 | `:112`, `:128-130` | `WaterfallScene` emitter transform | OK |
| `.../ORIENTATION_TRANSFORM/Conditions` | 19 (all `0`) | **was dropped silently**; now `WaterfallEmitter.UnreadFields` (`:178`) | none | gap reported (fixed: kept + printed) |
| `.../DAYNIGHT_TRANSFORM/FadeTime`, `TimeSlice` | 4 / 2 | `:113`, `:131-132` | no viewer consumer found | read, not consumed |
| `.../DAYNIGHT_TRANSFORM/Conditions`, `ApplyRandomOffset` | 4 each (all `0`) | **was dropped silently**; now kept | none | gap reported (fixed) |

### `.rdp` (20 files)

| field path | files | read by | verdict |
|---|---|---|---|
| `FrameCount`, `FrameTime`, `Looped`, `ParticleCount`, `TotalTickCount`, `SelfOcclusion`, `Lighting`, `DoSort`, `Invincible`, `MaxScale`, `Center/xyz`, `Extents/xyz` | 20 | `WaterfallParticleSystem.Parse` | OK (`Invincible` not consumed) |
| `TexturePath` | 8 | read | OK; the other 12 use `MovieTexPath` |
| `P_Starts`, `P_Ends`, `P_Materials`, `T_Positions`, `T_Rotations`, `T_Scales`, `T_Colors` | 20 (CDATA, lengths checked) | read | OK |
| `T_Occlusion` | 1 | read (bytes kept) | OK |
| `MaxSH/w,x,y,z` | 1 | `UnreadFields` (`:509`) | gap reported (printed) |
| `Materials/Material/*` (12 keys: `ViewAligned`, `Order`, `ColorBoost`, `Refractive`, `WaveParticle`, `LineType`, `LineLength`, `LineTiling`, `cropUVWH/wxyz`, `Additive`, `MovieFPS`, `MovieTexPath`) | 26 materials / 20 | `WaterfallMaterial.Read` (`:700-710`) | OK; unknown material keys and non-`Material` children of `Materials` are now kept (none ship). `Refractive`/`WaveParticle` have no viewer consumer |

The two `.rdp` with four materials (`waterfall_falling_white_new`, `waterfall/waterfall_falling_white`)
differ only in `Order`; `ViewAligned`/`Additive`/`ColorBoost` agree, so `WaterfallScene` taking the
first particle's material loses nothing on the shipped data.

### Bugs / silent skips in the loader (fixed)

1. **`WaterfallFormatException` escaped the load.** `WaterfallScene` caught `FileNotFoundException`,
   `InvalidDataException`, `FormatException`, but not the reader's own exception type, so a
   malformed config/particle document ended the island load instead of being a skipped effect. Fixed
   in `WaterfallScene.TryReadEffect` (`WaterfallScene.cs:302`). Test
   `WaterReaderAuditTests.MalformedWaterfallConfigIsSkippedNotThrown`. No shipped file triggers it.
2. **Non-waterfall streams of a waterfall config were skipped silently** (`continue`). Now counted
   and printed (`water.waterfall.other-streams`, `:189`). 0 on the shipped 6 configs (all 19 emitters
   name a `waterfall` `.rdp`).
3. **Unread cfg/rdp fields were never printed by the viewer** (only by `--waterfalls`). Now one
   `water.waterfall.unread` line per loaded config (`ReportUnread`, `:321`); a missing `Color` is
   added to the existing `water.waterfall.emitter` count (`:283`). Test
   `WaterReaderAuditTests.ShippedWaterfallEmitterKeepsItsUnreadTransformerKeys`.

Open: the config filter `ConfigPath.Contains("waterfall")` (`WaterfallScene.cs`) means the 45 other shipped
configs that play waterfall `.rdp` streams (fountains, irrigation channels, dams) are not drawn by this
pass; they fall under the generic particle omission (`IslandPlacementAssets.cs:625`). Not changed.

## 4. Ambient `<Water>` block

Reader: `src/IslandEditor.Sequence/AmbientWater.cs`. 89 documents carry `<Water>`, all in
`data/config/engine/ambientsettings/local`, one `<Water>` block each. Islands name 8 of them
(301/301 resolve; `--water-audit`), and all 8 carry all 11 fields.

| field | docs | read by | consumer | verdict |
|---|---|---|---|---|
| `WaterColorDeep/x,y,z` | 88 | `AmbientWater.cs:112` | `cWaterColorDeep` (`constants_water.fxh:19`, `water_ocean.fx:443`) | OK |
| `WaterColorShallow/x,y,z` | 88 | `:113` | `cWaterColorShallow` (`:21`, `water_ocean.fx:444`) | OK |
| `ViewDepth` | 89 | `:114` | `cWaterViewDepth` (`water_ocean.fx:454`) | OK |
| `LightDepth` | 89 | `:122` | `cWaterLightDepth` (`water_ocean.fx:455`) | OK |
| `Absorption` | 88 | `:115` | `cAbsorption` (`water_ocean.fx:445`, `water_inland_water.fx:905`) | OK |
| `CausticsIntensity` | 73 (absent on 15 test/old docs, none used by an island) | `:123` | `cCausticsIntensity` (`water_ocean.fx:513`) | OK |
| `WaveAmplitude` | 88 | `:117` | `cWaveAmplitude` (`constants_water.fxh:65`, `water_ocean.fx:1041`) | OK |
| `WindDamping` | 88 | `:119` | `cWaveWindDamping` (`:67`, `water_ocean.fx:1044`) | OK |
| `WaveSeed` | 88 | `:121` | `cWaveSeed` (`:69`, `water_ocean.fx:1058`) | OK |
| `WaveSize` | 88 | `:116` | `cOceanPatchLength` (`:64`, `water_ocean.fx:1047`) - mapping INFERRED by name | OK (read) |
| `WaveChoppiness` | 88 | `:118` | `cChoppyScale` (`constants_water.fxh:38`, `water_ocean.fx:1206`) - mapping INFERRED by name | OK (read) |
| `WindStrength` (outside `<Water>`) | 89 (1 per doc) | `:120` | FFT wind | OK |
| `WindDirection` (outside `<Water>`) | 7 (none used by an island) | `:124` | `cWindDirection` | OK |
| `Version`, `WaterColor`, `CausticColor`, `ViewDepthExponent`, `WaveAmplitudes0-2`, `WaveVelocities0-2`, `WaveFrequencies0-2`, `WaveChoppiness0-2`, `FoamCreationThreshold`, `FoamCreationStrength`, `FoamStreaking` | 1 (`screenshot_earth_bob.xml`, no island uses it) | not read | printed by `ReportUnreadWaterFields` (`:167`) | gap reported (already) |

Parse checks: every read field's first match in the document lies inside `<Water>` in 89/89
documents (the regexes search the whole text; no tag is shadowed by an earlier block today).

### Bug 2 (fixed): vector component that does not parse became 0

`Rgb`/`Vector2OrNull` turned a component that does not parse into `0f`, i.e. a colour/vector no
document stores, instead of an absent field. Now the whole vector is null and the caller's NOT FOUND
path reports it (`AmbientWater.cs:225`, `:239`, `:258`). No shipped document triggers it. Test
`WaterReaderAuditTests.AmbientColourWithAnUnparsableComponentIsAbsent`.

## 5. Engine water textures (`src/IslandEditor.Viewer/Water/EngineWaterTextures.cs`)

Each exe name checked with `SequenceCore --find`; resolution is the engine's rule (named file, else
`<stem>_0.dds`, `EngineTextureName.Read`).

| exe name | resolves to | bound by viewer |
|---|---|---|
| `effects/water/waves_small_xz.dds` | itself (12,583,060 B) | yes |
| `effects/water/waves_small_y.dds` | itself | yes |
| `effects/water/caustics.dds` | itself | no (reported; shaders never sample it) |
| `effects/water/foam01.psd` | `foam01_0.dds` | yes |
| `effects/noise/perlin_noise.dds` | itself | yes |
| `effects/environment/rainsplash2_bump.dds` | itself | no (reported) |
| `effects/water/duckweed.psd`, `duckweed_norm.psd` | `*_0.dds` | no (reported: psLake gap) |
| `effects/water/algae.psd`, `algae_norm.psd` | `*_0.dds` | no (reported) |
| `effects/water/particles_spray2.psd` | `particles_spray2_0.dds` | no (reported) |
| `effects/noise/noise01.png` | `noise01_0.dds` (the `.png` does not ship) | yes |
| `effects/noise/noise_3d.dds` | itself | yes |

13/13 ship and resolve. OK.

## 6. Loader (`GameLoader.cs`, `SequenceCore --load`, 301 islands)

- Water-related references followed: waterfall placements via `guid` -> `assets.xml` -> `.cfg` ->
  `Config/Particles/Config/FileName` (1,753 exact), `.rdp` `TexturePath` (14) and `MovieTexPath`
  (471, rule `TextureMip0`), water material textures `cWaterFlowTex` (34), `cWaterDetailNormTex` (34),
  `cWaterDetailTex` (28). **0 water-related reference is unresolved** (`unresolved.tsv`: 25 rows, none
  water; the `rocks_coast` props are terrain props).
- **Gap (open):** the loader follows only values shaped `data/...`; `SessionSettings/GlobalAmbientName`
  is a name (`Moderate_01`), so the ambient document and its `<Water>` block are not in the loader's
  graph (`references.tsv`: 0 `ambientsettings` rows). `AmbientWater.Read` resolves it separately
  through `GamePathTable.AmbientLocalFile` (301/301). Closing it needs the path table in `GameLoader`
  (a constructor change and the `--load` command); not done here.
- The exe-named engine textures (source 5) are not data references and are outside the loader by
  design.

## Gaps left open

1. `Minimum`/`Maximum` (3,123 paths), CoastLine `d` (2,968), `PathColor` (1), `TangentScale` (1,813 work
   areas) - not read; printed every load. No viewer consumer needs them today.
2. `LakeType` ships on 0 lakes: Lake vs Swamp technique is NOT FOUND from data.
3. gamedata `Water` / `RiverGrid` bit grids: read, not consumed (no shader input found).
4. Waterfall cfg `MAIN` mesh/sequence keys, `MaxSH`, transformer `Conditions`/`ApplyRandomOffset`:
   kept and printed; read-but-unconsumed emitter keys listed in §3.
5. 45 non-`waterfall`-named configs (72 mention "waterfall", 27 of them name no waterfall `.rdp`; `--waterfalls`) with waterfall streams are not drawn by the waterfall pass.
6. Loader does not reach the ambient document (§6).
7. Lake `WaterColor` typing should move into the schema (§1, residual risk).
