# ANNO 117 — engine settings and quality appliers (Anno117.exe + the 117 archive)

> **Address provenance (2026-11-30 correction).** The shipped Anno117.exe is **packed**: its on-disk
> section table maps data at addresses that differ from the image Binary Ninja analyzes (view_1). Code
> instruction addresses from the raw scan resolved to real BN functions, but *data* addresses did not, so
> every string/global address in this note is now taken from **BN**, and UTF-16 strings (which BN does not
> index) are marked as such instead of carrying a byte-scan address. `tools/annore/bn_string_addr.py`
> (new) prints exact BN string addresses.


Game: **Anno 117 - Pax Romana**. Anno 117 only. Labels: **PROVEN**, **INFERRED**, **UNKNOWN**.

## 1. The settings documents — PROVEN, and a different schema from 1800

117 ships both ladders under the `data/base/` content root (the 117 layout:

```
4,386 B  data/base/config/engine/enginesettings/default.xml
4,393 B  data/base/config/engine/enginesettings/extended.xml
```

The structure is **not** Anno 1800's (evidence: the shipped file, read 2026-11-30):

```
<EngineSettings><ViewDistance>
  <LODAreas>        <LOD0>0.250000</LOD0> <LOD1>0.057000</LOD1> <LOD2>0.015000</LOD2> <LOD3>0.004500</LOD3> <LOD4>0.000000</LOD4> </LODAreas>
  <LODMinDistances> <LOD0>0.000000</LOD0> <LOD1>5.000000</LOD1> <LOD2>10.000000</LOD2> <LOD3>15.000000</LOD3> <LOD4>20.000000</LOD4> </LODMinDistances>
  <QualityLevel0>
    <ViewDistance>450</ViewDistance> <ObjectViewDistance>375</ObjectViewDistance>
    <ClusterStartDistance>180</ClusterStartDistance> <ClusterViewDistance>400</ClusterViewDistance>
    <TerrainCacheSizeFactor>1.05</TerrainCacheSizeFactor> <DClusterCacheSizeFactor>1.2</DClusterCacheSizeFactor>
    <MinimumObjectSizeInPixels>16</MinimumObjectSizeInPixels>
    <FadeDistanceMultiplier>120</FadeDistanceMultiplier>
    <LODBias>0.180000</LODBias>
    <LODDistances> <LOD0>0</LOD0> <LOD1>0</LOD1> <LOD2>40</LOD2> … </LODDistances>
  </QualityLevel0>
  … QualityLevel1..4
```

117-only fields (all PROVEN present in the file, absent from the 1800 default.xml):

- **`LODAreas`** — LOD screen-area fractions `0.25 / 0.057 / 0.015 / 0.0045 / 0`, global (not per tier);
- **`LODMinDistances`** — `0 / 5 / 10 / 15 / 20` world metres, global;
- **`FadeDistanceMultiplier`** — 117's name for the per-tier prop fade multiplier (1800's key is
  `PropFadeDistanceMultiplier`);
- **`LODBias`** — per tier (`0.18` at level 0).

The per-tier keys that 117 shares with 1800 (`ViewDistance`, `ObjectViewDistance`,
`ClusterStartDistance`, `ClusterViewDistance`, `TerrainCacheSizeFactor`, `DClusterCacheSizeFactor`,
`MinimumObjectSizeInPixels`, `LODDistances`) carry **different values** (e.g. min object size 16/15/14/
13/12 px, 1800's file starts at 12).

## 2. The settings object in Anno117.exe — PROVEN anchors, layout UNKNOWN

| item | evidence |
|---|---|
| `CEngineSettings` class name (ASCII, **BN `0x1451e3a70`**) | one code ref: insn `0x1422a6c6c` in `sub_1422a6c60` (`0x1422a6c60..0x1422a6cc8`), a **destructor**: it stores `.?AVBBHA::`vftable'` into `*arg1` and frees the pointers at `arg1[6]`/`arg1[7]` (i.e. object fields at +0x30/+0x38) — PROVEN |
| `TextureQuality` (ASCII; the byte-scan `0x1456a3938` is withdrawn, BN does not index this string) | two code refs: insn `0x142beb7ea` in `sub_142bead30`, insn `0x1439e4434` in `sub_1439e3b80` — the quality option accessor lives there; which one maps the option to a level is UNKNOWN |
| JSON field schema in the image | ASCII JSON read from the shipped file (content PROVEN; the byte-scan VA is withdrawn): `{"name":"TerrainQuality","type":"int","isOptional":true}, {"name":"TextureQuality","type":"int","isOptional":true}, {"name":"TimeInAutoPilot",…}, …` alphabetically ordered, with `"type":"int|string|long"` and `isOptional` — PROVEN text; **zero direct code references** (it is parsed/looked up by name at runtime) |

`TerrainQuality` and `TextureQuality` being `int` optional fields in that schema is the only evidence
found about their type; the actual level arithmetic (e.g. 2 − option as in 1800's applier) is **UNKNOWN**
for 117 — no applier function was identified.

## 3. Viewer status — PROVEN by the run log

`EngineQualitySettings` (viewer) parses the shared keys and prints the 117 ladder correctly for them.
From the 117 run (island `celtic_island_3rdparty_trader_01`, 2026-11-30):

```
quality  Low       view 450 obj 375 cluster 180/400  dcluster 1.2  terrain 1.05  minpx 16  fade×?  LOD 0/0/40/110/375
quality  Medium    view 500 obj 425 cluster 200/450  dcluster 1.3  terrain 1.15  minpx 15  fade×?  LOD 0/20/40/130/425
…
```

- **`fade×?`** — the viewer looks for `PropFadeDistanceMultiplier`; 117 names the field
  `FadeDistanceMultiplier`, so the per-tier prop fade multiplier is **not read** for 117 (status
  **MISSING** for that field).
- `LODBias`, `LODAreas`, `LODMinDistances` are not parsed at all (the viewer's `LOD bias -0.3` line is a
  viewer value, not the shipped `0.18`) — **MISSING**.
- The document path does resolve: the viewer printed the 117 tier values, so the profile's
  `config/engine/enginesettings/default.xml` is prefixed correctly for the 117 `data/base/` layout.

## 4. UNKNOWN (tried)

- `CEngineSettings` constructor and object layout (the destructor's +0x30/+0x38 pointers are the only
  field evidence);
- the quality appliers (1800's analogue `0x14f8dc270` writes the physical-wave map size; no 117
  counterpart was traced), and therefore which tier value feeds the 117 ocean simulation;
- `extended.xml`'s selector for 117 (1800's `ExtendedCameraDistance`/`ExtendedCameraDistanceEnabled`
  keys: neither found in the 117 settings documents);
- whether the JSON schema at `0x1456b4743` is the save/profile schema or the settings object's own
  serialization (both plausible; no code ref).

## 5. Next steps

1. Decompile `sub_142bead30` / `sub_1439e3b80` around the `TextureQuality` references and name the
   option → level mapping.
2. Find the `CEngineSettings` constructor by scanning refs to the vtable stored in the destructor
   (`sub_1422a6c60`'s `.?AVBBHA::\`vftable'`), then the applier methods from the vtable.
3. Teach the viewer's parser the 117 key names (`FadeDistanceMultiplier`, `LODBias`, `LODAreas`,
   `LODMinDistances`) — a code change for after this note is reviewed, not part of the note job.
