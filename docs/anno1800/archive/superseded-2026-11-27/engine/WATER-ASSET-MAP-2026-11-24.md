# All water in `maindata` — the assets and the engine readers that consume them

Game: 1800        Topic: engine
Status: current (loader map partly LOCATED, see the status column)
Last verified: 2026-11-24 23:40 CST

Install: `C:\Program Files (x86)\Steam\steamapps\common\Anno 1800\maindata`.
This covers **every water source**, not only the sea around the island: the ocean, the island's
water grids, rivers/lakes/coast lines, waterfalls and their particle animations, inland-water and
caustic textures, and the shipped water shaders.

Measured from the archive index (`SequenceCore --find` over 14 water terms) and from the
301-island water audit (`SequenceCore --water-audit`, **301/301 islands read, 0 failed**).

## 1. What ships

| family | count | what it is | examples |
|---|---|---|---|
| water shaders | 14 files | the **math**: `water_ocean.fx`, `water_inland_water.fx`, `water_effects.fx`, `water_cluster_flow.fx`, `water_physical_waves.fx`, `water_reflection.fx`, `underwater.fx`, `underwater_builder.fx`, `model_water.fx`, `model_planet_water.fx`; headers `constants_water.fxh`, `functions_water.fxh`, `constants_inland_water.fxh` | `data/shaders/fx/water_ocean.fx` (57,960 B) |
| ocean | 1 shader + 4 UI textures | `water_ocean.fx`; the rest are UI `bg_ocean_*` icons, not sea assets | `data/shaders/fx/water_ocean.fx` |
| island water grids | 301/301 islands | `WaterInfos` + `WaterFlow` = 4 B/cell; `World Water` + `RiverGrid` = 1 bit/cell (0.125 B); seven size classes 32²/64²/96²/128²/160²/192²/384², the 1-bit grids at exactly 2× the 4 B grids | `moderate_l_01_river_01.a7m` |
| water splines | 911 paths / 14,266 knots | `River` 521 paths (8,217 knots), `CoastLine` 369 (2,968), `Lake` 6 (59), `GameObject/River` 15 (140), plus 2,214 non-water bezier paths; 517 paths carry a `WaterColor`; **0 malformed knots** | `EditorObject/River`, `GameObject/River` |
| waterfalls | 69 paths | 6 `.cfg` + 20 `.rdp` particle documents, plus `.bfg`/`.ifo`/`.rdm` and textures (`waterfall_diff`, `waterfall_flowmap`, `waterfall_foam`) | `data/graphics/effects/animated/waterfall_01.cfg`, `data/graphics/effects/particles/water/waterfall/waterfall_stream_top.rdp` |
| waterfall placements | 4,765 on 100 islands | 3,093 `waterfall [VisualObject]` + 1,600 audio spots (`Spot_Waterfall_*`) + 20 sound emitters | per-island CSV |
| caustics / inland / foam textures | 1 + 3 + ~45 | `data/graphics/effects/water/caustics.dds`, `data/graphics/effects/inland_waters/ripples.dds`, `waterfall_foam_*` / `effects_water_foam_01_*` | |
| ambient `<Water>` | 89 of 116 documents | 11 fields (see `WATER-AMBIENT-CENSUS-2026-11-24.md`) | `ambientsettings/local/Moderate_01.xml` |

Note on "river": of 41,639 paths matching the word, the great majority are **island bundles whose
name contains `river`** (`data/sessions/islands/pool/...river...a7m`) and their terrain pages
(`.ctt` 14,712, `.tmc` 6,852, `.dds` 19,641). A river is terrain plus a spline plus the water
grids — there is no separate "river asset".

## 2. The engine readers — string → site → callee

`whereis --raw` (no JVM) resolves a data field or path literal to the code that loads it. This is
the loader map; a "LOCATED" row has the string, the `LEA` site and the call after it, but the
callee's semantics still need a decompile (blocked while the render gate holds the machine).

| data | exe string (VA) | load site | callee after the load | status |
|---|---|---|---|---|
| `WaterInfos` (rd3d.data field) | `0x145201038` ascii | `0x14f99d38e` (in the obfuscated `0x14f…` region) | `0x140099350` | **PROVEN**: named-field resolver `0x140099350` (§2a); the wider chain is `FUN_141DBEEB0` looking the field up by FNV-1a `0x145201038` (`IslandWater.cs`, `ENGINE-SEQUENCE-ISLANDS.md` §4) |
| `WaterFlow` (texture map) | `0x1451f6c30` `cWaterFlowMap` ascii | `0x141d1bccc`, `0x141ec59c1` | `0x14004f950` | LOCATED — both sites are in the water-manager code (`0x141d1…`, `0x141ec…`) |
| `WaterFlow` texture object | `0x1451f6bc0` `SessionWater m_pWaterFlowTex` utf16 | `0x141d196e7` | `0x140051850` | LOCATED — a debug-name assign at the texture's creation |
| `RiverGrid` | `0x145076a40` ascii | `0x14029235b`, `0x1402923ba`, `0x1402924f6` | `0x1402b66a0` | **PROVEN**: read/write dispatcher — `1402b66aa CMP byte ptr [RCX+0x40],0x0`, read arm `1402b66b6 CALL 0x140099350` (§2a) |
| `CausticsIntensity` (ambient field) | `0x1451e8ca8` ascii | `0x141c71451` | `0x140090960` | **PROVEN**: `140090983 CMP byte ptr [RCX+0x91],0x0` selects read vs write; the read arm walks the field list at `+0x20` and compares the name (§2a) |
| caustics texture path | `0x14520d420` utf16 `data/graphics/effects/water/caustics.dds` | `0x141ec353e` | `0x140051850` | PROVEN as a **hardcoded engine path**: the caustics texture is not named by any data file |
| effect type `EFT_PARTICLE` | `0x14507c2d0` ascii | `0x1415ed3a8` | `0x14160a920` | LOCATED — effect factory |
| effect type `EFT_INLANDWATER` | `0x14507c2e0` ascii | `0x1415ed393` | `0x14160a920` | LOCATED — same factory, different type |
| water/underwater shader paths | `0x1451eb420` utf16 `data/shaders/fx/particle.fx` (one of many) | `0x141cb756b` | `0x140051850` | PROVEN that shader paths are engine literals; `water_ocean.fx` itself is **not** a literal — the name is composed, so the `.fx` is referenced by data/effect records |

### 2a. The three functions that make it a loader

Read at instruction level on 2026-11-24, after the render gate freed the machine:

- **`0x140090960` — named field accessor, direction-selecting.**
  `140090983 CMP byte ptr [RCX+0x91],0x0` / `14009098a JNZ 0x1400909f7`. The `+0x91 == 0` arm is the
  write side (`14009098c CALL 0x14008b120`, then `0x14008bb90`, `0x14008b280`); the other arm walks
  the field list at `[RCX+0x20]`, compares the requested name byte by byte, and on a match calls
  `0x14008bb90` and returns 1, else `0x14008c070`. This is the accessor the ambient
  `<CausticsIntensity>` goes through — and the same `+0x91` read-vs-write flag AGENTS.md records.
- **`0x1402b66a0` — list-field dispatcher (used for `RiverGrid`).**
  `1402b66aa CMP byte ptr [RCX+0x40],0x0` / `1402b66b4 JZ 0x1402b66f0` selects write vs read. The read
  arm is `1402b66b6 CALL 0x140099350`; on success `1402b66c5 CALL 0x141f7aa60` links the parsed node
  and `1402b66ca DEC dword ptr [RBX+0x78]` pops one. The write arm reaches `0x140098f20` /
  `0x140098ec0`, which the project corpus already names `FileDb_WriteTag` / `FileDb_WriteEnd`.
- **`0x140099350` — named-field resolver.**
  `140099366 CALL 0x14004f950` builds the field name, `140099374 CALL 0x1400b1f40` maps it to an index
  (`-1` = not found); the code then walks the node list comparing `*(short *)(node+0x10)+4` against
  that index and pushes the matching node onto the vector at `param_1+0x88`, bumping the count at
  `+0x78`.

So `WaterInfos`, `WaterFlow` and `RiverGrid` are read by the **same generic named-field machinery as
every other FileDB field**, not by a bespoke parser. That is the real runtime loader for the water
grids — and it is why the field *name* matters as much as the bytes.

What this shows: **every water family has a runtime consumer reachable from a string or a field
name**, and the ones that are data-driven (`WaterInfos`, `WaterFlow`, `RiverGrid`, ambient fields)
load through the same generic reader families the rest of the loader uses. The two hardcoded
pieces are the caustics texture path and the shader path prefix — both are engine content, not data.

## 3. "The engine keeps all the math"

That is exactly what the data shows, and it splits into three layers:

1. **Parameters (data)**: the ambient `<Water>` block; the four island grids (`WaterInfos` =
   depth / coast waves / beach-vs-cliff / static foam; `WaterFlow` = flow X/Z + distance from coast,
   channels `functions_water.fxh:45-63`); the spline knots and `WaterColor`; the waterfall `.cfg`
   particle parameters and `.rdp` streams; `CausticsIntensity`.
2. **Math (shipped shaders)**: the 14 `.fx`/`.fxh` files above. These are shipped source — the
   viewer can compile the engine's own water math instead of re-deriving it, which is the rule in
   AGENTS.md "before writing a parser or decoder, use what the engine ships".
3. **Math (exe)**: the ocean FFT compile/update (`0x141daa620` / `0x141daaf70`, constants traced in
   `ANNO1800-WATER-CONSTANTS-TRACE.md`), the height-map init (`0x141d18260`), the particle
   simulation behind `EFT_PARTICLE`, and the caustics/shader wiring. The constants among these are
   now readable from the binary with a build guard: `tools/annore/engine_constants.py`
   (48/48 PASS) — `ENGINE-CONSTANTS.md` §5 gives the loader contract.

## 4. What is still missing to call it a loader

- **Decode-verify the four LOCATED readers** with Ghidra once the render gate frees the machine:
  `0x1402b66a0` (RiverGrid), `0x140099350` (WaterInfos), `0x14160a920` (effect factory),
  `0x140090960` (numeric ambient field). The goal is one instruction-level statement each:
  which bytes it reads for which grid/type, and where the value lands.
- **The `.rdp` particle stream** is decoded by the project already (`WaterfallEffect.cs`,
  `docs/anno1800/water/ANNO1800-WATER.md`) — what is missing is the exe-side proof that the
  decoder's field order matches the engine's particle initialiser, not just that it reads.
- **`water_ocean.fx`'s name composition**: find the record/string that names it, so the shader
  choice is data-driven like everything else.

## 5. Reproduction

```powershell
# asset inventory (paths per term)
foreach ($t in 'waterfall','water','river','lake','ocean','foam','caustic','wave','splash','stream','shore','coast','underwater','inland') {
  SequenceCore --find "<game>" $t | Set-Content "$env:TEMP\phx\water-assets\$t.txt"
}
# population audit: grids, splines, waterfalls, ambient
SequenceCore --water-audit "<game>" "$env:TEMP\phx\water-audit-all.csv"      # 301/301, 0 failed
SequenceCore --waterfalls "<game>" "$env:TEMP\phx\waterfalls.csv"
# engine strings and their load sites (no JVM)
tools\annore\ghidra.ps1 whereis --raw WaterInfos
tools\annore\ghidra.ps1 whereis --raw RiverGrid
```

Artifacts: `%TEMP%\phx\water-assets\*.txt` (per-term path lists), `%TEMP%\phx\water-audit-all.csv`
(301 rows, grid sizes, spline counts, waterfall placements per island).
