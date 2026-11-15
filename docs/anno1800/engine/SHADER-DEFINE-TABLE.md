# Where the engine keeps the per-effect `#define` table

Game: 1800        Topic: engine
Status: current
Last verified: 2026-11-07 (mtime)
Supersedes: -        Superseded by: -

Question: 84 macros are used by shipped shader code and defined in none of the 156 shipped
`.fx`/`.fxh` files (`NUM_BONES_PER_VERTEX`, `CONSTANTS_PER_FOG_INSTANCE`, `SNOW_CELL_SIZE`, …).
Where does the engine store them, with values?

**Answer — all three layers found and verified:**

1. **The table is code in `Anno1800.exe`**: one function per effect, calling typed *add-define*
   helpers with a literal name and a value that is an immediate or a computed expression, then
   registering the effect with its source path. Six such functions were decompiled; their tables
   are quoted below with values and with the address of every literal.
2. **The same table is serialised into every shipped `.fxo`** under
   `EffectFile/GlobalDefines/*` as `Name` + `Value` text attributes — the per-variant, already
   resolved copy.
3. **The compiled blobs are shipped**: 56,832 `.fxo` entries, 9,202,344,272 B (8.57 GiB), in
   `maindata\data1.rda`. That is the alternative route: take the engine's compiled shaders instead
   of recompiling.

Every address below was read out of the binary (`xref` / `hex` / `decomp`), not computed by hand.
Inferences are labelled.

---

## 1. What was searched

| # | target | method | result |
|---|---|---|---|
| 1 | `%TEMP%\opencode\annore\filedb_leaves.tsv` (118,742,221 B, 1,048,916 lines) | full line scan | complete path index; no define table (§6) |
| 2 | extracted dumps under `%TEMP%\opencode` (`anno-shaders`, `shaders-src`, `shaders`, `fxo`, `fxoscan`, `engine`, `dump`, …) | `Select-String` for `NUM_BONES_PER_VERTEX`, `CONSTANTS_PER_FOG_INSTANCE`, `SNOW_CELL_SIZE` | only the shader sources and the compile report; no table (§6) |
| 3 | `…\Anno 1800\Bin\Win64\Anno1800.exe`, 430,808,600 B | chunked byte scan (64 MB chunks, 256 B overlap, Latin-1 `IndexOf`, Ordinal) for 146 symbol names, ASCII **and** UTF-16LE | 101 of 146 present as ASCII literals, all inside one 0x24,120-byte band; **0** UTF-16LE hits |
| 4 | live index | `RdaConsole find <game> "data/shaders/cache/*.fxo"` | 56,832 entries, 9,202,344,272 B |
| 5 | Ghidra `ghproj_anim` (PyGhidra) | `xref` on each literal, `decomp` of the owning function | the six emitter functions of §3 |
| 6 | 98 extracted `.fxo` (one per effect family) | byte scan for the 146 names, then `ShaderAudit --file --dump` | `GlobalDefines` holds name+value (§4.2) |

PE layout used for address conversion (parsed from the header, 18 sections):

```
.text   va 0x00001000  rawptr 0x00000600  rawsize 0x04ec8000
.xtext  va 0x04ec9000  rawptr 0x04ec8600  rawsize 0x00f8b400
.rdata  va 0x05e55000  rawptr 0x05e53a00  rawsize 0x0043f600
=> file offset + 0xA00 + 0x140000000 = VA
```

Every literal quoted here (file `0x51e…`–`0x520…`) is inside **`.xtext`**, not `.rdata`. `.xtext`
holds both code and literals in this build; the section name alone proves nothing.

---

## 2. The literal pool: define names grouped per effect

All 101 macro names sit in one band, file `0x51ea190`–`0x520e2b0` (VA `0x1451eab90`–`0x14520e2b0`),
together with **46 UTF-16LE `data/shaders/fx/<effect>.fx` literals** (file `0x51eaa20`–`0x520e080`).
The `environment.fx` group, read with `ghidra.ps1 hex`:

```
1451fd760  44 45 42 52 49 53 5f 43 45 4c 4c 5f 53 49 5a 45  DEBRIS_CELL_SIZE
1451fd778  52 41 49 4e 5f 43 45 4c 4c 5f 45 58 54 45 4e 44  RAIN_CELL_EXTENDS
1451fd790  52 41 49 4e 5f 43 45 4c 4c 5f 53 49 5a 45 00 00  RAIN_CELL_SIZE..
1451fd7a0  53 4e 4f 57 5f 43 45 4c 4c 5f 45 58 54 45 4e 44  SNOW_CELL_EXTEND
1451fd7b8  43 4f 4e 53 54 41 4e 54 53 5f 50 45 52 5f 46 4f  CONSTANTS_PER_FO
1451fd7d8  4e 55 4d 5f 53 43 41 54 54 45 52 49 4e 47 5f 56  NUM_SCATTERING_V
1451fd7f8  4e 55 4d 5f 46 4f 47 5f 43 4f 4e 53 54 41 4e 54  NUM_FOG_CONSTANT
1451fd810  44 45 42 52 49 53 5f 43 45 4c 4c 5f 45 58 54 45  DEBRIS_CELL_EXTE
1451fd828  64 00 61 00 74 00 61 00 2f 00 73 00 68 00 61 00  d.a.t.a./.s.h.a.
1451fd868  44 4f 57 4e 53 41 4d 50 4c 45 5f 46 41 43 54 4f  DOWNSAMPLE_FACTO
```

Note the layout is **not** the source order and **not** one string per effect: `SNOW_CELL_SIZE`
itself is not in this block at all — its literal lives at `0x1451fdeb8`. Adjacency is therefore
never used as evidence; every name below was tied to its emitter by `xref` on the exact literal
address, and the resulting reference addresses ascend in exactly the order the decompiled function
adds the defines (a consistency check that holds for all five tables in §3).

**Negative, bounded:** no absolute 8-byte pointer and no 4-byte RVA to any of these literals exists
in the file. Searched the full 430,808,600 B for the exact byte patterns of `0x1451eab90`,
`0x1451fd760`, `0x1451fd828` and their 4-byte RVAs — 0 hits each. x64 code reaches them with
RIP-relative `lea`, so a pointer-table scan cannot find them; use `xref`.

Names **absent** from the exe (45 of 146) fall into classes: HLSL function names
(`SampleShadowMap`, `GetPointLighting`, `SampleGlobalIllumination`, `AdjustToTerrainHeight`,
`MatrixFromRowVectors`, …), cbuffer members (`cTrnIslandMatrix0`, `cScatteringSunColor`,
`cPropInstanceData`, `cShadowPartitionDivision`, …), the five `BRDF_FLAG_*` (they are `static uint`
at `include/functions_lighting_base.fxh:90-94`), and two names that exist nowhere at all
(`ESM_EXPONENT`, `cExponentialShadowMap` — §6).

---

## 3. The table is code: one function per effect

### 3.1 The shape

`FUN_141d8a4d0` (`environment.fx`), decompiled — every emitter has this shape:

```c
if (*(longlong *)(param_1 + 0x28) == 0) {                      // "not built yet"
  ...
  puStackX_10._0_4_ = 0x41200000;
  FUN_141e09f60(&uStack_308, 0, "SNOW_CELL_SIZE", &puStackX_10);          // float helper
  ...
  puStackX_10 = (undefined8 *)CONCAT44(..., 0x200);
  FUN_141e08cc0(&uStack_308, uStack_300, "NUM_FOG_CONSTANTS", &puStackX_10);  // int helper
  ...
  FUN_140051850(auStack_d8, L"data/shaders/fx/environment.fx");          // source path
  FUN_141e9b9b0(DAT_1462bc728, param_1 + 0x28, auStack_d8, &uStack_308,
                &DAT_14504cb43, 0, param_1 + 0x20, 0);                   // register effect
}
```

* `FUN_140051850(dst, L"…/x.fx")` — sets the effect's source path.
* `FUN_141e9b9b0(registry, slot, path, &defines, "", 0, out, 0)` — registers the effect. The 4th
  argument is the define vector; `misc_arrow.fx` is registered with **0** there, `misc.fx` with
  `&lStack_158` (§3.3).
* Four typed add-define helpers, each with its own vector-grow companion:

| helper | grow companion | payload | values seen |
|---|---|---|---|
| `FUN_141e09f60` | `FUN_141e09ea0` | float | `0x41200000` = 10.0, `0x3f800000` = 1.0 |
| `FUN_141e08cc0` | `FUN_141e08c10` | integer | `5`, `0x100`, `0x30`, `0x200` |
| `FUN_141e08f00` | `FUN_141e08e50` | integer | `2`, `3`, `4`, `7` |
| `FUN_141e09d10` | `FUN_141e09c60` | integer, value read from a rodata word | `0x400`, `0x100` |

Whether `FUN_141e08cc0` and `FUN_141e08f00` differ as signed/unsigned is **not established** — both
write an integer into the same 0x40-byte record.

### 3.2 `environment.fx` — `FUN_141d8a4d0` (body `0x141d8a4d0`–`0x141d8b909`)

Path literal `L"data/shaders/fx/environment.fx"` at `0x1451fd828`, referenced from `0x141d8a836`.

| define | literal VA | xref | value in code | value |
|---|---|---|---|---|
| `SNOW_CELL_SIZE` | `0x1451fdeb8` | `0x141d8a542` | `0x41200000` | **10.0** |
| `SNOW_CELL_EXTENDS` | `0x1451fd7a0` | `0x141d8a56e` | `0x41f00000` | **30.0** |
| `RAIN_CELL_SIZE` | `0x1451fd790` | `0x141d8a5b7` | `0x41000000` | **8.0** |
| `RAIN_CELL_EXTENDS` | `0x1451fd778` | `0x141d8a5fa` | `0x41f00000` | **30.0** |
| `DEBRIS_CELL_SIZE` | `0x1451fd760` | `0x141d8a643` | `0x40800000` | **4.0** |
| `DEBRIS_CELL_EXTENDS` | `0x1451fd810` | `0x141d8a68c` | `0x42700000` | **60.0** |
| `NUM_FOG_CONSTANTS` | `0x1451fd7f8` | `0x141d8a6cf` | `0x200` | **512** |
| `NUM_SCATTERING_VOLUME_CONSTANTS` | `0x1451fd7d8` | `0x141d8a712` | `0x400` | **1024** |
| `CONSTANTS_PER_FOG_INSTANCE` | `0x1451fd7b8` | `0x141d8a752` | `2` | **2** |
| `CONSTANTS_PER_SCATTERING_VOLUME` | `0x1451fd8a0` | `0x141d8a795` | `4` | **4** |
| `POLLUTION_MAP_RESOLUTION` | `0x1451fd880` | `0x141d8a7ce` | `DAT_1451fcfe0` = `0x3e800000` | **0.25** |
| `DOWNSAMPLE_FACTOR` | `0x1451fd868` | `0x141d8a811` | `4` | **4** |

(`0x1451fcfe0` = `00 00 80 3e`, i.e. 0.25f, read with `hex`.)

### 3.3 `misc.fx` — `FUN_141d90840`

This function registers **two** effects: `data/shaders/fx/misc_arrow.fx` with a **null** define
vector, and `data/shaders/fx/misc.fx` with the vector built just before it. So the granularity is one
function per effect *group*, not strictly per effect.

| define | literal VA | xref | value |
|---|---|---|---|
| `NUM_GRID_HIGHLIGHT_CONSTANTS` | `0x1451fe450` | `0x141d91256` | **5** |
| `NUM_WIRELINE_VERTEX_CONSTANTS` | `0x1451fe4f8` | `0x141d91282` | **256** (`0x100`) |
| `CONSTANTS_PER_BUILD_GRID` | `0x1451fe4d8` | `0x141d912c5` | **2** |
| `MAX_BUILD_GRID_CONSTANTS` | `0x1451fe4b8` | `0x141d91308` | **128** (`0x80`) |
| `CONSTANTS_PER_BUILD_GRID_STYLE` | `0x1451fe498` | `0x141d9134b` | **3** |
| `NUM_BUILD_GRID_STYLE_CONSTANTS` | `0x1451fe578` | `0x141d9138e` | **48** (`0x30`) |
| `TERRAIN_LINE_SUBDIVISION_LENGTH` | `0x1451fe558` | `0x141d913d7` | **1.0** (`0x3f800000`) |

`NUM_GRID_HIGHLIGHT_CONSTANTS` is also emitted by `shadow.fx` (§3.6) — the name is shared, the
values agree (5).

### 3.4 `light.fx` — `FUN_141d8d180` (path literal `L"data\\shaders\\fx\\light.fx"`)

| define | literal VA | xref | value |
|---|---|---|---|
| `NUM_LIGHT_CONSTANTS` | `0x1451fdb30` | `0x141d8d1b8` | **256** (`0x100`) |
| `CONSTANTS_PER_POINT_LIGHT` | `0x1451fdb10` | `0x141d8d1dc` | **3** |
| `CONSTANTS_PER_POINT_LIGHT_LENSFLARE` | `0x1451fdae8` | `0x141d8d215` | **3** |
| `CONSTANTS_PER_SPOT_LIGHT` | `0x1451fe300` | `0x141d8d24e` | **4** |
| `CONSTANTS_PER_QUAD_LIGHT` | `0x1451fe2e0` | `0x141d8d287` | **3** |
| `CONSTANTS_PER_PROJECTOR_LIGHT` | `0x1451fe2c0` | `0x141d8d2c0` | **7** |

### 3.5 `borderline.fx` — `FUN_141d84940`

| define | literal VA | xref | value |
|---|---|---|---|
| `MAX_INTERSECTING_CIRCLES` | `0x1451fd740` | `0x141d84989` | **24** (`0x18`) |
| `NUM_INTERSECTION_AREA_CONSTANTS` | `0x1451fd720` | `0x141d849ac` | **24** (`0x18`) |
| `CONSTANTS_PER_INTERSECTION_AREA` | `0x1451fdc00` | `0x141d849e5` | **2** |

### 3.6 `shadow.fx` — `FUN_141da1ba0`

| define | literal VA | xref | value source | value |
|---|---|---|---|---|
| `NUM_GRID_HIGHLIGHT_CONSTANTS` | `0x1451fe450` | `0x141da1bd4` | `5` | **5** |
| `Z_REDUCTION_THREADGROUP_DIM` | `0x1451ffc18` | `0x141da1bf3` | `DAT_1451fd490` = `0x10` | **16** |
| `Z_REDUCTION_THREADGROUP_SIZE` | `0x1451ffbf8` | `0x141da1c27` | `DAT_1451fd488` = `0x100` | **256** |
| `Z_REDUCTION_TILE_SIZE` | `0x1451ffbe0` | `0x141da1c5b` | `DAT_1451fd48c` = `0x80` | **128** |
| `SHADOW_MAP_CASCADE_COUNT` | `0x1451ffbc0` | `0x141da1c93` | `4` | **4** |
| `SDSM_LIGHTSPACE_ARRAY_SIZE` | `0x1451ffca0` | `0x141da1cc7` | `DAT_1451fd484` = `0x400` | **1024** |

`0x1451fd480`…`0x1451fd490` = `00 08 00 00 | 00 04 00 00 | 00 01 00 00 | 80 00 00 00 | 10 00 00 00`.

### 3.7 `NUM_BONES_PER_VERTEX` — `FUN_141ca86b0`

Not per effect but per **mesh/skinning state**, which is why the name is absent from the per-effect
groups. Literal `0x1451eab90`; two xrefs: `0x141ca87b7` in `FUN_141ca86b0` and `0x141ca8b25` in
`FUN_141ca8a90` (the read-back side). Body:

```c
FUN_14004f460(&uStack_78, "NUM_BONES_PER_VERTEX", 0x14);   // name, length 20
bVar15 = 0x10;                                             // default 16
if (*(byte *)(param_1 + 0x68) < 0x10) {                    // influences per vertex
  bVar15 = *(byte *)(param_1 + 0x68);
}
FUN_140050d00(&uStack_58, &DAT_145050934, bVar15);         // format "%d" (bytes 25 64 00)
```

`NUM_BONES_PER_VERTEX = min(byte[obj+0x68], 16)`, printed with `"%d"`: a decimal integer **0..16**.
16 is the clamp, not a fixed value. `0x145050934` = `25 64 00 00 25 69 00 00` (`"%d\0%i\0"`).

---

## 4. Shipped `.fxo` — the resolved per-variant table, and the compiled blobs

### 4.1 Count and location

```
RdaConsole find "<game>" "data/shaders/cache/*.fxo"   -> 56,832 lines
sum of the size column                                -> 9,202,344,272 B (8.57 GiB)
RdaConsole info "<game>" data1.rda                    -> 57,000 entries, 9,204,721,249 B
```

`9,204,721,249 − 9,202,344,272 = 2,376,977 B`, which is the 156 `.fx`/`.fxh` sources
(2,284,401 B extracted) plus the twelve `data/shaders/binaries/*.fxb` (92,576 B). **Inference from that
arithmetic:** `maindata\data1.rda` holds the shader cache *and* the sources. The per-archive
attribution was not read out of the index directly. `data1.rda` is `plain` (uncompressed).

### 4.2 The table inside an `.fxo`

`ShaderAudit --file <fxo> --dump <dir>` on the family
`1322b0ad…_358e92648ebabe58f51b4ed41f25a575_….fxo` (63,008 B, `vsDecal`/`psDecal`):

```
defines    26
## defines
  AA_SAMPLES = 1
  DIRECTX11
  DISABLE_CLUSTERED_SHADING
  DISABLE_EYE_ADAPTATION = 1
  …
  NUM_BONES_PER_VERTEX = 0
  NORMAL_ENABLED
  HEIGHT_MAP_ENABLED

## tree
  EffectFile/GlobalDefines/None  [Name(10), Value(1)]
  EffectFile/GlobalDefines/None  [Name(25)]
```

That is the engine's own resolved table for that variant, as `Name` + `Value` text attributes under
`EffectFile/GlobalDefines/None` (and `EffectFile/LocalDefines/None`). It agrees with §3.7: a
non-skinned variant carries `NUM_BONES_PER_VERTEX = 0`.

A second, 4,472-byte effect (`…_0149259f…_….fxo`) carries 24 defines in the same form, including
`RD_FX_VERSION = 0_131`, `SHADER_LEAN = 1`, `ps_max = ps_5_0`.

### 4.3 Coverage of the problem names

One `.fxo` per effect family (98 families) was read and scanned:

| name | effect families carrying it |
|---|---|
| `NUM_BONES_PER_VERTEX` | 14 / 98 |
| `CONSTANTS_PER_BUILD_GRID` | 1 / 98 |
| `NUM_LIGHT_CONSTANTS` | 1 / 98 |
| `SNOW_CELL_SIZE` | 1 / 98 |
| `ESM_EXPONENT` | **0 / 98** |

### 4.4 Naming scheme of the cache

`<32 hex>_<32 hex>_<32 hex>.fxo`. Live index: **1** distinct first component
(`1322b0adf14ac311be950389d1a13dc9`), **98** distinct second components, one third per variant.

**Negative, bounded:** the `.fx` source path is **not** stored in the `.fxo`. Searched five files
plus all 98 for `data/shaders/fx/`, `shaders`, `.fx` in ASCII and UTF-16LE — 0 hits. (The `fxoscan`
premise in `%TEMP%\opencode\fxoscan\Program.cs` is therefore wrong.) A cache entry's effect is
identified only by its hash; the hash function was not recovered (MD5 of the path in six
spellings/encodings did not match the second component).

---

## 5. `.fxo` blobs = the alternative route

| fact | value |
|---|---|
| entries | 56,832 (live index); 0 unreadable (`docs\anno1800\reference\testings\AUDIT-SHADERS.md` §1–2) |
| bytes | 9,202,344,272 B stored; 6,089,211,620 B of DXBC bytecode |
| stage sets | 9, incl. `ds,hs,ps,vs` and `ds,gs,hs,ps,vs` |
| defines per effect | 22–42 (mode 30) |
| compiler | `fxc`, SM 5.0 DXBC (`// Generated by Microsoft (R) HLSL Shader Compiler 10.1`) |
| reader | `tools\ShaderAudit` (`--catalog`, `--dump`, `--file`) |

For any pass the viewer needs, the engine's own compiled bytecode exists. Recompiling the source is
optional — and the define table that blocks recompilation is *inside* those blobs.

---

## 6. Bounded negatives

* **No shipped data file holds the define table.** Full scan of the 1,048,916-line path index:
  605,409 `.fxo`, 90 `.fx`, 67 `.fxh`, 12 `.fxb`, and no `effectdef`/`shaderdef`/`technique`-named
  data file anywhere. The 3,791 `effect|technique|…` matches outside `data/shaders/` are
  particle/graphics assets (`.bfg`, `.rdp`, `.cfg`, `.ifo`, `.dds`) plus the 12 `.pfx` post-effect
  configs.
* **No macro is defined in the shipped sources.** `include/defines.fxh` exists (21,030 B) and defines
  only `PI`, `TWOPI`, `SPECULAR_EXPONENT_DEFAULT`, `SHADER_QUALITY`, `MAX_ANISOTROPY`,
  `BRDF_SHADOW_*`, `RPH_*`, `*_STENCIL_REF` — none of the 84.
* **No define table in the extracted dumps**: `Select-String` for the three sample names over
  `%TEMP%\opencode` returned only `shaders-src`, `annore\anim.log`, `annore\s2*.txt`,
  `shader-closure-report.json`, `shader-compile-results.diags.json` — sources and the compile
  report, never a table.
* **No pointer/RVA table for the names** in the exe (§2).
* **`ESM_EXPONENT` and `cExponentialShadowMap` exist nowhere**: 0 occurrences in 430,808,600 B of
  exe (ASCII and UTF-16LE), 0 in all 156 sources except their two use sites
  (`fx/environment.fx:1337` and `:1338`), 0 in 98 shipped `.fxo`. **Inference:** the
  `SampleExponentialShadowMap` path (`fx/environment.fx:1335-1341`) is never compiled by the engine;
  it needs no define — it needs to be excluded from a recompile.
* **The `filedb_leaves.tsv` index does not match the live install.** tsv: 605,409 cache entries,
  15 distinct first hashes, 299 distinct second hashes. Live `file.db`: 56,832 entries, 1 first,
  98 second. The tsv must come from a different `file.db` (older build or another install); its two
  leading columns (`22`/`1`, `8`/`None`) also do not correspond to the live layout. Do not use it as
  the current corpus.
* **The array shape of the effect registry was not established.** `FUN_141d8a4d0`'s address appears
  as a data pointer at `0x1451fd020` and `0x159b38034`; the surrounding region
  (`0x1451fcef0`–`0x1451fd140`) mixes function pointers (`0x141d8a4d0`, `0x141d8b9a0`, …), rodata
  pointers and a shared stub (`0x14004ee00`). Whether it is one array of records, and its stride, is
  **not proven** — no iteration site was located. "One function per effect group" is the proven
  part; "there is a registry table" is not.
* **Not every macro has been read out.** The tables in §3 cover six emitters. The remaining names in
  the exe pool have emitters that were not decompiled (e.g. `MAX_RIVER_FLOW_SPEED`,
  `UNDERWATER_*`, `PARTICLE_*`, `FFT_*`, `DCLUSTER_*`). Same recipe, not yet done.

---

## 7. Caveat on the "84 macros": part of the list is a harness artefact

`%TEMP%\opencode\shader-compile-results.diags.json` has **146** distinct `undeclared` symbols, not
84, and several are declared in shipped headers — the failure is in the pass's include closure, not
in the define table:

| symbol | declared at |
|---|---|
| `cTrnIslandMatrix0` | `include/constants_terrain.fxh:34` |
| `cTrnHeightPageUVFactor` | `include/constants_terrain.fxh:37` |
| `cScatteringSunColor` | `include/constants_scattering.fxh:26` |
| `cPropInstanceData` | `include/constants_prop.fxh:20` (also `constants_impostor.fxh:13`) |
| `cShadowPartitionDivision` | `include/constants_shadow.fxh:27` |
| `cWindRippleSpeed` | `include/functions_environment.fxh:31` |
| `cVoxelTex` | `include/constants_model.fxh:69` |
| `cHeightMap` | `include/model_materials.fxh:17` |
| `BRDF_FLAG_DISABLE_AO` / `_SHADOW` / `_GI` / `_CLUSTERED_SHADING` / `_UNDISCOVERED` | `include/functions_lighting_base.fxh:90-94` (`static uint`) |

The names that really are the engine's own are the 101 that exist as literals in the exe pool (§2).
That set — not the 146 — is what has to be supplied from outside the sources.

---

## 8. How to use this

**For a recompile** — take the values from §3 for the effects covered there; for the rest, `xref` a
name from the exe pool to find its emitter and `decomp` it, or read the effect's `.fxo`
(`ShaderAudit --file … --dump …` → `## defines`). Do not invent a value: several are computed
(`NUM_BONES_PER_VERTEX = min(count,16)`), and a `.fxo` only shows the value for one variant.

**For the viewer** — the `.fxo` route removes the need for the define table entirely: 56,832
compiled effects, all stage sets, 8.57 GiB, in `maindata\data1.rda`, decodable with
`tools\ShaderAudit`.

**Reproduce**

```powershell
# 1. names in the exe: 101/146 hits, all in file 0x51ea190..0x520e2b0 (ASCII; 0 UTF-16LE)
# 2. literal -> emitter
.\tools\annore\ghidra.ps1 xref 0x1451fd7b8        # CONSTANTS_PER_FOG_INSTANCE -> FUN_141d8a4d0
.\tools\annore\ghidra.ps1 decomp 141d8a4d0        # the whole environment.fx table
.\tools\annore\ghidra.ps1 hex 0x1451fd760 0x120   # the literal block itself
# 3. shipped blobs
RdaConsole find "<game>" "data/shaders/cache/*.fxo"
RdaConsole read "<game>" "data/shaders/cache/<hash>_<hash>_<hash>.fxo" out.fxo
ShaderAudit --file out.fxo --dump outdir
```
