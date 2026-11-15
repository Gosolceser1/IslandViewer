# Hardcoded and predefined values — audit

Game: 1800        Topic: audit
Status: current
Last verified: 2026-11-07 (mtime)
Supersedes: -        Superseded by: -

> **Index only (2026-11-07).** The generated tables are [HARDCODE-AUDIT-TABLES.md](HARDCODE-AUDIT-TABLES.md) and [PREDEFINED-VALUES.md](PREDEFINED-VALUES.md); this file summarises them.

Investigation only. No code in `src/` was changed for this report.

Two machine passes over every `*.cs` under `src/`:

- `tools/PredefinedTrace` → `docs/anno1800/audit/PREDEFINED-VALUES.md`: every **named** value (`const`,
  `static readonly`, `name = literal`), classified as cited / code shape / unverified.
- `tools/HardcodeAudit` → `docs/anno1800/audit/HARDCODE-AUDIT-TABLES.md`: every **substitution** — `?? literal`,
  `cond ? x : literal`, literal clamp bounds, zero guards, `switch` case literals, literal lookup
  tables — ranked P0…P3.

## Totals

| | |
|---|---:|
| named values | 360 |
| named values cited to a shipped file or decompiled address | 181 |
| named values that are code shape (buffer, timeout, stride, state, format offset) | 176 |
| named values with no established origin on the data path | **3** |
| substitution findings | 644 |
| P0 (unverified substitution on the island/render path) | 33 |
| P1 (unverified elsewhere) | 183 |
| P2 (verified constant that can still clamp/substitute) | 360 |
| P3 (verified/shape, no substitution risk) | 68 |

The 33 P0 entries were read one by one. **24 of them are guard clauses** (`if (span <= 0f) return`,
`if (width <= 0 || height <= 0) return`, `if (id == 0) continue`) — they refuse to compute on invalid
input, they do not substitute a value. The remaining **9** are 7 real defaults (below) plus the
neutral time (`ambient.Time ?? 0.5f`) and height (`heightAt(x, z) ?? 0f`) fallbacks.

## Status after the render-path fix

The four ambient/post fields now print `RenderOmission  post/lighting: …` and `DeclareConstant`
the neutral (exposure 1, tone-map white 1, fog 0) when the field is absent. When the field is
present it is `DeclareGame` from the ambient document and used as-is. The three parse paths print
`NOT FOUND  … is not a number; using 0` before the neutral (`AmbientSettings.Parse`,
`WaterSettings.Parse`, `TerrainMaterialColors` material-number parse). Placement scale and
orientation still use the engine defaults `Floats.Scale ?? 1` and `Floats.Quaternion ?? -Direction`
yaw, and the absence is printed first: `NOT FOUND  placement transform: …`.

`EnvIrradiance` no longer returns `(0.30, 0.37, 0.40)`. It samples `<DiffuseCubePath0/1>`
(`functions_pbr_lighting.fxh:367-370`). A cube that does not resolve is a 1×1 zero face.
On `moderate_3rdparty06_01` the four ambient fields were present, so
`RenderOmission  post/lighting` was not printed. The shadow pass now displaces with
`AdaptPropToTerrainHeight` (`prop_simple_pbr.fx:285-289`). Terrain specular environment samples
`<SpecularCubePath0/1>` and the shipped BRDF LUT. What remains an omission is recorded in
`docs/anno1800/audit/ISSUES-AND-FIXES.md`.

## The seven substitutions and their current handling

All seven are now reported, so none can replace a shipped value silently:

- `<Exposure>`, `<ToneMappingWhite>`, `<FogColor>`, `<FogDensity>`: `Terrain.cs:1046-1065` collects
  the absent fields and `Terrain.cs:1137-1140` prints
  `RenderOmission  post/lighting: N ambient field(s) are not in the document (…)`; the neutral
  (1 / 1 / 0 / 0) is used only after that line.
- A malformed shipped number prints `NOT FOUND  … is not a number; using 0` in
  `AmbientSettings.Parse`, `WaterSettings.Parse` and the `TerrainMaterialColors` material-number
  parse, then uses 0.

The `??` forms remain in `Terrain.cs:1060-1065`; they are the neutral half of the printed omission,
not a silent default.

## Verified constants (not defects)

The audit confirms these are the game's own values, each with its source in the line or the comment
block above it:

- `Terrain/*` header fields, `.ctt` page layout, `.tmc` vertex unpack (`UNPACK_POSITION`,
  `UNPACK_TEXCOORD_V`), `PageRawZero 32768`, `RawUnitsPerWorldUnit 256`, `CoarseHeightSampler`
  `0.5 / 1÷256 / −12`, `TERRAIN_BAKED_TEX_SIZE 512`, `targetLuminance 0.18` (`eye_adaptation.fx:219`),
  `cloudIntensity 2.0` (`sky.fx:228`), the 5-bit splat packing (`terrain_baking.fx:885-891`).
- Container format constants (RDA header/entry/path sizes, FileDB tag ids) are format facts of the
  container, not game content; they are listed as P3.

## Code shape (not game data)

Buffer sizes (`1048576`, `131072`), timeouts (`500`, `30000`, `120000`), strides (`44`, `56`),
menu command ids (`1000…1100`), log limits, ASCII font range (`32…126`), enum states
(`Live/Requested/Released`), DXGI HRESULTs (`−2005270523`…), log/UI state (`_logVersion = -1`).

## Game separation

- **Anno 1800** — implemented. One `GameProfile` (`GameProfiles.Anno1800`) supplies the install
  evidence, FileDB schema set, island validation tags, archive regex, path table, engine constants,
  rd3d block maps, object shaders, post constants and water field names. Every island value in the
  render path is read from the documents listed in the P0 table above; the two values that are not
  are sea level (`0`, INFERRED) and the `cNormalScale` equivalence (INFERRED), both already printed
  as `RenderOmission`/declared in `RenderProvenance`.
- **Anno 117** — **not implemented**. `GameId` has a single member. No 117 install is present, so its
  FileDB schema, island container, `rd3d` header, page naming and material-set layout are unknown.
  Nothing in the codebase assumes 117 shares 1800's rules, because nothing handles 117 at all; the
  adapter boundary (`GameProfile` + `GameInstall.TryDetect` + `IGameDataSource`) is the only shared
  surface.
- **Cross-game assumptions** — the shared engine (`IslandEditor.Viewer`, `Core/Data`) takes a
  `GameProfile` and a `GameIsland`; it never branches on `GameId`. The only 1800-specific strings
  outside the profile are document paths inside the profile itself.

## Verdict

The readers are not artificially restricted by application values: the geometry, height, material,
tint, prop and page data all come from the island's own documents, and the engine-side reader and the
terrain builder agree on every `rd3d` header value on each run (`reader cross-check`).

The seven **substitutions** are in the ambient/post and XML-parse paths. None of them can change
island geometry; they can change how the scene is lit and graded when a field is absent or
unparsable, and each now prints the omission or `NOT FOUND` before the neutral value is used.

Two values remain category 5 (assumption): sea level `0` and the `cNormalScale` equivalence. Both are
already reported at runtime.

Appendix: `docs/anno1800/audit/HARDCODE-AUDIT-TABLES.md` (all 644 findings by `file:line`),
`docs/anno1800/audit/PREDEFINED-VALUES.md` (all 360 named values).
