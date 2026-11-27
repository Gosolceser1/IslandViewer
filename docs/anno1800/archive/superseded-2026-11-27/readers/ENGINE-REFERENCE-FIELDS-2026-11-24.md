# Which fields are file references — engine evidence (2026-11-24)

Game: 1800        Topic: readers
Status: current
Last verified: 2026-11-24

Answer to the loader work item "which fields are references": the engine function that reads each
field, cited by address, so the loader can follow **field knowledge** instead of the current shape
test ("any value starting `data/`").

Method: the FileDB/cfg field names were taken from the `--read-all` census (real node paths, not
invented); each name was located in `Anno1800.exe`; the referencing function was decompiled and the
read API identified. `FUN_14009da60` is `FileDb_ReadStringField` (already recorded in AGENTS.md);
`FUN_140099f60`, `FUN_1400b17a0` are the numeric/other variants used in the same readers.

## A. FileDB `*FileName` fields — read as strings into the owning object

Field names measured in the census (occurrences):

| field (census node path) | occurrences |
|---|---|
| `Meshes/map/None/GroundObjects/None/FileName` | 7,105 |
| `Config/LowPolyData/TextureSets/None/DiffTexFileName` | 3,745 |
| `Config/LowPolyData/TextureSets/None/GlossTexFileName` | 3,561 |
| `Config/LowPolyData/TextureSets/None/MetalTexFileName` | 3,036 |
| `Prop/LowPolyData/TextureSets/None/DiffTexFileName` (and Gloss/Metal) | 606 / 459 / 458 |
| `PropGrid/FileNames` (and `/None`) | 602 / 574 |
| `Terrain/MaterialSetFileName` | 406 |
| `EffectFile/Shaders/None/PrecompiledBinaryFileName` | 96 |

Readers proven by decompilation:

- **`FUN_141cd51d0`** (VA `0x141cd51d0`) — LowPolyData texture-set reader:
  - `FUN_14009da60(param_2, &UNK_1451ec808, param_1, &buf)` → `DiffTexFileName` at VA `0x1451ec808`,
    stored at object `+0x00`;
  - `FUN_14009da60(param_2, &UNK_1451ec868, param_1+0x20, …)` → `GlossTexFileName` (`0x1451ec868`),
    `+0x20`;
  - `FUN_14009da60(param_2, &UNK_1451ec850, param_1+0x40, …)` → `MetalTexFileName` (`0x1451ec850`),
    `+0x40`;
  - `FUN_140099f60(…, &UNK_1451ec884, param_1+0x60, 0)` → `MinUV`; `&UNK_1451ec87c` → `MaxUV`.
  - After the reads, the function builds the string `"DiffAlphaData"` (bytes `44 69 66 66 41 6c 70 68 61 44 61 74 61`)
    and looks it up in a **FNV-1a 64** hash map (`seed 0xcbf29ce484222325`, `prime 0x100000001b3`) —
    i.e. the texture set is keyed by those names, and the file names are its payload.
- **`FUN_141e0ed00`** / **`FUN_141e162e0`** (VA `0x141e0ed00`, `0x141e162e0`) — the
  `…/GroundObjects/…/FileName` path: `FUN_14004f950(buf, &UNK_145201db8)` builds the `GroundObjects`
  tag (`0x145201db8`), `FUN_1400b1f40` finds the child, `FUN_14009c350` selects the chunk, then
  `FUN_141e117d0` / `FUN_141e24f50` / `FUN_141e22cb0` read the ground-object meshes.
- **`FUN_141dd6890`** (VA `0x141dd6890`, the terrain header reader) — `MaterialSetFileName` at
  `0x1452013d8` is read here (LEA `0x141dd7016`).

Conclusion for the loader: a field whose **name ends in `FileName`**, and the `FileNames` list, hold
paths. The engine reads them as strings and hands them to the subsystem that resolves them (texture
naming `_0.dds` is a separate, already-proven rule). This is field-level evidence; the *shape* test
(`value starts with data/`) is not needed for these fields.

## B. Material texture slots — `cPropDiffuseTex` and the `cModel*` pair

`FUN_141cd5d10` (VA `0x141cd5d10`) parses a material and branches on `param_2[1]`:

- **mode 0** — three `(enabled, texture)` pairs through `FUN_141cd6000`:
  - `DIFFUSE_ENABLED` (`0x1451eac70`) + `cModelDiffTex` (`0x1451ea598`) → slot `+0x00`
  - `NORMAL_ENABLED` (`0x1451ec8f0`) + `cModelNormalTex` (`0x1451ec8e0`) → slot `+0x20`
  - `METALLIC_TEX_ENABLED` (`0x1451ec918`) + `cModelMetallicTex` (`0x1451ec900`) → slot `+0x40`
- **mode 1** — same slots, `cProp*` names:
  - `DIFFUSE_ENABLED` + **`cPropDiffuseTex`** (`0x1451ec948`) → slot `+0x00`

So `cPropDiffuseTex` and `cModelDiffTex` are **two names for the same material slot** (prop vs model
variant), and both are texture file names; each is gated by a `*_ENABLED` flag that is itself a
field. The loader should treat `cProp*Tex` / `cModel*Tex` as file references, and must read the
`*_ENABLED` flag to know whether the reference is live.

## C. `guid` — int32 (schema + size), not exe-proven

The census GUID fields are `Objects/None/GUID`, `Streets/None/GUID`,
`GameSessionManager/CameraSequenceManager/Sequence/Asset/GUID`, … and every value is **4 bytes**.
The schema says int32. That is two independent methods (shipped schema + measured byte size), so the
loader may keep reading it as int32.

An exe per-field read was **not found**, and the reason is structural: a scan of all 285 `GUID\0`
string VAs against the FileDB read APIs (`FUN_14009da60` string, `FUN_140099f60` float/vector,
`FUN_1400b1f40` find attribute, `FUN_14009c350` select chunk, `FUN_1400b17a0`) returned **0**
functions that reference a `GUID` tag through them. The island-document fields are read by generated
per-field code with hard-coded tag names (as `FUN_141cd51d0` does for `DiffTexFileName`), so unless a
GUID-specific reader is located, the schema remains the authority. Status: **INFERRED (2 methods)**,
not CONFIRMED by an instruction.

## D. What is not proven yet, and what that means

- The readers above prove **the field is a string that names a texture/file**. They do not by
  themselves prove that the *specific value* is opened at that call site — the texture manager opens
  it downstream, after the `_0.dds` naming rule. That rule is already proven separately.
- `mapimage` / `activemapimage` remain unproven (see `ENGINE-IMPLICIT-LOADS-2026-11-24.md`).
- Fields whose names do **not** end in `FileName` must not be followed by a shape test; e.g.
  `Terrain/TintMapLevels/BaseTextureData/{map,width,height}` is a blob + dimensions, not a path.

## D. Practical rule set for the loader

1. Follow values of FileDB fields whose name ends with `FileName`, and every entry under a
   `FileNames` node (resolve each through the normal path rules, including `_0.dds` for textures).
2. In `.cfg`/`.bfg` materials, follow `cPropDiffuseTex`, `cPropNormalTex`, `cPropMetallicTex`,
   `cModelDiffTex`, `cModelNormalTex`, `cModelMetallicTex` **only when** the matching
   `DIFFUSE_ENABLED` / `NORMAL_ENABLED` / `METALLIC_TEX_ENABLED` is true.
3. Do not follow a value merely because it starts with `data/`; that test misses names that need the
   `_0.dds` rule and over-follows free-text fields.

## Independent check (Claude, 2026-11-24, Anno 1800)

- **`DiffTexFileName` read as UTF-16 — CONFIRMED.** `tools/annore/field_types.py` finds `0x141cd5221`
  loading the name and calling `0x14009da60` (FileDb_ReadStringField), independently of this note.
- **Texture gate — CONFIRMED in `FUN_141cd5d10`, consumer UNPROVEN.** Each pair is loaded and passed to
  `FUN_141cd6000`: `DIFFUSE_ENABLED`/`cPropDiffuseTex` (`0x141cd5d4a`/`0x141cd5d5b`, call `0x141cd5d7b`),
  `DIFFUSE_ENABLED`/`cModelDiffTex` (`…eb7`/`…ec8`, call `…ee8`), `NORMAL_ENABLED`/`cModelNormalTex`
  (`…f17`/`…f28`, call `…f48`), `METALLIC_TEX_ENABLED`/`cModelMetallicTex` (`…f78`/`…f89`, call `…fa9`).
  `FUN_141cd6000` looks the flag up (`FUN_141ecca20`) and returns an empty name when it is absent or
  its bool at `+0x20` is 0. But the only caller is `FUN_141cd9050` (material lookup by owner index,
  "Unexpected material index {} in '{}'"), and **3,948 shipped `.prp` materials name a `cPropDiffuseTex`
  with no `DIFFUSE_ENABLED`** (the flag is in 10 `.prp` files) — treating the gate as the render rule
  would strip diffuse textures from props the game draws. The loader therefore records a disabled
  flag (`DisabledByFlag`, 9,915 references over all islands) and still follows the texture.
- **Rule set 1–3 not adopted as written.** Restricting references to `*FileName` + gated `c*Tex`
  drops fields the loader resolves today: `cHeightMap` (2,622), `cSeparateAOTex` (8,438), cloth and
  wind-ripple textures, `MovieTexPath`, `TexturePath`. Rule 3's "over-follows free text" is not seen:
  every followed value is a shipped file (the only extension-less-looking ones are `.a7me`), and
  `TintMapLevels` is never followed.
- **`guid` — CONFIRMED by instruction for `Objects/None/GUID`** (corrects the verdict above):
  `0x140ab200e LEA RDX,[0x1450580ec "GUID"]`, `0x140ab200b XOR R9D,R9D` (default 0),
  `0x140ab2018 CALL 0x140099720` — the 4-byte reader (`CMP dword [RAX],0x4` at `0x140099780`) — in
  `FUN_140ab1fa0`, the Objects serializer that also reads `InternalID`/`ParentID`. The scan above
  covered only string/vector/chunk APIs, not the int readers (`0x140099720`, `0x1400997c0`,
  `0x140708c60`). The lowercase island `guid` in the nested AreaManagerData documents stays INFERRED
  (schema + 4-byte size): its 3 int-reader sites were not tied to that serializer.
