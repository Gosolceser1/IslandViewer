# The `.fxo` cache filename — proven from the shipped set

Game: 1800        Topic: engine
Status: current
Last verified: 2026-11-08 (mtime)
Supersedes: -        Superseded by: -

Status: **hash1 is constant**, **hash2 is the MD5 of the `.fx` bytes for 96.96% of the shipped
containers**, and **hash3 is `MD5(stem|variant|GlobalDefines|LocalDefines)`** — verified exactly on
**2,976 containers, 30 families at 96/96**. The rest need the caller-supplied `LocalDefines`, which
is not stored in the container; the uncached 3.04% is a measured, named set, not hand-waving.

Reproduce with the shipped files (the game must be installed):

```
dotnet run --project tools\annore\shipped\ShaderCacheProbe -- "<game>" fx.tsv fxo.tsv
python tools\annore\re\compare_shader_cache.py fx.tsv fxo.tsv docs\anno1800\engine

# hash3 rule (2,976 matches, 30 families 96/96)
dotnet run --project tools\annore\shipped\FxoDefs -- "<game>" fxo-defs.tsv
python tools\annore\re\hash3_rule.py fx.tsv fxo-defs.tsv --tsv hash3.tsv

# failing candidates on one family, for the record
dotnet run --project tools\annore\shipped\FxoDump -- "<game>" <hash2> family.tsv
python tools\annore\re\crack_hash3.py family.tsv [source-name]
```

## Filename shape

`data/shaders/cache/<hash1>_<hash2>_<hash3>.fxo`, three 32-hex (128-bit) values.

## hash1 — constant

`1322b0adf14ac311be950389d1a13dc9` in **all 56,832** shipped containers. It is a build/compiler
salt, not an effect id. Its input string is **not recovered**: it is not the MD5 of 22 candidate
version/name strings (`Anno1800`, `rd3d`, `shader`, `0_131`, `18.4.1412158.165273`, the build
timestamp, the cache paths, …) in UTF-8, UTF-8-BOM, UTF-16LE, UTF-16BE, UTF-16 or UTF-32 — 132
digests, no match. Treat it as a hardcoded salt.

## hash2 — MD5 of the effect source file

`hash2 = MD5(bytes of data/shaders/fx/<effect>.fx)`, taken over the **shipped bytes**, not
preprocessed text.

| effect | MD5 of the shipped `.fx` | matches the `.fxo` name |
|---|---|---|
| `water_ocean.fx` | `4578c4338e4d8a81d2437cd62a159839` | yes |
| `terrain_baking.fx` | `c157893f0d9d77dfcc568379919ef096` | yes |
| `water_reflection.fx` | `7b84ffb77acaa70fd852c156913a8f00` | yes |
| `ghost.fx` | `841c580b28ff881fc755537f46559adc` | yes |

### Whole-population check

| item | value |
|---|---:|
| shipped `.fx` sources | **89** |
| shipped `.fxo` containers | **56,832** |
| distinct `hash1` values | **1** |
| distinct `hash2` values | **98** |
| `hash2` equal to a shipped `.fx` MD5 | **80** |
| containers covered by those 80 | **55,104 (96.96%)** |
| `.fx` with no container | **9** |
| containers with no shipped `.fx` of that MD5 | **1,728 (3.04%)**, 18 families x 96 |

The 18 families are structurally distinct: each has exactly **96** containers, and **all 1,728
have zero DXBC blobs and zero entry points** (sizes 1,976–30,408 B). A compiled family (`copy`)
has DXBC in all 96 and is 35,008–36,152 B. So they are **bytecode-less effect descriptions**
(defines plus constant-buffer layout), not compiled shaders whose source is missing. A sample
carries `cShadowMap`, `cShadowStencil`, `cbShadow`, `cShadowPartition*`.

Their `hash2` still does not equal any shipped `.fx` MD5, under the raw bytes or the five
normalisations above. Whether they come from an unshipped source revision or a different build
input is **open**; the structural class is measured. They are the **1,728 unmapped** rows in the
hash3 verifier because the rule needs the source `stem`, and no shipped `.fx` supplies it — that is
a missing input, not a failure of the rule.

The 9 sources with no container: `eye_adaptation`, `local_update_mask_blur`, `misc_cubic2equi`,
`model_impostor`, `model_vertex_anim`, `model_video`, `phoenix_gui`, `prop_impostor`,
`prop_pebble`.

A normalization test over all 89 sources — raw bytes, comments stripped, runs of whitespace
collapsed, both, lowercase, CR removed — produced **none** of the 18 unknown hashes, so the
missing sources are not one of the 9 under a simple textual rewrite.

The largest family is `model_pbr.fx` with **19,488** containers (one per define permutation).

## hash3 — solved: `MD5(stem|variant|GlobalDefines|LocalDefines)`

```
hash3 = MD5( stem + "|" + variant + "|" + GlobalDefines + "|" + LocalDefines )
```

| field | source |
|---|---|
| `stem` | source file name without directory and extension (`copy` for `data/shaders/fx/copy.fx`), from `EffectFile+0x08` via the path object's `+0x68` |
| `variant` | `EffectFile+0xb8`, the 5th argument of `FindTechniqueSetByName` (`0x141e9b9b0`); empty in every verified row |
| `GlobalDefines` | `EffectFile+0x88` ← `*(CShaderManager+0x58)+8`, in the `.fxo` define-table order, `NAME=VALUE` joined by `;` |
| `LocalDefines` | `EffectFile+0xa0` ← parameter 4, same spelling |

Details that made the difference: a **name-only define is written `NAME=`** and participates, and
the text has **no trailing `;`** (it ends with `|` when `LocalDefines` is empty). The earlier
attempts failed because they omitted either the name-only entries or the empty fourth field.

Hash function: `rd3d` MD5 at `0x144416a40` (Init), `0x144416a90` (Update), `0x1444168e0` (Final),
transform `0x144416bd4`; digest to 32 lowercase hex at `0x140091d70`; driver `FUN_140091b10`;
producer `FUN_141e99c20`; cache-name builder `FUN_141e99d80` (format `%hs_%hs_%hs` at
`0x141e99ef3`). Of the nine MD5/SHA init sites, only `0x144416a63/0x144416a6a` is on this path.

**Verified against the shipped cache:**

| measure | value |
|---|---:|
| containers reproduced (`MD5(text) == hash3`) | **2,976** |
| families fully reproduced, 96/96 | **30** (`copy`, `street`, `sky`, all `posteffect_*`, `gui_*`, `water_reflection`, …) |
| `terrain_baking` | 96 of 288 |
| need `LocalDefines` (not in the container) | 52,128 |
| unmapped (18 unshipped families) | 1,728 |

The remaining 52,128 are not a failure of the rule: they use a non-empty **`LocalDefines`** vector
that the engine builds from material/renderer state at request time (per-shader names such as
`NORMAL_ENABLED`, `DYE_MASK_ENABLED`, `NUM_BONES_PER_VERTEX=0`). The container's local-name table
is not that vector; every subset/order tested for `cloth` failed.

## Where the engine builds the name

## Where the engine builds the name

- `FUN_141e9a040` (`0x141e9a040`, 974 instructions) composes `data/shaders/cache/<name>` from a
  0x60-byte field of the effect object, then appends the path to six other buffers at
  `+0xc0 … +0x160`.
- `FUN_141e97d00` (`0x141e97d00`, 78 instructions) is the **only** caller outside `.pdata`; it also
  registers a qword slot at `0x145207208`, so it is a **virtual method** of the effect
  compiler/manager. It sets up the include/glob strings around `0x14520b9c0`:
  `data/shaders/`, `data/shaders/cache/`, `data/shaders/include/`, `*.fxh`, `*.fx`,
  `preprocessed`, `binaries`, `sources`.
- The 96-character name is produced by whoever fills the effect object's `+0x60`, before
  `FUN_141e97d00` runs; that producer is **not yet located**.

## Consequence for the viewer

`FxoCatalog` (`src/IslandEditor.Formats/Effects/FxoCatalog.cs`) scans the shipped cache for
entry-point names. That is correct but O(56,832 files) on first use.

The hash3 rule now makes a direct lookup possible for the **empty-`LocalDefines`** families:
extract the effect's `.fx` → compute `stem` → take the global defines in table order →
`MD5(stem|""|globals|"")` → compose `hash1_md5_hash3.fxo` → read that one file. This covers 30
families and 2,976 containers. For the other families the engine hashes a `LocalDefines` vector that
is built from material/renderer state at request time and is **not** in the container, so the scan
remains the fallback there until that vector is derivable from the scene.

The game is installed again; the population above was measured from
`C:\Program Files (x86)\Steam\steamapps\common\Anno 1800\maindata` (exe SHA-256
`c323fd6b…da1e7`, identical to the analysed copy).
