# Anno 1800 — terrain adaption of placed models, all three arms (2026-11-29)

Game: **Anno 1800** only. Change: `ABSOLUTE_TERRAIN_ADAPTION` and `VERTEX_COLORED_TERRAIN_ADAPTION`
were printed as `RO-TERRAIN-ADAPT-VARIANT` ("not adapted yet") on every island; the rule is now read
from the shipped shader and applied. Anno 117 was not touched.

## 1. The shipped rule (read from `maindata`, not guessed)

`data/shaders/include/model_materials.fxh` and `model_base.fxh`, extracted with
`SequenceCore --archive-cat "<game>" data/shaders/include/model_base.fxh`:

- `ADJUST_TO_TERRAIN_HEIGHT` is a **material constant**, not a compile define:
  `bool ADJUST_TO_TERRAIN_HEIGHT { default = false }` (`model_materials.fxh:219-226`), compiled as
  `float ADJUST_TO_TERRAIN_HEIGHT` (`:389`). It gates the whole block:
  `if (ADJUST_TO_TERRAIN_HEIGHT && !GetNoTerrainAdapt(modelConstant))` (`model_common.fxh:148`).
- Inside the block, `AdaptModelToTerrainHeight` (`model_base.fxh:485-501`):
  - `#ifdef ABSOLUTE_TERRAIN_ADAPTION` → `newY = SampleTerrainHeightMap(vertexPosWS) + 0.01`;
  - otherwise → `AdjustToTerrainHeight` → `newY = vertexPosWS.y + (h - objectPosY)`
    (`functions_terrain.fxh:295-303`);
  - `#if defined(VERTEX_COLORED_TERRAIN_ADAPTION) && defined(VERTEX_COLOR_ENABLED)` →
    `factor = 1 - input.Color.r; newY = lerp(vertexPosWS.y, newY, factor)`.
- `VERTEX_COLOR_ENABLED` is **derived from the vertex-coloured define**:
  `#ifdef VERTEX_COLORED_TERRAIN_ADAPTION / #define VERTEX_COLOR_ENABLED` (`model_materials.fxh:415-418`),
  so a variant compiled with the flag also has the model vertex colour it needs. No separate
  vertex-format variant selection is required.
- `objectPosY` is the packed 6.9 fixed-point value:
  `GetApproxObjectPosY` = `(modelConstant.y >> 17) / 512 - 4`, clamped to `[-4, 60)`
  (`model_base.fxh:195-202`); the viewer already packs that value in the model passes.

The 0/1 distribution matters: of the shipped `.cfg`s, `ADJUST_TO_TERRAIN_HEIGHT>1` occurs in **2,385**
files, `VERTEX_COLORED_TERRAIN_ADAPTION>1` in **44**, and `ABSOLUTE_TERRAIN_ADAPTION>1` in **23** — and
**all 23 absolute files are also vertex-coloured** (bridges `africa_bridge_*`, `bridge_road_high_*`,
harbour modules `harbor_14*`, `monument_01_*`). There is no absolute-without-vertex-colour material in
the install. The combined arm is the one that has to work.

## 2. What changed in the viewer

| file | change |
|---|---|
| `ObjectConfig.cs` | `ObjectTerrainAdaption` enum (`None`/`Relative`/`Absolute`/`VertexColored`/`AbsoluteVertexColored`) and `ObjectMaterial.TerrainAdaption`, applying the ADJUST gate and the ABSOLUTE/VC precedence |
| `PropModels.cs` | `PropModel.TerrainAdaption` carries the arm; computed `AdjustToTerrainHeight`/`AbsoluteTerrainAdaption`/`VertexColouredTerrainAdaption` |
| `PropModels.PlacementLoad.cs` | every arm clears the instance `NoTerrainAdapt` bit; logged `N relative, N absolute, N vertex-coloured`; the old blanket omission is now only the (rare) ABSOLUTE-without-ADJUST case |
| `Dx12Viewer.ShippedModelPbr/Water/Glass.cs` | `TerrainAdaptionDeficit` refuses a part whose arm needs a compile define the selected variant does not carry (e.g. `ABSOLUTE_TERRAIN_ADAPTION`), instead of drawing it unadapted; the part falls back to Prop.hlsl |
| `Dx12Viewer.Props.cs` | the prop fallback and the shadow pass carry the arm; `PropHlsl` gets relative (1) or absolute (5) and a vertex-coloured fallback prints `RO-TERRAIN-ADAPT-VARIANT` per mesh |
| `Passes/ShadowShader.cs` | mode 1 (relative) and mode 5 (absolute, `h + 0.01`); a vertex-coloured caster uses the arm without the colour lerp and says so |
| `Shaders/Prop.hlsl` | mode 5 branch: `y = SampleTerrainHeightMap(xz) + 0.01` |
| `Passes/PropConstantLayout.cs` | `TerrainAdaptRelative = 1`, `TerrainAdaptAbsolute = 5` (2/3/4 were the decal modes) |
| `ViewerSwitches.cs` | `ISLAND_TERRAIN_ABSADAPT` (default on; `0` is the pre-fix A/B arm) |

`VERTEX_COLOR_ENABLED` is not injected by the viewer: the shipped variant defines it itself, so the
compiled `model_pbr`/`model_water`/`model_glass` shader runs the lerp when the material asks for it.

## 3. Verification

- **Build:** `dotnet build src/IslandEditor.Viewer -c Release` → 0 warnings, 0 errors.
- **Tests:** `dotnet test tests/IslandEditor.Tests -c Release` → **696 passed, 0 failed, 0 skipped**,
  including the 8 new `ObjectTerrainAdaptionTests` (gate and precedence; `ABSOLUTE` without `ADJUST`
  adapts nothing).
- **Frame regression:** `colony03_a03_01 --screenshot --size 320x180` before and after the change:
  SHA-256 `43F2054F50827D9A8A4CE60FD04054EC2A084E2CFD585DB4D0CD681C70493F17`, **byte-identical**
  (99,335 B). The island reports `190 relative, 0 absolute, 0 vertex-coloured` and no longer prints the
  blanket `RO-TERRAIN-ADAPT-VARIANT` line.
- **Why the frame cannot move on shipped data:** the absolute/vertex-coloured materials are on
  **player-buildable** objects (bridges, harbour modules, monuments); a shipped island document contains
  only static placements. A dump-props sweep of **28 islands** across all sessions
  (`moderate_*`, `colony02_storyisland_*`, `colony03_a*`, `campaign_colony01_*`, `campaign_moderate_*`,
  `moderate_battlesite_*`) found **0 absolute and 0 vertex-coloured placements** (relative counts
  0…326 per island). So the change is correct for the data class but has no visible effect on the
  shipped islands; a save with a built bridge would exercise it. This is stated rather than hidden.

## 4. What is still not exact

- The viewer's own Prop.hlsl and shadow vertex layout have no model vertex colour. A vertex-coloured
  part that reaches either path keeps its stored Y (Prop.hlsl) or uses the arm without the lerp
  (shadow), and both print `RO-TERRAIN-ADAPT-VARIANT`. Shipped data never reaches that path today (the
  shipped model passes accept the variants); it is reported, not silently approximated.
- The A/B switch `ISLAND_TERRAIN_ABSADAPT=0` was not exercised on a shipped island for the same reason.

## 5. Reproduce

```
SequenceCore --archive-cat "<game>" data/shaders/include/model_base.fxh
SequenceCore --archive-grep "<game>" .cfg ABSOLUTE_TERRAIN_ADAPTION>1
IslandViewer "<game>" colony03_a03_01 --screenshot out.png --size 320x180
dotnet test tests/IslandEditor.Tests -c Release
```
