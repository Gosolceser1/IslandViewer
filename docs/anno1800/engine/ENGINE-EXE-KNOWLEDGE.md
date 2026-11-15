# What `Anno1800.exe` holds — consolidated

Game: 1800        Topic: engine
Status: current
Last verified: 2026-11-08 (mtime)
Supersedes: -        Superseded by: -

One file for everything established about the executable. Each row states **how** it is known, so a
claim can be audited without re-reading a session.

Target: `Anno1800.exe`, 430,808,600 B,
SHA-256 `c323fd6be31bef2cfd30a80cc6585818ba01e99799dc48e47862ab5a150da1e7`.
The installed copy at
`C:\Program Files (x86)\Steam\steamapps\common\Anno 1800\Bin\Win64\Anno1800.exe` was verified
byte-identical on 2026-11-08, so every address here applies to the shipped game.

Confidence vocabulary: **measured** (read from bytes/tables here), **decompiled** (read from a
decompiled function, address given), **inferred** (state the reasoning), **open** (not established).

---

## 1. Binary layout — measured

| item | value |
|---|---|
| image base | `0x140000000` |
| entry point | `0x159a40020` (inside `.xtls`, a protection stub) |
| sections | 18 + headers (`.text` 82,608,128 B, `.text1` 320,851,968 B RWX, `.xtext` 16,302,080 B, `.rdata` 6,811,648 B, `.data` 3,358,720 B, `.link` 2,904,064 B, `.sxdata` 3,358,720 B, …) |
| PE data directories | 11 (export, import, resource, exception 3,354,816 B, security, reloc, debug, TLS, load_config, IAT, delay_import) |
| functions per `.pdata` | **279,568** RUNTIME_FUNCTION entries; the exception directory spans exactly the whole `.data` section (3,354,816 B / 12, no remainder) |
| functions per Ghidra inventory | 213,148 (`207,710` in `.text`, `5,438` in `.text1`) — every one a 1-byte stub in that project |
| imports | **797** entries over **36** DLLs (`KERNEL32` 262, `PYTHON35` 141, `USER32` 75, …) |
| exports | **374** (export dir RVA `0x19a45920`, 24,496 B) |
| strings (raw scan) | **110,261** — 106,433 ASCII + 3,828 UTF-16LE; a search for a name must cover both encodings |
| named functions (log strings) | **2,866** symbols → **546** classes → **23** namespaces; **2,851** resolve to a `.pdata` function |

Details: `ENGINE-TREE.md` (§1–§3), `engine-tree.tsv`, `annore/inventory/*`, and the full PE map in
`ENGINE-PE-MAP.md` with `engine-exports.tsv` (374), `engine-imports.tsv` (762) and
`engine-delay-imports.tsv` (35) — 797 over 36 DLLs including delay-load.

Section roles measured during the RTTI work: `.text` and `.text1` are the code sections and hold
all 279,568 `.pdata` functions; **`.xtext` is executable but has zero `.pdata` entries** — it is the
RTTI/vtable/string block (30,000 type descriptors, 24,963 locators and vtables, see §8).

### 1.1 What the engine is called

| label | source | applies to |
|---|---|---|
| **no official name** | Ubisoft Mainz, *DevBlog: The Anno Engine*, 2021-11-03: "Officially, our engine does not even have a name" | Anno 1800 |
| **`rd3d`** | the binary's own namespaces: `rd3d::CSession`, `rd3d::CMessageQueue`, `rd3d::CTerrainIsland` | Anno 1800 (the only name the executable supplies) |
| **RD3D** | community database label (PCGamingWiki) | Anno 1800 |
| **Empire Engine** | Ubisoft Mainz marketing and devblogs, 2025-2026 | **Anno 117 only** — a different engine generation |

Do not call Anno 1800's engine "Empire Engine", and do not carry a 117 finding across games.
Public sources and their cross-checks are catalogued in `ENGINE-PUBLIC-CROSSCHECK.md`.

---

## 2. Language runtimes — measured

| runtime | evidence | role |
|---|---|---|
| **C++ / MSVC** | 213k functions, MSVC RTTI (`.?AV…`, **30,000** descriptors, all 4-letter obfuscated names — see §8), engine namespaces | the engine itself |
| **C** | CRT + zlib, OpenSSL (344 strings), libcurl (6), ANTLR3 (80 forms the effect grammar) | static third-party libraries |
| **Python 3.5** | `python35.dll` (`0x145e510e2`, IAT `0x159a503a6`), 141 imports, modules `PyInit_Anno6`, `PyInit_TextSources`, `PyInit_anno7`, `PyInit_rdmath`, `PyInit_scriptengine`, `PyInit_uiscenes` | game logic; `maindata` ships `data/script/**/*.py` + `*.cpython-35.pyc` |
| **Lua 5.3** | `Lua 5.3` string `0x1454aa9a0`, `data/script/benchmark/benchmark.lua`, `data/script/core/json.lua` **as text** | benchmark + JSON layer; no decompiler needed |
| **JavaScript / V8 via CEF** | `libcef` 100, `CEF` 371, `V8` 24 strings; `ChromiumEmbedded` source paths | embedded browser UI |

Not present: no CLR/`.NET`, no JVM.

### Translation model → artifact → RE method

The execution model is a property of the **toolchain**, not of the language or the file extension.
This binary contains four of them, and each needs a different reverse-engineering method:

| model | artifact in `maindata` / the exe | method |
|---|---|---|
| **native machine code** | `Anno1800.exe` (x86-64, MSVC, PE) | Ghidra / Capstone on `.text`/`.text1` |
| **CPython 3.5 bytecode** | `data/script/**/*.cpython-35.pyc` | `marshal35.py` + `dis35.py` (code objects, constants) |
| **Lua 5.3 source/bytecode** | `data/script/**/*.lua` (shipped as text) | read the source; the `Lua 5.3` VM is in the exe |
| **D3D bytecode (DXBC)** | `data/shaders/cache/*.fxo` | `FxoEffect` / `DxbcShader`; source is `data/shaders/fx/*.fx` |
| **JavaScript / V8 (JIT)** | CEF UI resources | read the JS; V8 compiles it at run time |

Consequences that already showed up in the work:

- a `.pyc` or `.fxo` is **not native code**; it only runs inside its VM/GPU. A name in a `.pyc` is a
  bytecode constant, not proof that the exe registers it — which is why the benchmark script can
  name `loadSession` while the binding never does;
- a `.fxo` is **compiled bytecode plus its compile-time defines**, not source; `hash2` identifies the
  source bytes and `hash3` the variant, and the 18 bytecode-less families are descriptions, not
  executable shaders;
- "compilation happens once, the executable has an independent life" is why a shipped cache can be
  stale against the source it was built from (hash2 mismatches, stale `.pyc`).

Python bridge addresses (export table): `PyInit_Anno6 0x1415ec250`, `PyInit_TextSources
0x14120de80`, `PyInit_anno7 0x1415f0b30`, `PyInit_rdmath 0x1415f06c0`, `PyInit_scriptengine
0x1415f0e30`, `PyInit_uiscenes 0x14295c460`.

---

## 3. Storm/Phoenix module registry — measured by two methods

Builder `FUN_1400010b0` (`0x1400010b0`, `.pdata` body `0x1400010b0..0x140001f74`, 3,780 B) fills a
155-entry `{ u32 id; u32 pad; char* name }` array at `rsp+0x20..rsp+0x9d0` and hands it to
`FUN_140073db0` (`0x140073db0`), which inserts each entry into a hash map keyed on the 4-byte id
with **FNV-1a 64** (`basis 0xcbf29ce484222325`, `prime 0x100000001b3`; buckets `0x1462bd3a8`, mask
`0x1462bd3c0` = 7, bucket count `0x1462bd3c8` = 8, load factor `1.0f` at `0x1462bd390`; node `0x20` B
with the record copy at `+0x10`; destructor `0x144e738d0` registered through `atexit`).

Composition: **132 `Storm::STORM_EAL_ID_*`** (GENERAL, ENGINE, OBJECT, SESSION, GROUP, PLAYER,
PEER, VOICE, VIDEO, TRANSPORT, BANDWIDTH, STREAMPACKER, PUNCH, RELAY, CONTROLLERS, DOTNET, AAS,
THREADPOOL, SERVERCOMMON, GRO, TEST/SAMPLE/TOOL/DEBUG), **21 `Phoenix::*`** (root `0x41800000`;
modules at `0x4180n00`), plus the roots `Storm` and `Phoenix`.

**Verification status — two methods agree 155/155 ids and 155/155 names:**

- decompiler text (`uStack_<n> = 0x<id>; puStack_<n> = &UNK_<va>;`) — 155 entries;
- Capstone over the `.pdata` body — 4-byte immediate stores are ids, 8-byte stores from
  `lea reg,[rip+str]` are names. The stores are **RBP-relative** (`lea rbp,[rsp-0x8d0]`), which
  the earlier RSP-only pass missed (6 of 155), and the layout is **id first, name at +8**, which
  made the earlier partial pairing look shifted.

The one decompiled row that disagreed was a parser defect in the extraction (`uStack_10` vs
`puStack_10`), not a binary difference: the bytes at `0x14504fe98` are
`Storm::STORM_EAL_ID_DEBUG_DEFAULT`.

Details and the full table: `ENGINE-PHOENIX-MODULES.md`, `engine-phoenix-registry.tsv`.

---

## 4. Shader cache `.fxo` — population measured; hash3 rule established

Filename `data/shaders/cache/<hash1>_<hash2>_<hash3>.fxo`.

- **hash1** = `1322b0adf14ac311be950389d1a13dc9` in **all 56,832** containers; input not recovered.
- **hash2 = MD5 of the shipped `.fx` bytes** — measured over the whole shipped set: 80 of 89 `.fx`
  match, covering **55,104 / 56,832 containers (96.96%)**. The 1,728 remaining containers form 18
  families x 96; **all 1,728 have zero DXBC blobs and zero entry points** (1,976–30,408 B), while a
  compiled family (`copy`) has DXBC in all 96 (35 KB). They are **bytecode-less effect
  descriptions**, a distinct cache class. The 18 families are identified one-to-one with the
  shipped constant headers (shadow, particle, model, decal, post, ghost, prop, light, global,
  inland water, cloth, GUI, terrain, scattering, SSAO, debug, ocean water, Phoenix GUI); their
  `hash2` still does not equal a shipped `.fx` MD5, so the source revision is open.
  Details: `ENGINE-SHADER-FAMILIES.md`, `engine-shader-families.tsv`.
- **hash3 = `MD5(stem|variant|GlobalDefines|LocalDefines)`** — verified exactly on **2,976
  containers, 30 families at 96/96**. Name-only defines are written `NAME=`; no trailing `;`. The
  remaining 52,128 containers hash a `LocalDefines` vector built from material/renderer state at
  request time, which is not stored in the container. MD5 at `0x144416a40`/`0x144416a90`/
  `0x1444168e0`; producer `0x141e99c20`; name builder `0x141e99d80`. Details:
  `ENGINE-SHADER-CACHE-HASH3.md`.
- Container: TLV records (`0x8001` name, `0x8002` value, `0x8008` DXBC); DX11 effects place the blob
  after `0x8007`, DX12 after `0x8008`.
- Path builder `FUN_141e9a040`; entry `FUN_141e97d00` (virtual, vtable slot `0x145207208`).

Details: `ENGINE-SHADER-CACHE-KEY.md`, `ENGINE-SHADER-CACHE-HASH3.md`,
`engine-shader-cache.tsv`, `../readers/READER-FXO.md`.

---

## 5. Terrain bake — measured (confirms existing docs)

- arrays: `cBakedDiffTexArray` (`0x145201eb0`), `cBakedNormalTexArray` (`0x1452019d8`),
  `cBakedSpecTexArray` (`0x145201e80`), `cBakedHeightTexArray` (`0x145201e98`).
- render targets: `RTT_TERRAIN_BAKE`, `RTT_TERRAIN_GRIT_BAKE`, `RTT_TERRAIN_BAKE_COMPRESS` in a
  `.rdata` name table at `0x145f04c68`–`0x145f04c78`.
- `TERRAIN_BAKED_TEX_SIZE` (`0x145200718`) referenced from `RegisterTerrainTechnique`
  (`0x141da5990`, 598 instructions); the literal 512 is **not** in that function.
- shipped shaders: `vs_max` + `psBakeSplat` (2 cbuffers: `cbPerFrame` 752 B, `cbTerrainBaking`
  256 B; t0–t6), `psBakeGritSplat`, `vsGenerateMip`/`psGenerateMip`, `csCompressBC1` ×2,
  `csCompressBC4`. `cbTerrainBaking` layout: `terrain_baking.fx:27-51`.

---

## 6. Reader / tool entry points — mixed

**Confirmed by decompiled evidence** (see `../readers/`):

- FileDB primitives `0x140098ec0…0x14009dca0`, walker `0x140098930`
- `.ctt` `CHeightPage::DeserializeCTT 0x141dd11e0`, `GetHeight 0x141dd8730`
- `.tmc` chain `0x141ddcbe0 → 0x141ddbe80 → 0x141e14700 → 0x141e280e0 → 0x141ddecd0`
  (`0x141e238b0` is the write-side iterator, not the read path)
- `.dds` format decision `0x141db9090`
- island header `0x141dd6890` (`CTerrainIsland::SerializeBinary`)
- session create driver `rdgs::CSessionLoaderJob::Execute` (vtable QCA slot 2) -> `LoadTemplate`
  `0x14072f8c0` -> `FUN_1411762d0` -> opcodes `0x81`/`0x83`/`0x85`; the job sits at `session+0x2d0`
  and is submitted by `CGameSessionLoader` slot 12 `0x1403654e0` -> `FUN_1400ca070`
  (`ENGINE-SESSION-LOADER-JOB.md`)
- `.prp`/`.cfg` grammar `0x14008eb40`, `0x14008c860`; material set `0x141d0a860`

**Named only (strings, no decompiled body yet):** `rdsdk::CInOutBinary::ReadFromFile`
`0x145050dd8`, `rdsdk::CResourceHandler::LoadResourceDirectImpl` `0x1452a1048`,
`rdsdk::CZipArchive::Open` `0x145053110`, `rd3d::CSession::LoadIsland` `0x1452010a8`,
`rdgs::CGameObjectMapSerializer::LoadBinaryAdd` `0x145112590`,
`rdgs::CGUIDVariation::LoadFcFile` `0x145112930`.

Tools/editor inside the retail exe: `CToolOneManager` (`0x145077d30`), `CGameToolOneDataHelper`
(`0x1450fef18`), `Scenario3_Editor` (`0x14506df50`), editor object model (`0x1450d6218`,
`0x1452f3258`), `OpenBuildTools` (`0x145079580`). Details: `../readers/READER-EXE-TOOLS.md`.

---

## 7. Named-method map and call graph — measured with one caveat

- `engine-tree.tsv`: 2,866 symbols, string address and `.pdata` function address(es).
- `engine-callgraph.tsv`: 2,557 direct `E8 rel32` edges between named functions.
- 3,114 functions carry exactly one name (reliable), 446 carry several (registrars/ICF-folded) and
  are marked `shared(N names)`.
- Independent check: `rd3d::CTerrainIsland::SerializeBinary` → `0x141dd6890`, the address already
  documented from a Ghidra decompile.

Every function is now addressable: `engine-functions.tsv` (279,568 rows, 8.46 MB) gives address,
size, section, named flag, all names, and direct-call `fan_in`/`fan_out`, and
`ENGINE-FUNCTION-INVENTORY.md` records the structure. Two independent findings there: `.pdata` is
exactly the whole `.data` section (3,354,816 B / 12, no remainder), and this build has **zero
multi-fragment functions** — the multiplicity is in names (4,575 labels over 3,686 named addresses;
the 3,686 vs the 2,866 log-string symbols above is because the inventory counts every address that
carries any name, including exports and stubs). The inventory reproduces the full graph exactly:
1,155,392 mapped `E8` sites, 761,622 unique edges.

The **whole-population** graph (`ENGINE-CALLGRAPH-FULL.md`, `engine-callgraph-hubs.tsv`) covers all
279,568 `.pdata` functions: **761,622 unique call edges** from 1,155,392 mapped `E8` sites,
211,034 functions that call at least once, 105,742 called at least once and 173,826 never called
directly. The named graph is an exact subset (**2,557 / 2,557** edges reproduced). Largest fan-in:
`0x14004f460` with 33,701 distinct callers (110-byte body); largest fan-out: `0x14120dfb0` with
4,692 distinct callees.

Provenance caveat: a name means "this function references that log string", not "this function is
that method". The `shared` marker is the discriminator.

---

## 8. RTTI and vtables — measured

The object-model tree, read from the PE bytes and validated:

| item | count |
|---|---:|
| TypeDescriptors (`.?AV` 28,122 classes, `.?AU` 1,715 structs, 163 other) | **30,000** |
| CompleteObjectLocators (all `pSelf`-consistent) | **24,963** |
| vtables | **24,963** |
| distinct classes owning a vtable | **22,427** |
| classes with more than one vtable (max 9) | 2,040 |
| total vtable slots | **240,052** |
| TypeDescriptors not referenced by any vtable | 7,573 |
| vtables with at least one named slot | 237 |
| class-hierarchy base edges (unique) | **38,493** |
| deepest inheritance chain | 15 |
| root classes (no base other than self) | 667 |

The RTTI block lives in `.xtext` (executable, **zero** `.pdata` entries) as contiguous
`[locator][slots…][locator][slots…]`. 23,903 of 24,963 vtables are immediately followed by the next
locator; the documented `rd3d::CMessageQueue` vtable `0x1451f1a60` counts exactly 11 slots under
the slot rule ("pointer into `.text`/`.text1`"), matching its Ghidra dump. Mangled names are
four-letter obfuscations (`.?AVBZD`), so the table exposes structure, not semantics.

**Sample re-read from the binary:** 25 random rows of each table were recomputed from the PE bytes
and every field matched (vtables 25/25, types 25/25, hierarchy edges 25/25, registry 25/25).

Details: `ENGINE-RTTI-VTABLES.md`, `engine-rtti-types.tsv`, `engine-vtables.tsv`,
`ENGINE-CLASS-HIERARCHY.md`, `engine-class-hierarchy.tsv`, `ENGINE-VTABLE-NAMES.md`,
`engine-vtable-names.tsv`.

---

## 9. Graphics option tables — measured, cross-checked against the shipped menu

| table | address | contents |
|---|---|---|
| GraphicsQuality preset enum | `0x145e64f08` | 6 `char*`: Low, Medium, High, VeryHigh, UltraHigh, Custom |
| option names | `0x145f046a0` | 13 `char*`: Water, Lighting, Shadow, Terrain, Texture, Anti-Aliasing, SMAA, Shader, PostEffects, VSYNC, Object, ViewDistance, FSRUpscaling |
| per-option maximum | `0x1451e3780` | 13 `u32`: `2,3,4,2,2,3,1,2,1,1,4,4,5` |

Index-aligned with `CEngineSettings+0x4c+4*i`. Proven three ways: the ini reader clamps with
`[r13+rsi*4+0x51e3780]` (`0x140a706c1`), the debug dump `0x141cd13c0` prints `name[i]` with
`[settings+4*i+0x4c]`, and the applier `0x141c35770` repeats the same numbers as immediates.

**Cross-check with the shipped data** — `assets.xml` `SettingsMenu` `GraphicSettings` (19 controls):
12 of the 13 names map to a shipped control, and for every mapped option `max = shipped choices − 1`
(Water 3→2, Lighting 4→3, Shadow 5→4, Terrain 3→2, Texture 3→2, Anti-Aliasing 4→3, Shader 3→2,
PostEffects 2→1, VSYNC 2→1, Object 5→4, ViewDistance 5→4). The exceptions are named, not smoothed
over: **FSRUpscaling** has 5 shipped choices but max `5`, and **SMAA** is in the table but is not a
menu control (its max is 1). **Crowds/Feedback** has a shipped control but is not one of the 13; it
is an `engine.ini` key only.

The applier `CGraphicsSettings_ApplyAndClamp` (`0x141c35770`) makes one of those caps dynamic:
**Anti-Aliasing's maximum is `min(3, ViewDistanceTierCount − 1)`**, so with fewer than four
ViewDistance tiers it is lower than the menu's 3. The other twelve are constants.

The **per-preset values are not in the exe**: `0x140a6f7a0 → 0x140a70580` reads six preset rows
(13 bytes each) from the client config document, clamped on load. The engine default is the
`0x7fffffff` sentinel written by `0x141c34cd0`, which `cmovge` turns into the **highest** tier.

**Decompile confirmation (2026-11-08).** `CEngineSettingsCtor` (`0x141c34cd0`) writes the
`0x7fffffff` sentinel to the 13 current slots at `+0x4c…+0x80` and builds the six 0x18-byte preset
records; it does **not** write the 13-byte value rows. `FUN_140a70580` reads/writes each row through
the config object (direction flag at `param_2[3]`), clamps with the max table, and handles
`FeedbackQualityLevel`/`Upscaling` separately. `0x140a6de00`/`0x140a6e4d0` show no file write, so
the "first run writes a default `engine.ini`" hypothesis is **not confirmed**.
These rows are user state, not shipped data; a viewer must read them as configuration and label
them, never present them as game data.

**What each option changes (2026-11-08).** `ENGINE-SETTINGS-APPLY.md` maps 6 of the 13 end to end
(Water, Lighting, Shadow, Terrain, Object, ViewDistance) and 2 at the derived-field level (Texture,
PostEffects). Lighting is the SSAO preset: `NUM_DIRECTIONS` 8, `NUM_STEPS` 4, `KERNEL_RADIUS` 4,
`USE_ADAPTIVE_SAMPLING` 1 at tiers 2–3, versus 6/2/2/0 at tier 1; tier 0 writes none of them
(stale fields). Object `+0x80` is a LOD-level floor; Texture is inverted (`+0x180 = 2 − tier`);
PostEffects derives the six booleans at `+0x184…+0x189`. The helpers run **Object, ViewDistance,
Lighting, Water, Shadow, Terrain**.

Details: `ENGINE-GRAPHICS-OPTION-TABLES.md`, `ENGINE-SETTINGS-APPLY.md`,
`engine-settings-apply.tsv`.

---

## 10. What is *not* established

- The caller/cadence of `CGameSessionLoader` slot 12: `MetaGameTick` (`0x1403655a0`) calls slot 50
  (`+0x190`), not slot 12, so the submit is driven from another caller (the submit itself is traced;
  see `ENGINE-SESSION-LOADER-JOB.md`).
- The `hash1` input of the `.fxo` name, and the `hash3` `LocalDefines` vector for the 52,128
  containers that use one (the hash3 rule itself is established).
- The engine's own `vsBaking`/`hsBaking`/`dsBaking` entry names (absent from the cache as named).
- Whether the FSRUpscaling maximum `5` is a shipped off-by-one or an unused sixth state.

---

## 11. Reproduce

```
# inventory (PE tables, strings, functions)
powershell tools\annore\ghidra.ps1 inventory

# named tree + function addresses + call graph
python tools\annore\re\map_symbols.py    Anno1800.exe docs\anno1800\engine\engine-tree.tsv  out-mapped.tsv
python tools\annore\re\callgraph.py      Anno1800.exe out-mapped.tsv  engine-callgraph.tsv summary.txt
python tools\annore\re\full_callgraph.py Anno1800.exe ENGINE-CALLGRAPH-FULL.md engine-callgraph-hubs.tsv

# exports / Python bridge
python tools\annore\re\list_exports.py   Anno1800.exe exports.tsv

# Storm/Phoenix registry (machine code, then the decompiler text)
python tools\annore\re\verify_phoenix_frame.py Anno1800.exe engine-phoenix-registry.tsv out.tsv
python tools\annore\re\render_registry_doc.py  out.tsv
ghidra.ps1 --project ghproj_fxo py-query --expr "print(session.decompile('1400010b0')['code'])"
python tools\annore\re\phoenix_table.py Anno1800.exe phoenix_reg.c phoenix-table.tsv

# RTTI / vtables / hierarchy / naming
python tools\annore\re\rtti_scan.py    Anno1800.exe rtti-vtables.tsv
python tools\annore\re\rtti_publish.py Anno1800.exe docs\anno1800\engine\engine-vtables.tsv
python tools\annore\re\rtti_hierarchy.py Anno1800.exe
python tools\annore\re\vtable_names.py   Anno1800.exe
python tools\annore\re\verify_tables.py  Anno1800.exe

# PE map
python tools\annore\re\pe\pe_map.py Anno1800.exe --out <out-dir>
python tools\annore\re\pe\pe_doc.py Anno1800.exe <out-dir>
```
