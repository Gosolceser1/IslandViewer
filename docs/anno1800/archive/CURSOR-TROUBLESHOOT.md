# Cursor brief — troubleshoot and fix IslandEditor

Game: 1800        Topic: archive
Status: historical
Last verified: 2026-11-07 (mtime)
Supersedes: -        Superseded by: -

Paste this into Cursor. It is the working method and the current evidence, not a wish list.

## The one rule

**The shipped game is the only source of truth.** Every rendered value must trace to one of:

- a field in a shipped file (`file.db`, `.a7m`, `.tmc`, `.ctt`, `.dds`, `.xml`, `.cfg`, `.prp`, `.rdm`),
- a line in a shipped shader (`data/shaders/fx/*.fx`, `include/*.fxh`),
- a decompiled address plus the line that proves it (`exe 0x…`).

If none of those produces the value, do **not** type a plausible number. Print
`RenderOmission <what> <why>` and use the engine's neutral default (0 / 1 / identity). A value that
"looks right" is the bug, not the fix.

The viewer reads **only** `<game>\maindata`:

```
GameFileDatabase.Open(<game>\maindata\file.db) -> RdaFileSystem -> ArchiveGameDataSource
```

There is no package mode and no extracted-folder mode. `reference/decoded/native-islands` and
`%TEMP%\opencode\a7m-xml` are **verification references only**; no production code reads them.

## What "the island is not the game values" means in practice

Check these in order. Each is a place where a real shipped value can be replaced by a placeholder.

1. **Object transform** (`gamedata.data`). The engine composes
   `S(Mesh/Scale) · R(Mesh/Orientation) · T(Position)` (`IslandGameObject.Read`,
   `ConfigTransform.Compose`). A `<Prop>` child overrides `Position/Rotation/Scale/Color`. The
   `<Prop>` floats are raw 4-byte payloads, so they arrive as hex (`F135473F…`).
   Files: `IslandEditor.Sequence/GameDataTree.cs`, `AreaObjectPlacement.cs`,
   `IslandPlacementAssets.cs`, `IslandEditor.Viewer/PropModels.cs`, `PlacementGraphic.cs`.
2. **Rotation order.** Row-vector engine: `part.LocalTransform * parent`, i.e.
   `R_part * R_placement`, not the other way round. `PlacementGraphic.Walk` and `PropModels`.
3. **PropGrid** (`rd3d.data`). `PropGrid/Instances/None/{Index,Position,Rotation,Scale,Color,
   AdaptTerrainHeight}`; the transform is `T · R · S` applied to the mesh.
4. **GroundObjects** (`.tmc` pages). `docs/anno1800/island/GROUND-OBJECTS.md`. 502 instances on
   `moderate_3rdparty06_01`; `PositionsXZ` is float2, `RotationsY`/`Coverages` are bytes, and the
   arrays are repeated attributes that must be concatenated.
5. **Terrain gloss** (material `SpecFileName` map -> `GlossHeight.r` -> `roughness = 1 - gloss`).
   `Dx12Viewer` samples `materialSpecTex` (`t18`) per pixel and applies `roughness = 1 - gloss`
   (`Dx12Viewer.cs:695-699`); the software fallback uses `TerrainMesh.GlossRgba`.
6. **Lighting.** `EnvIrradiance` now loads the shipped `DiffuseCubePath0/1/2` (`R16G16B16A16_Float`)
   and uses the engine's `PrefilteredCubeSelection.Select(<Time>)` for the cube pair and blend
   (`functions_pbr_lighting.fxh:21-36`), and applies `<EnvironmentRotation>` as
   `CreateRotationY(angle)`. The specular environment cubes + BRDF LUT are loaded too. The remaining
   gap is only the `cPrefilteredSpecCubeSizeLog2`/roughness pairing, which is read from the loaded
   cube edge. Do not reintroduce the `(0.30,0.37,0.40)` constant.
7. **`positionY_OS = 0`** in `PropModels.AdaptInstancesToTerrainHeight`; the engine adds the
   per-instance object-space pivot offset (`prop_simple_pbr.fx:142`).
8. **`AdaptTerrainHeight` is per instance, not per vertex.** Engine: `AdjustToTerrainHeight`
   (`functions_terrain.fxh:295-303`) samples the height at each vertex's XZ.
9. **Prop color is `Vector4.One`.** `gamedata.data` carries `<Prop><Color>` and
   `<Mesh><DyeColorDetail>`; the viewer does not apply them.
10. **Water is a flat colour quad.** No FFT waves, reflection/refraction, or sky-scattering cube
    (`water_ocean.fx`, `docs/anno1800/engine/ENGINE-WATER.md`).
11. **Grass/flowers from `prop_sets.xml`** (`data/config/engine/prop_sets/prop_sets.xml`). The 502
    `.tmc` ground objects are drawn; the five `flowers_*.prp` in the material set's
    `ObjectFileName` are not generated.

## The seven documented substitutions

`docs/anno1800/audit/HARDCODE-AUDIT.md` lists them. They are real defaults, not game values:

| file:line | value | correct behaviour |
|---|---|---|
| `Viewer/Terrain.cs` | `ambient?.Exposure ?? 1f` | emit `RenderOmission`, keep neutral |
| `Viewer/Terrain.cs` | `ambient?.ToneMappingWhite ?? 1f` | same |
| `Viewer/Terrain.cs` | `ambient?.FogColor ?? Vector3.Zero` | same |
| `Viewer/Terrain.cs` | `ambient?.FogDensity ?? 0f` | same |
| `Viewer/AmbientSettings.cs` | parse failure -> `0f` | return `NOT FOUND` for the field |
| `Viewer/Water.cs` | parse failure -> `0f` | return `NOT FOUND` |
| `Viewer/TerrainMaterialColors.cs` | parse failure -> `0f` | return `NOT FOUND` |

The engine itself uses `Floats.Scale(...) ?? Vector3.One` and
`Floats.Quaternion(...) ?? -Direction yaw`; those defaults are allowed, but the absence must be
printed first (`NOT FOUND placement transform: …`), never silently applied.

## How to verify, not guess

1. **Dump the real RDA bytes** for any file:
   `IslandViewer --dump "<game>" "<gamePath>" "<out>"`.
2. **Probe a DDS header**: `IslandViewer --dds "<game>" "<gamePath>"`, or `--dds-png
   "<game>" "<gamePath>" <out.png>` to also write the decoded image.
3. **Trace every reader value**: `IslandViewer --trace-reader …` prints the document, FileDB path
   and raw bytes for each returned value.
4. **List islands**: `IslandViewer --list-islands`.
5. **Compare against the decoded corpus**:
   `reference/decoded/native-islands/<island>__interpreted_*.zip` contains `meshes/<lod>/<x>x<y>.xml`,
   `normalmaps/…xml`, `rd3d.xml`, `gamedata.xml`. Count the fields there and compare with the
   viewer log line. Example: `GroundObjects` total is 502, not 81 and not 318.
6. **Render and read the log**: `--screenshot <png> --size 3840x2160`. The log prints
   `albedo baked`, `normal baked`, `groundobjects`, `placement scale`, `AdaptTerrainHeight`,
   `props`, `cull`, and every `RenderOmission`.
7. **Diff two runs.** If a change breaks the water, compare the SRV descriptor slots. The water
   pass's scene-depth SRV is `t7`; the terrain per-pixel material specular array (gloss) is `t18`,
   and `t8` is unused by that path (`Dx12Viewer.cs:150-174`). Writing gloss into the water depth
   slot makes the water sample gloss and discard itself.

## Files to read first

| area | file |
|---|---|
| scene assembly | `src/IslandEditor.Sequence/IslandSceneLoader.cs` |
| gamedata objects + transform | `src/IslandEditor.Sequence/GameDataTree.cs`, `IslandPlacementAssets.cs` |
| prop assembly + cull | `src/IslandEditor.Viewer/PropModels.cs` |
| `.cfg`/`.prp` chain | `src/IslandEditor.Viewer/PlacementGraphic.cs`, `ObjectConfig.cs` |
| `.rdm` mesh | `src/IslandEditor.Viewer/Assets/RdmMesh.cs` |
| terrain build + near grid + ground objects | `src/IslandEditor.Viewer/Terrain/Terrain.cs` |
| material bake + gloss | `src/IslandEditor.Viewer/Terrain/TerrainMaterialColors.cs` |
| shaders, SRV heap, passes | `src/IslandEditor.Viewer/Rendering/Dx12Viewer.cs` |
| shadows | `src/IslandEditor.Viewer/Passes/ShadowPass.cs` |
| water | `src/IslandEditor.Viewer/Environment/Water.cs` (`WaterPlane` + `WaterSettings`) |
| decoded schema notes | `docs/anno1800/island/GROUND-OBJECTS.md`, `docs/anno1800/island/PROP-MODELS.md`, `docs/anno1800/engine/TERRAIN-BAKE.md`, `docs/anno1800/audit/HARDCODE-AUDIT.md` |

## Debug loop

1. Reproduce with a 4K screenshot and a filtered log.
2. Find the owning function (xref, vtable slot, or the reader that produced the value).
3. Decompile/read it. If `decomp` says `NO FUNCTION`, open the disposable project without
   `-readOnly`, create the function, then decompile. Do not report UNKNOWN before that.
4. Confirm the field/offset with the instruction that touches it.
5. Change the reader or shader to use the shipped value.
6. Re-render and compare. State the before/after number from the log.
7. If the value is absent, print `RenderOmission` and use the neutral default — never a guess.

## Acceptance

- No `?? <number>` or literal colour/scale on the island or render path without a shipped citation
  or a `RenderOmission`.
- The log's counts match the decoded corpus for the same island.
- The 4K frame shows the shipped water, the shipped object scales, the ground objects, and the
  analytical specular; every remaining difference is printed as a `RenderOmission` naming the
  shipped file or shader line that is missing.
