# Anti-aliasing in the engine — what the settings actually do (2026-11-07)

Game: 1800        Topic: engine
Status: current
Last verified: 2026-11-07 (mtime)
Supersedes: -        Superseded by: -

Found by cross-referencing the exe's strings, the shipped shaders and `engine.ini` (user request:
"cross reference with game data and the exe"). Read-only, project `ghproj_power`.

## No SMAA in the shipped renderer

- No shipped `.fx` / `.fxh` source contains `SMAA` (grep over `data/shaders`); only compiled
  `.fxo` cache entries match the bytes.
- In the exe, `SMAA` occurs once as text: the settings key name at `0x1451e90f8`
  (file `0x51e86f8`), next to `Anti-Aliasing`, `VSYNC`, `PostEffects`, `FSRUpscaling`. The other byte
  match (file `0x1075133d`) is inside obfuscated code.
- `SHADER_AA_SAMPLES` (`model_glass.fx:148-170`, `model_water.fx`, `model_planet_water.fx`) is
  shader-side **specular** anti-aliasing (several normal samples per pixel), not screen AA.

## The quality-option table

`.rdata 0x145f046a0`, 13 `char*` entries, printed by two formatters (`FUN_141cd13c0`, and
`FUN_141eb11b0`, which writes the benchmark CSV's `Settings:` line):

| index | option | value at `CEngineSettings` (`[0x1462bc5e8]`) |
|---|---|---|
| 0 | Water | `+0x4c` |
| 1 | Lighting | `+0x50` |
| 2 | Shadow | `+0x54` |
| 3 | Terrain | `+0x58` |
| 4 | Texture | `+0x5c` |
| 5 | **Anti-Aliasing** | **`+0x60`** |
| 6 | **SMAA** | **`+0x64`** |
| 7 | Shader | `+0x68` |
| 8 | PostEffects | `+0x6c` |
| 9 | VSYNC | `+0x70` (independent match: the Present sync interval field found by the frame-pacing trace) |
| 10 | Object | `+0x74` |
| 11 | ViewDistance | `+0x78` |
| 12 | FSRUpscaling | `+0x7c` |

`FeedbackQualityLevel` (in `engine.ini`) is not in this table.

## Anti-Aliasing = an MSAA mode index

`0x141e98a02` (post-effect technique setup):

```
ESI = settings+0x60                                  ; Anti-Aliasing
if (ESI != 0 && ESI < count(gfx+0x40 .. gfx+0x48))  ; gfx = [0x1462bc5e0], 0x30-byte mode records
    define "MSAA_ENABLED" = 1                        ; 0x14520b8a0
    define "AA_SAMPLES"   = modes[ESI] + 0x20        ; 0x14520b890: that mode's sample count
```

So the game anti-aliases with **hardware MSAA**; the setting is an index into the device's
supported-mode list, and 0 = off. The user's Custom preset has `Anti-Aliasing: 2`. The order and
content of the mode list (`gfx+0x40`) are not decoded yet — INFERRED that it lists the device's
supported sample counts in ascending order (1, 2, 4, 8 on most GPUs, making index 2 = 4x); a live read
of `gfx+0x40` would confirm it.

## SMAA = carried, no reader found

`settings+0x64` has no direct reader in `.text` (`tools/annore/field_readers.py 1462bc5e8 60 64`,
142 loads of the settings pointer followed: 2 direct reads of `+0x60`, none of `+0x64`). It reaches
the render thread only inside two bulk copies of `settings+0x40..+0x7f` into render messages
(`0x141c45908`, `0x141c459b1`; type `0xa`, `0x40` bytes). Its consumer, if any, is on the
render-thread side or in `.text1`. **NOT FOUND** — so the viewer must not invent an SMAA pass.

## Consequence for the viewer

The jagged edges come from the missing **MSAA**, which is what the game uses. The port: an MSAA
scene target with the sample count from the device's supported modes at the shipped index, resolved
before the post tail.

## Other quality options — direct readers decoded (2026-11-07)

`tools/annore/field_readers.py 1462bc5e8 …` then `tools/annore/site_context.py` (ghproj_power):

| option | site | instruction | effect |
|---|---|---|---|
| Water `+0x4c` | `0x141e4a36e` | `CMP [RAX+0x4c],2; JL` → `CALL 0x141e4b9e0` | Water ≥ 2 sets up the `data/shaders/fx/posteffect_ssr.fx` pass (screen-space reflections) |
| Water `+0x4c` | `0x141e7947d` | same gate → `CALL 0x141e4b9e0` | second SSR call site |
| Water `+0x4c` | `0x141d5733f`, `0x141e670e6` | `CMP …,2; JL`, then four non-null resource checks | reflection resources gated on Water ≥ 2 (INFERRED: same SSR resources) |
| Shader `+0x68` | `0x141e98726` | `LEA RDX,'SHADER_QUALITY'; CALL 0x14004f950` | value becomes the `SHADER_QUALITY` shader define |
| Object `+0x74` | `0x141c9dc5e` | `CMP [RAX+0x74],2; JC` | Object ≥ 2 gates a branch — consumer not yet decoded |
| ViewDistance `+0x78` | `0x141da0fe5` | read into a terrain-block function | not yet decoded |
| FSR `+0x7c` | 6 sites (`0x141c41115` …) | not yet decoded | — |

Shadow `+0x54`, Terrain `+0x58`, Texture `+0x5c`, PostEffects `+0x6c`, Lighting `+0x50`: no direct
reader after a load of the settings pointer; they reach the render thread inside the bulk copies at
`0x141c45908`/`0x141c459b1`. Their consumers are NOT FOUND in the paths examined.

### SSR does not apply to the ocean (shipped shaders, 2026-11-07)

- `posteffect_ssr.fx` only copies last frame's colour/depth (`csSSRCopyDefault`) and runs a bilateral
  blur (`SSRBlurX`/`SSRBlurY_TAA`). The ray march is `functions_ssr.fxh` `ComputeScreenSpaceReflection`,
  called from `model_water.fx:694` (water *models*, parameters 30/2/1.0/1.02/0.5); the result is read by
  `water_inland_water.fx:411,820` (`GetScreenSpaceReflection`).
- `water_ocean.fx` never calls either function. It defines `ENABLE_REFLECTION_MAP` (`:23`) and
  reflects the sky cube plus the planar reflection target from `water_reflection.fx`
  (`tWaterReflection`, `RTT_WATER_REFLECTION`).
- The viewer draws only the ocean, so an SSR pass there would contradict the shipped shader. The
  ocean's missing reflection is the planar `RTT_WATER_REFLECTION` pass; SSR is relevant only once
  inland water / water models are drawn.

### Ocean planar reflection — engine side (2026-11-07, ghproj_power)

- Targets are created in `FUN_141ec3b70` (callers `0x141ec258e`, `0x141ec5521`):
  `RT_REFLECTION_MAP_COLOR` (`0x141ec3d33`, 3 mips), `RT_REFLECTION_MAP_DEPTH` (`0x141ec3d95`),
  `RT_REFLECTION_MAP_TEMP` (`0x141ec3ef6`). They exist only when `settings+0xec` or `settings+0xed`
  is non-zero (`0x141ec3ba6`/`0x141ec3bb0`); both axes are scaled by the float `settings+0xf0`
  (`*(lVar5+0xf0)` stored as width and height factor, `settings = [0x1462bc5e8]`).
- `settings+0xec` is also read by `CreateTerrainQuadNode` (`0x141de222c`); `+0xed` at `0x141c5fa6b`,
  `0x141d13007`, `0x141d13477`, `0x141d82dd2`. Their meanings are NOT decoded.
- Pass list (`0x141c38d0b` …, `FUN_141c3d9f0` registrations): `Terrain Reflection` (`0x141c39500`),
  `Cloth Reflection`, `Particle Reflection`, plus `Prop`/`Model Reflection` strings at
  `0x1451e3f50`/`0x1451e3f60`.
- Filter: `water_reflection.fx` `psWaterReflection` (10-tap, alpha-gated, shifted up 2 texels).
  Consumer: `water_ocean.fx:403-430` (`cReflectionColorMap`/`cReflectionDepthMap`, `min(0.9, a·N.y^(1+32r))`,
  horizon factor 0.6–1.0, lerp with the sky reflection).
- **NOT FOUND:** the values of `settings+0xec`, `+0xed`, `+0xf0`. They are in no engine.ini key and no
  store was found after a load of the settings pointer (`field_readers.py 1462bc5e8 f0 ec ed`). A live
  read-only read of the game process gives them; until then the target size cannot be set from data.
- Viewer prerequisite: its ocean has no sky reflection or Fresnel yet (`WaterPS` is the depth-colour
  lerp only), so the planar map also needs `ComputeFresnel` and the sky-cube term from `water_ocean.fx:338-371`.

### Live read 2026-11-07 (read-only, `tools/annore/live_state.py`, game on a moderate island, 3840×2160)

`settings+0xec = 1`, `settings+0xed = 1`, `settings+0xf0 = 1.0` → the reflection targets exist and are
**full back-buffer size** (3840×2160 here). Quality values `+0x4c..+0x7c` at this moment:
`[2,3,4,2,2,1,1,2,1,1,4,4,0]` (Water 2, Lighting 3, Shadow 4, Terrain 2, Texture 2, AA 1, SMAA 1,
Shader 2, PostEffects 1, VSYNC 1, Object 4, ViewDistance 4, FSR 0); bake factor `+0xb0 = 1.75`.
Sample size: one preset. Whether `+0xf0` changes with the Water tier is NOT established; the viewer
must read it as "1.0 measured at Water 2" and print that.
