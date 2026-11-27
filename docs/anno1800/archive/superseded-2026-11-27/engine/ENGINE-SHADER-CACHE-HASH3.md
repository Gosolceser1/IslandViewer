# ENGINE-SHADER-CACHE-HASH3 — the third field of the `.fxo` cache name

Game: 1800        Topic: engine
Status: current
Last verified: 2026-11-08 (mtime)
Supersedes: -        Superseded by: -

Status: **the rule is recovered from the engine and reproduced byte-exactly on 2,976 shipped
containers.** The rule has a `LocalDefines` term. Every container whose source is shipped and whose
`LocalDefines` vector is empty is reproduced, and that is the whole of 30 families (96/96 each) plus
96 of the 288 `terrain_baking` containers. The container does store the enabled local define *names*
per shader, but not the vector form the hash consumes; the exact local list for the remaining
containers is not recovered (tested and reported below, not guessed).

Evidence file: `docs/anno1800/engine/engine-shader-hash3.tsv` (2,976 per-container rows with the
exact hashed text + one summary row for every family the rule cannot reproduce from the container).

## The rule

```
hash3 = MD5( stem + "|" + variant + "|" + GlobalDefines + "|" + LocalDefines )
```

| term | value | where it comes from |
|---|---|---|
| `stem` | effect source file name without directory and extension, e.g. `copy` for `data/shaders/fx/copy.fx` | `EffectFile+0x08` (path); the code takes the path object's `+0x68` member (`FUN_140088a30(..., 0)`), and the shipped data confirms that member is the file stem |
| `variant` | optional variant string, **empty** in every container this rule reproduces | 5th argument of `FindTechniqueSetByName` → `EffectFile+0xb8` |
| `GlobalDefines` | every engine define, `NAME=VALUE`, joined with `;` — a define without a value is written `NAME=` | `EffectFile+0x88` ← `*(CShaderManager+0x58)+8` |
| `LocalDefines` | caller-supplied local defines, same spelling, joined with `;` | `EffectFile+0xa0` ← parameter 4 of `FindTechniqueSetByName` |

There is **no trailing `;`**, and the text always contains three `|` separators: one after the stem,
one after the variant, one after the global list. When `LocalDefines` is empty the text therefore
ends with `|`.

Example (first `copy` container, `hash3 = 06ab586bc665bf862990bd0926853f2b`):

```
copy||AA_SAMPLES=8;DIRECTX11=;DISABLE_EYE_ADAPTATION=1;DS_VERSION=50;DX_VERSION=110;FX_VERSION=50;GS_VERSION=50;HDR_ENABLED=;HS_VERSION=50;MSAA_ENABLED=1;PREZ_NORMAL_RT_ENABLED=;PS_VERSION=50;RD_FX_VERSION=0_131;SHADER_AA_SAMPLES=4;SHADER_LEAN=1;SHADER_QUALITY=2;USE_COMPLEX_LIGHTING=;VS_VERSION=50;ds_max=ds_5_0;gs_max=gs_5_0;hs_max=hs_5_0;ps_max=ps_5_0;vs_max=vs_5_0|
```

The single most important detail that earlier attempts missed: **the define table contains
name-only defines** (`DIRECTX11`, `HDR_ENABLED`, `USE_COMPLEX_LIGHTING`, `DISABLE_GLOBAL_ILLUMINATION`,
…). The engine writes each as `NAME=` and it participates in the hash. The previous dumps skipped
them because the `.fxo` tag pair has no `0x8002` value record for them.

## Call chain (addresses and instruction evidence)

```
FUN_141e9c410 / FUN_141e9ca70      load / build one effect
  └─ FUN_141e99d80  0x141e99d80    builds "<hash1>_<hash2>_<hash3>"
       ├─ 0x141e99e77  CALL FUN_141e99a50   hash2 (source registry lookup, name+extension)
       ├─ 0x141e99eaf  CALL FUN_141e99c20   hash3
       └─ 0x141e99ef3  LEA RDX,[0x14520b850]  "%hs_%hs_%hs"   (UTF-16)
          0x141e99efa  CALL FUN_140052fe0    format
```

`FUN_141e99d80` also reads the `std::string` at `*(manager+0x48)+0x50` — hash1 — and the caller
`FUN_141e9c410` appends `.fxo` with `%ls%ls%ls` (`0x14520b970`, `0x14520b868`).

```
FUN_141e99c20  0x141e99c20        hash3 producer (returned as a hex string)
  0x141e99c68  LEA R9,[RDX+0xa0]      arg4 = EffectFile+0xa0  (LocalDefines)
  0x141e99c6f  LEA R8,[RDX+0x88]      arg3 = EffectFile+0x88  (GlobalDefines)
  0x141e99c7d  LEA RCX,[RAX+0x8]      arg1 = EffectFile+0x08  (name/path)
  0x141e99c8b  CALL FUN_141db4be0     compose the text
  0x141e99c9a  CALL FUN_140091b10     MD5(text) -> 32 hex chars
```

```
FUN_141db4be0  0x141db4be0        composes the hashed text (std::string append)
  0x141db4c16  CALL FUN_1400883d0     build path object from EffectFile+0x08
  0x141db4c28  CALL FUN_140088a30     take the path's file-name member (+0x68, flag 0) — the stem
  0x141db4caf  CALL [0x144ec9408]     CP_UTF8 conversion, size query (8 args, INFERRED WideCharToMultiByte)
  0x141db4d5c  CALL [0x144ec9408]     CP_UTF8 conversion into the narrow buffer
  0x141db4d7c  CALL FUN_14004f460     append the UTF-8 stem
  0x141db4dd8  LEA RDX,[0x1450ca1f8]  "|"
  0x141db4de2  CALL FUN_14004f460     append "|"
  0x141db4dfc  CALL FUN_14004f460     append effect+0xb8 (variant)
  0x141db4e07  LEA RDX,[0x1450ca1f8]  "|"
  0x141db4e11  CALL FUN_14004f460     append "|"
  0x141db4e4b  LEA RDX,[0x1451eb9d0]  ";"  (between global defines)
  0x141db4e7d  LEA RDX,[0x14506c774]  "="  (between name and value)
  0x141db4ed0  LEA RDX,[0x1450ca1f8]  "|"  (before local defines)
  0x141db4f0d  LEA RDX,[0x1451eb9d0]  ";"
  0x141db4f3f  LEA RDX,[0x14506c774]  "="
```

`FUN_140091b10` is the hash wrapper: it builds an MD5 object (`vtable 0x145050ad8`, size `0x70`),
takes the string size at `+0x10` (`0x140091b46 MOV R12D,[RDX+0x10]`), and calls Init/Update/Final:

```
  0x140091bf5  CALL 0x144416a40   MD5_Init
  0x140091c08  CALL 0x144416a90   MD5_Update(obj, data, size)
  0x140091c35  CALL 0x1444168e0   MD5_Final -> 16 bytes
  0x140091c89  CALL 0x140091d70   digest -> 32 lowercase hex chars
```

## The hash implementation (MD5)

| role | address | instruction evidence |
|---|---|---|
| `MD5_Init` | `0x144416a40` (leaf, no `.pdata`) | `0x144416a61 MOV dword [RCX],0x67452301`; `a67 +4 0xefcdab89`; `a6e +8 0x98badcfe`; `a75 +0xc 0x10325476`; zeroes `+0x10..+0x50`, `+0x58 = 0` |
| `MD5_Update` | `0x144416a90` | 64-bit bit counter at `+0x10`/`+0x14` (`144416abc MOV EAX,[RCX+0x10]`, `144416ac2 LEA EDX,[RAX+R8*8]`), 64-byte blocks, tail copy into `+0x18` |
| `MD5_Final` | `0x1444168e0` | `144416902 MOV byte [RBX+RDI],0x80`, pad to `0x38`, then the 8-byte length, transform `0x144416bb0/0x144416bd4` |
| MD5 transform | `0x144416bd4`..`0x144417627` | MD5 K table: `0x144416c68 ADD EAX,0xd76aa478` (K[0]); the 4-round body follows |
| hex encode | `0x140091d70` | `0x140091dcc..0x140091e02`: nibble `+0x30` for 0–9, `+0x57` for 10–15 → lowercase `a`–`f` |

This is a plain RFC 1321 MD5. Python's `hashlib.md5` reproduces every verified value.

## The producer of the two define vectors

`rd3d::CShaderManager::FindTechniqueSetByName` `0x141e9b9b0` builds the `EffectFile` object that
`FUN_141e99c20` later hashes:

```
0x141e9ba22  CALL FUN_141e9b890      path normaliser (result: normalised source path)
0x141e9bc64  LEA RCX,[RBX+0x8]       EffectFile+0x08 = name/path
0x141e9bc11  MOV RDX,[RSI+0x58]      CShaderManager+0x58
0x141e9bc23  MOV R8,[RDX+0x8]        -> GlobalDefines vector
0x141e9bc4c  CALL FUN_141f2a370      copy of parameter 4 -> LocalDefines vector
0x141e9bc8b  LEA RCX,[RBX+0x88]      EffectFile+0x88 = GlobalDefines
0x141e9bcab  LEA RCX,[RBX+0xa0]      EffectFile+0xa0 = LocalDefines
0x141e9bcf0  CALL FUN_14004f350      EffectFile+0xb8 = parameter 5 (variant string)
```

The field names are the engine's own: the EffectFile serializer `FUN_141cdd660` reads/writes
`"GlobalDefines"` into `+0x88` (`0x141cf2590` call with the string at `0x1451ec398`) and
`"LocalDefines"` into `+0xa0` (string at `0x1451ec388`).

The name reduction is the path object built by `FUN_1400883d0`. `FUN_140088a30(..., 0)` copies the
`+0x68` member; with flag 1 (used for the hash2 lookup) it combines `+0x68` and `+0x88` (INFERRED:
file name and extension). The shipped data settles the meaning: the hash2 lookup key behaves as
`<stem>.fx` while hash3 starts with `<stem>` for every reproduced row.

## Reproduction

Inputs come from the installed game only (`maindata`), never from a list in this document:

```
dotnet run --project tools\annore\shipped\ShaderCacheProbe -- "<game>" fx.tsv fxo.tsv
FxoDefs "<game>" fxo-defs.tsv        # dumps every define record, including name-only `NAME=`
python tools\annore\re\hash3_rule.py fx.tsv fxo-defs.tsv --tsv engine-shader-hash3.tsv
```

Observed on the installed Anno 1800 (`exe SHA-256 c323fd6b…`):

| measure | value |
|---|---:|
| `.fxo` containers read | 56,832 |
| containers reproduced exactly (`MD5(text) == hash3`) | **2,976** |
| families reproduced on every row (96/96) | **30** |
| `terrain_baking` rows reproduced | 96 of 288 |
| containers whose `LocalDefines` is non-empty (the vector the hash consumes is not recovered) | 52,128 |
| containers whose source `.fx` is not shipped (18 families) | 1,728 |

Families reproduced 96/96: `copy`, `debug_overdraw`, `debug_post`, `decal_generate_detail`,
`generate_mips`, `gui_font`, `gui_icon`, `misc_arrow`, `posteffect_aa_bloom`, `posteffect_blur`,
`posteffect_cas`, `posteffect_colorgrade`, `posteffect_colorize`, `posteffect_debugview`,
`posteffect_fisheye`, `posteffect_godrays`, `posteffect_lensflare`, `posteffect_mirage`,
`posteffect_motionblur`, `posteffect_overdraw`, `posteffect_radialblur`, `posteffect_snowdrift`,
`posteffect_ssr`, `posteffect_vignette`, `posteffect_worldend`, `probe_gi`, `sky`, `street`,
`water_inland_water`, `water_reflection`.

`terrain_baking` is the decisive control for the `LocalDefines` term: 96 of its 288 containers match
with an empty local list. The other 192 have the same family name and the same global-define
spelling as the rows that match, so the only remaining variable is an input that is not part of the
hashed text shown here — the local list. If the name or the global order were wrong, zero rows would
match.

The 18 bytecode-less families (hash2 not equal to any shipped `.fx`) were also tested against all
89 shipped stems: **0 hits**, so their effect names are not a shipped file stem.

## The nine MD5/SHA-1 init sites from the byte search

| pair | owning code | kind |
|---|---|---|
| `0x14403ae8f/0x14403ae96` | `FUN_14403ac40` (constructor, hash object at `+0xd0`) | MD5 (4 IV words) |
| `0x144044d39/0x144044d40` | `FUN_144044ca0` (constructor, hash object at `+0xc8`) | MD5 |
| `0x1440457f9/0x144045800` | leaf `0x144045f0` (`[RCX+0xc8]`) | MD5 |
| `0x144416a63/0x144416a6a` | **`MD5_Init 0x144416a40`** | **MD5 — the shader-cache hash3** |
| `0x14487a2ab/0x14487a2b3` | `FUN_14487a210` | SHA-1 (5th IV `0xc3d2e1f0`) |
| `0x14487a38b/0x14487a393` | `FUN_14487a210` | SHA-1 |
| `0x14487a4e3/0x14487a4eb` | `FUN_14487a210` | SHA-1 |
| `0x1448bae92/0x1448bae9e` | `FUN_1448bad20` (fragment `0x1448bad43`) | SHA-1 |
| `0x144af4493/0x144af449a` | `FUN_144af42e0` | SHA-1 |

Only the `0x144416a40` group is on the shader-cache path; the other MD5 inits belong to unrelated
constructors, and the four `0xc3d2e1f0` sites are SHA-1, not MD5.

## Limits and open items

> **Updated 2026-11-08.** Item 1 below and the "2,976 containers" total are the state *before* the
> section "LocalDefines — the fourth hash component". That section supersedes them: **8,736 containers
> / 58 families** now reproduce, and **46,368** source-mapped containers are still unmatched. The text
> below is kept unchanged as the earlier record, not as the current count.

1. **`LocalDefines` is not stored in the form the hash uses.** The serializer writes
   `GlobalDefines` and `LocalDefines` as separate fields. The shipped container's *global* table at
   the start of the file is exactly the global vector (every reproduced row hashes it in that
   order). A material effect additionally carries a **second, per-shader define table** later in the
   file that names the enabled material defines (measured on `cloth`: `NORMAL_ENABLED`,
   `DYE_MASK_ENABLED`, `LOGO_ATLAS_ENABLED`, `RIPPLES_ENABLED`, always with `NUM_BONES_PER_VERTEX=0`;
   864 of the 1,056 `cloth` containers have at least one such name). Using that table as
   `LocalDefines` — all subsets, values `""`/`0`/`1`, source and sorted order — did **not**
   reproduce the `cloth` hash3. The exact content, value spelling and order of the local vector
   therefore remain open. Reproducing the 52,128 containers that need it requires the material /
   renderer state at request time; nothing here guesses it.
2. **The variant string (`EffectFile+0xb8`)** is empty in all 2,976 verified containers; what a
   non-empty value means and when it is used was not established.
3. **The 18 bytecode-less families** have no shipped source, so neither the stem nor the local list
   is known; they are reported as unmapped, not as failures of the rule.
4. **The `+0x60` name producer of the compiler job object** (`FUN_141e9a040` / `FUN_141e97d00`) was
   not located. It is not needed for hash3: hash3 reads the `EffectFile` object's `+0x08`, whose
   producer is `FUN_141e9b890` inside `FindTechniqueSetByName`. The `+0x60` object is a different
   (compiler-job) object.
5. **hash1** (`1322b0adf14ac311be950389d1a13dc9`, constant in all containers) is read from the
   `std::string` at `*(manager+0x48)+0x50`; its input string was not recovered and is not needed to
   reproduce hash3.

## Status of the claims

- *Verified*: the text construction and separators (`FUN_141db4be0` instructions), the MD5
  implementation and its use (`FUN_140091b10` → `0x144416a40/a90/8e0/bd4`), the field roles
  (`GlobalDefines`/`LocalDefines` from the serializer), the reproduction on 2,976 containers.
- *Verified by data, not by a producer trace*: the stem form of the first component. The code shows
  the hash uses the path object's `+0x68` member; the shipped data confirms it equals the `.fx`
  file stem for every reproduced row.
- *Open*: the `LocalDefines` values, the variant string, the 18 unshipped families, the `+0x60`
  compiler-job producer, hash1's input.

## LocalDefines — the fourth hash component

Status: **two producers are identified at instruction level and 1,152 terrain-cluster containers are
reproduced from the engine rules (plus 96 `terrain_compress` via its serialized table); 8,736
containers in total are reproduced when the serialized LocalDefines table is used, and 58 of the 89
source-mapped families are complete.** This refines
the earlier "LocalDefines is not stored" limit: for the terrain families the container stores the
vector exactly, for `cloth` it does not.

### Where the vector sits

`LocalDefines` is `EffectFile+0xa0`, the 4th argument of
`rd3d::CShaderManager::FindTechniqueSetByName` `0x141e9b9b0`:

```
0x141e9bc4c  CALL FUN_141f2a370      copy of parameter 4 into the local vector
0x141e9bcab  LEA RCX,[RBX+0xa0]      EffectFile+0xa0
0x141e9bcc6  CALL FUN_141cfe320      store the vector
```

The text builder appends each pair as `NAME=VALUE` (or `NAME=` when the engine stores an empty
value), `;` between pairs and `=` between name and value — the same append calls as the global
list: `0x141db4f0d` (`;` `0x1451eb9d0`), `0x141db4f3f` (`=` `0x14506c774`). The local list is the
fourth component, after the third `|` (`0x141db4ed0`).

### Producer 1 — the terrain technique sets (`RegisterTerrainTechnique` `0x141da5990`)

The function builds a vector of technique defines and passes it as parameter 4:

```
0x141da625d  LEA RDX,[0x1451f56f0]   path table: terrain.fx, terrain_arctic.fx, terrain_africa.fx
0x141da6296  LEA R9,[RBP-0x40]       parameter 4 = the vector
0x141da62a5  CALL 0x141e9b9b0        FindTechniqueSetByName
```

Vector order and conditions, in the order the code appends them:

| # | define | condition | evidence |
|---:|---|---|---|
| 1 | `TERRAIN_BAKED_TEX_SIZE` `512` | always (vector initialiser) | `0x141da5a2a LEA R9,[0x1451fd3c0]` (u32 512), `0x141da5a31 LEA R8,[0x145200718]`, `0x141da5a40 CALL FUN_141e09d10` |
| 2 | `DIFFUSE_ENABLED` | technique-set flag `+0x29` | `0x141da5a5a CMP byte [RDI+0x29],0`; `0x141da5a7a LEA RDX,[0x1451eac70]` |
| 3 | `BUMP_ENABLED` | settings `+0x174` | `0x141da5b07 CMP byte [R14+0x174],0`; `0x141da5b28 LEA RDX,[0x145200778]` |
| 4 | `NORMAL_ENABLED` | technique-set `+0x2a` AND settings `+0x175` | `0x141da5bb5 CMP [RDI+0x2a]`; `0x141da5bbf CMP [R14+0x175]`; `0x141da5be0 LEA RDX,[0x1451ec8f0]` |
| 5 | `PARALLAX_ENABLED` | technique-set `+0x2b` AND settings `+0x176` | `0x141da5c6d`, `0x141da5c77`, `0x141da5c98 LEA RDX,[0x145200760]` |
| 6 | `SELF_SHADOWING_ENABLED` | technique-set `+0x2c` AND settings `+0x177` | `0x141da5d25`, `0x141da5d2f`, `0x141da5d50 LEA RDX,[0x145200748]` |
| 7 | `TINT_MAP_ENABLED` | technique-set `+0x2d` | `0x141da5ddd CMP [RDI+0x2d]`; `0x141da5df1 LEA RDX,[0x145200730]` |
| 8 | `GRIT_ENABLED` | technique-set `+0x2e` | `0x141da5e7e CMP [RDI+0x2e]`; `0x141da5e92 LEA RDX,[0x1452007d0]` |
| 9 | `CAVITY_MAP_ENBLED` | technique-set `+0x2f` AND settings `+0x178` | `0x141da5f1f`, `0x141da5f29`, `0x141da5f41 LEA RDX,[0x1452007b8]` |
| 10 | `DISABLE_CLUSTERED_SHADING` | technique-set `+0x30` == 0 | `0x141da5fce CMP byte [RDI+0x30],0`; `0x141da5fe2 LEA RDX,[0x145200798]` |
| 11 | `SHOW_WIREFRAME` | technique-set `+0x31` | `0x141da606f`; `0x141da6083 LEA RDX,[0x145200788]` |
| 12 | `SHOW_TERRAIN_SLOPES` | technique-set `+0x32` | `0x141da6110`; `0x141da6124 LEA RDX,[0x145200258]` |
| 13 | `SHOW_TERRAIN_ELEVATION` | technique-set `+0x33` | `0x141da61b1`; `0x141da61c5 LEA RDX,[0x145200240]` |
| 14 | `USE_FACE_NORMALS` | technique-set `+0x34` | `0x141da6247`; `0x141da624d LEA RDX,[0x145200228]`; `0x141da6258 CALL FUN_141cb03f0` |

Every value is empty except `TERRAIN_BAKED_TEX_SIZE` (the u32 512 at `0x1451fd3c0`; the serialized
table spells it `512`). The serialized local table of every `terrain*` container is exactly this
vector, in this order. Measured over all 960 terrain-cluster containers, the names that actually
ship are `TERRAIN_BAKED_TEX_SIZE`, `DIFFUSE_ENABLED`, `TINT_MAP_ENABLED`, `GRIT_ENABLED`,
`BUMP_ENABLED`, `NORMAL_ENABLED`, `PARALLAX_ENABLED`, `SELF_SHADOWING_ENABLED`,
`CAVITY_MAP_ENBLED`; the other five code paths (`DISABLE_CLUSTERED_SHADING`, `SHOW_WIREFRAME`,
`SHOW_TERRAIN_SLOPES`, `SHOW_TERRAIN_ELEVATION`, `USE_FACE_NORMALS`) are not taken by any shipped
terrain container.

The four settings bytes are a group: `CEngineSettingsCtor` `0x141c34cd0` writes
`0x141c34f42 MOV dword ptr [RDI+0x174],0x01010101`. `RegisterTerrainTechnique` names them:
`+0x174` BUMP, `+0x175` NORMAL, `+0x176` PARALLAX, `+0x177` SELF_SHADOWING, `+0x178` CAVITY.
Who sets them per frame from material state is **open** (Ghidra names a writer
`UpdateFrameConstants` `0x141e670d0` whose decompiled body copies a 4-byte value from another
object's `+0x440`; that function's listing body is a 1-byte stub, so the exact store instruction
was not isolated and the claim stays INFERRED).

### Producer 2 — `terrain_baking` (`InitTerrainBakingPass` `0x141de8900`)

```
0x141de895c  XORPS XMM0,XMM0 / 0x141de8965 MOV [RSP+0x50],0    empty vector
0x141de897c  CMP byte [RAX+0x174],0
0x141de8985  CMP byte [RAX+0x176],0
0x141de898e  CMP byte [RAX+0x177],0
0x141de899a  LEA R8,[0x145201bd0]        "BAKE_HEIGHT_MAP"
0x141de89ab  CALL 0x141cf16d0            push (name, empty value)
0x141de89b7  CMP byte [RAX+0x175],0
0x141de89c8  LEA R8,[0x145201f88]        "BAKE_NORMAL_MAP"
0x141de89e8  CALL 0x141cf16d0            push (name, empty value)
0x141de8a13  LEA R9,[RSP+0x40]           parameter 4 = the vector
0x141de8a28  CALL 0x141e9b9b0
```

The rule is therefore:

- `BAKE_HEIGHT_MAP` if `settings+0x174 || settings+0x176 || settings+0x177`
- `BAKE_NORMAL_MAP` if `settings+0x175`
- order height then normal, both with an empty value.

Only three of the four combinations ship: `{}` (96 containers), `{BAKE_NORMAL_MAP}` (96),
`{BAKE_HEIGHT_MAP, BAKE_NORMAL_MAP}` (96). **288/288 `terrain_baking` containers reproduce**, and a
`BAKE_HEIGHT_MAP`-only vector does not occur.

### The serialized table as evidence

The EffectFile serializer `FUN_141cdd660` writes `"GlobalDefines"` (`+0x88`) and then
`"LocalDefines"` (`+0xa0`) (`0x141cf2590` calls with `0x1451ec398` / `0x1451ec388`). In the `.fxo`
the local table is the first define run after the global table. Measured:

- For the 5 terrain-cluster families it is byte-identical to the vector above.
- For 58 families in total the rule reproduces every container: **8,736 / 55,104** source-mapped
  containers (2,880 with an empty local vector, the rest from the serialized table) — was 2,976
  before this work.
- It is **not** the vector for `cloth`: only 96 of its 1,056 containers match, and those carry the
  single local `NUM_BONES_PER_VERTEX=0`. The remaining 10 variants per global set carry material
  flags in the table that do **not** participate in the hash vector, so their difference is an
  input not stored in the container (the variant string or a vector built from material state).

### Result

| family | containers reproduced | how |
|---|---:|---|
| `terrain`, `terrain_africa`, `terrain_arctic` | 288 each | engine rule above, every row |
| `terrain_baking` | 288 | engine rule above, every row |
| `terrain_compress` | 96 | serialized table (`TERRAIN_COMPRESS_THREAD_GROUPS_X=8`, `..._Y=8`, `HEIGHT_COMPRESS_DELTA_COUNT=3`), producer not traced |
| `particle` | 1,632 | serialized table |
| `water_ocean` | 192 | serialized table |
| `ambient_ssao` | 192 | serialized table |
| 20 further families | 96 each | serialized table |
| `copy` … (the 30 earlier families, empty local vector) | 2,880 | empty local vector |

Full family list and per-define conditions: `docs/anno1800/engine/engine-shader-localdefines.tsv`.
The per-container hash evidence was regenerated in `docs/anno1800/engine/engine-shader-hash3.tsv`.

Partial families and their counts: `cloth` 96/1,056, `model_lowpoly` 288/1,440,
`prop_plant` 192/6,336, `decal_pbr` 96/5,184.

### Open

1. **The variant string** (`EffectFile+0xb8`, 5th argument of `FindTechniqueSetByName`) is the
   remaining difference for the partial families. Nothing here guesses its spelling.
2. **Which producer builds `LocalDefines` for the non-terrain families** was not located. The
   serialized table proves the vector for 58 families, but the caller and its conditions are not
   established; for `cloth` the table is demonstrably not the vector.
3. **46,368 source-mapped containers** still do not reproduce (4 partial families plus 18 families
   with no match at all); **1,728** containers in 18 families have no shipped source and stay
   unmapped.
4. **The material state that sets `settings+0x174..+0x178`** is read by `RegisterTerrainTechnique`
   but its per-frame writer was not isolated (INFERRED: `UpdateFrameConstants 0x141e670d0`).

### What this unblocks, and what it does not

The count is not the question; the family is. Measured per family in `engine-shader-hash3.tsv`:

| family | matched / rows | meaning |
|---|---:|---|
| `terrain`, `terrain_baking` | 288 / 288 each | **complete** — can move to the shipped bytecode |
| `terrain_compress` | 96 / 96 | **complete** |
| `water_ocean` | 192 / 192 | **complete** — water is the first candidate |
| `prop_plant` | 192 / 193 | only the no-defines group |
| `cloth` | 96 / 97 | only the no-defines group |
| `decal_pbr` | 96 / 97 | only the no-defines group |
| `model_lowpoly` | 288 / 289 | only the no-defines group |
| `prop_decal`, `prop_terrain`, `model_pbr`, `model_decal` | **0** | **not reproduced** |

So the totals do **not** unblock props or models: the four families above have no matched container,
and the four partial families have only their simplest variant. **The viewer's own ported shaders stay
in place for props and models; only water (and terrain) can move to the shipped bytecode first.**
