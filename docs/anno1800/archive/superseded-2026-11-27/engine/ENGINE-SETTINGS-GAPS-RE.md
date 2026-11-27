# Graphics settings — RE work order for the rows the viewer does not model

Game: 1800        Topic: engine
Status: current
Last verified: 2026-11-07 (mtime)
Supersedes: -        Superseded by: -

Source of the list: the viewer's own "not modelled" table. Source of the keys: the settings registry
dumped from `Anno1800.exe` at `0x14515fe00…0x145160a6c` (file offsets 85,323,900+, image base
`0x140000000`). The registry is walked by `0x1417dc170`, which registers each `<Name>` /
`Get<Name>` / `Set<Name>` triple as a property with a function pointer.

## 1. Registry keys (proven addresses)

| menu row | registry names | addresses (corrected: the first pass was +0x384) |
|---|---|---|
| Gamma | `Gamma` (config schema), `GetGamma`, `SetGamma` | `0x1450ff618`, `0x14515fb90`, `0x14515fba0` |
| AntiAlias | `AntiAlias`, `GetAntiAlias`, `SetAntiAlias` | `0x14515fbd8`, `0x14515fbe8`, `0x14515fb08` |
| Shader | `Shader`, `GetShader`, `SetShader` | `0x14515fb3c`, `0x14515fb48`, `0x14515fb58` |
| Shadow | `Shadow`, `GetShadow`, `SetShadow` | `0x14515feec`, `0x14515fef8`, `0x14515ff08` |
| Posteffects | `Posteffects`, `GetPosteffects`, `SetPosteffects` | `0x14515ff38`, `0x14515fe50`, `0x14515fe60` |
| ViewDistance | `ViewDistance`, `GetViewDistance`, `SetViewDistance` | `0x14515fe80`, `0x14515fe90`, `0x14515fea0` |
| FixSunPosition | `FixSunPosition`, `GetFixSunPosition`, `SetFixSunPosition` | `0x14515fec0`, `0x14515fdc0`, `0x14515fdd8` |
| GraphicAdapter | `GetGraphicAdapter`, `SetGraphicAdapter` | `0x14515fc38`, `0x14515fc50` |
| Upscaling (FSR) | `GetUpscaling`, `SetUpscaling` | `0x14515fe00`, `0x14515fe10` |
| Texture | `Texture`, `GetTexture`, `SetTexture` | `0x14515fb18`, `0x14515fb20`, `0x14515fb30` |
| Lighting | `Lighting`, `GetLighting`, `SetLighting` | `0x14515fb68`, `0x14515fed0`, `0x14515fee0` |
| Water | `GetWater`, `SetWater` | `0x14515ff18`, `0x14515ff28` |
| Object | `SetObject` | `0x14515fe70` |
| Terrain | `SetTerrain` | `0x14515feb0` |
| Feedback | `SetFeedback`; `FeedbackQualityLevel` | `0x14515fdf0`; `0x1450ffab8` |
| GraphicsQuality | `GraphicsQuality`, `Get/SetGraphicsQuality` | `0x14515fc68`, `0x14515fc78`, `0x14515fb78` |

The addresses are derived from the PE section table (VA = section VA + file offset − raw pointer), not
from a hand offset; `GetGamma` `0x14515fb90` and `SetGamma` `0x14515fba0` agree with the independent
capstone pass. **The first version of this table was 0x384 too high — do not reuse it.**

Tier → fields is already proven for the **nine** `QualityLevelN` floats
(`docs/anno1800/engine/ENGINE-GRAPHICS-SETTINGS.md` §3). What is missing is what the *other* rows do.

## 1b. Cross-reference — what is already proven (do not re-derive)

| row | already proven | where | what remains |
|---|---|---|---|
| AntiAlias | it is an **MSAA mode index** (`settings+0x60`), not a post pass: `0x141e98a02` sets `MSAA_ENABLED=1` and `AA_SAMPLES = modes[index]+0x20`; SMAA (`+0x64`) has **no reader** — NOT FOUND | `ENGINE-ANTIALIASING.md` §AA/§SMAA | the content/order of `gfx+0x40` (INFERRED ascending sample counts); the viewer has **no MSAA pass** (implementation gap) |
| Water | Water ≥ 2 gates the SSR pass (`0x141e4a36e`, `0x141e7947d`); ocean planar reflection targets exist (`FUN_141ec3b70`), `settings+0xec/+0xed/+0xf0` live-read 1/1/1.0 | `ENGINE-ANTIALIASING.md` §SSR/ocean | whether `+0xf0` follows the Water tier (not established); the viewer lacks Fresnel + sky-cube term |
| Shader | the value becomes the `SHADER_QUALITY` shader define (`0x141e98726`) | same | does the viewer pass the define? |
| Object | Object ≥ 2 gates a branch (`0x141c9dc5e`) | same | the consumer is not decoded |
| ViewDistance | read at `0x141da0fe5` | same | not decoded |
| FSR | six read sites (`0x141c41115` …) | same | none decoded |
| Shadow | **one** `RT_SHADOW_DEPTH` 2048², an atlas of partitions, depth-only | `ENGINE-SHADOW-PASS.md` rows 1-4 | what the Shadow tier changes (partition count / map size) |
| Terrain / Texture / Posteffects / Lighting | no direct reader after a load of the settings pointer; they reach the render thread in the bulk copies `0x141c45908`/`0x141c459b1` | `ENGINE-ANTIALIASING.md` §other | consumers **NOT FOUND** in the paths examined |
| Gamma | — | — | fully open: getter/setter function, storage, application, clamp |
| Feedback | `FeedbackQualityLevel` is **not** in the 13-entry quality table; it is an `engine.ini` key | `ENGINE-ANTIALIASING.md` §table | what it controls |
| GraphicAdapter | `Get/SetGraphicAdapter` exist in the registry | §1 above | does the setter recreate the device? |

The shipped values observed in one live session (`engine.ini`): Water 2, Lighting 3, Shadow 4,
Terrain 2, Texture 2, AA 1, SMAA 1, Shader 2, PostEffects 1, VSYNC 1, Object 4, ViewDistance 4, FSR 0
(`ENGINE-ANTIALIASING.md` §live read).

## 2. Work items (one question each, answer = address + proving line)

1. **Gamma** — where does `SetGamma` store the value, and where is it applied (swapchain / a shader
   constant / a post pass)? What range does the getter clamp to? `GetGamma`/`SetGamma` at
   `0x14515ff14`/`0x14515ff24` are the registry names; the function pointers are in the table that
   `0x1417dc170` walks.
2. **AntiAlias** — the viewer has **no AA pass**. What does the engine do for Off/2x/4x/8x: MSAA on
   the main targets, or a post AA? Which render-target sample counts and which pass/entry point?
3. **Shadow** — the viewer renders **one** 2048² partition. How many partitions and what map size
   does each tier select, and where is the partition count read? (`docs/anno1800/engine/ENGINE-SHADOW-PASS.md`)
4. **Posteffects** — the viewer applies tone map/dither/gamma/bloom/eye adaptation/LUT but not the
   **filmic tone-map branch** or the **stencil-gated darkening**. Find the branch predicate and the
   stencil test.
5. **Upscaling / FSR 1.0** — not implemented (`cUpscaleMipBias` stays 0). Find the upscale pass, the
   constants (`cUpscaleMipBias`, sharpness, render-scale), and the enum values.
6. **Feedback** — `FeedbackQualityLevel` (`0x1450ffab8`): what does it control?
7. **Texture / Lighting / Water / Object / Terrain / Shader** — for each tier index, which fields or
   constants change (beyond the nine already proven)? The goal is to say exactly what the viewer
   must read to model the row, or to report `NOT FOUND` if the tier only changes data quality
   (e.g. texture mip bias) with no constant.
8. **GraphicAdapter** — `GetGraphicAdapter`/`SetGraphicAdapter` exist, so the adapter is switchable at
   run time in the engine; the viewer reads `engine.ini RenderEngine.Adapter` once. Confirm the
   setter's effect (recreate device?) or report it as not modelled.

## 3. Rules

- Every answer is an address plus the instruction/C line that proves it; `INFERRED` is marked.
- A row whose effect cannot be found is reported `NOT FOUND` with the scan described, never filled
  with a plausible constant.
- The viewer's render side is Claude's; this document supplies the evidence, not the code.
