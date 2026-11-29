# Anno 1800 — island documents (`gamedata.data`, `rd3d.data`, session files)

Game: 1800        Topic: island
Status: current
Last verified: 2026-11-26 (newest source: `audit/ANNO1800-PLACEMENT-GATES-2026-11-26.md`)
Supersedes: `anno1800/archive/DECODED-ISLANDS-STUDY.md`, `anno1800/archive/testings/AUDIT-ISLANDS.md`,        Superseded by: -
`anno1800/archive/testings/ISLANDS-CORPUS.md`, `anno1800/archive/testings/LINKAGE.md`,
`anno1800/archive/testings/MANAGERS-ALL.md`, `anno1800/archive/testings/NAMES.md`,
`anno1800/archive/testings/SESSIONS.md`, `anno1800/audit/ANNO1800-PLACEMENT-GATES-2026-11-26.md`,
`anno1800/audit/ISLAND-REFS-2026-11-07.md`, `anno1800/engine/ENGINE-PYTHON-NAMES.md`,
`anno1800/engine/ENGINE-VTABLE-NAMES.md`, `anno1800/island/CONTENT-LAYERS.md`,
`anno1800/island/ISLAND-DATA-AUDIT.md`, `anno1800/island/ISLAND-OVERWRITES.md`,
`anno1800/island/SESSION-AUDIT-maps.md`, `anno1800/island/SESSION-STUDY-colony01_l_01.md`,
`anno1800/RE-NAMES.md`, `anno1800/readers/ANNO1800-ISLAND-DATA-COVERAGE-2026-11-24.md`,
`anno1800/readers/ENGINE-IMPLICIT-LOADS-2026-11-24.md`, `anno1800/readers/ENGINE-REFERENCE-FIELDS-2026-11-24.md`,
`anno1800/readers/READER-CODE-DEFAULTS.md`, `anno1800/readers/READER-GAMEDATA.md`,
`anno1800/readers/READER-ISLAND-RULES.md`, `anno1800/readers/READER-ISLAND-XPATHS.md`,
`anno1800/readers/READER-RD3D-HEADER.md`, `audit/READER-BUNDLE-2026-11-10.md`, `audit/READER-REACH-2026-11-11.md`
Primary elsewhere: `readers/ENGINE-READERS-CATALOG.md` §7.1 (island bundle readers) and §8 (reader coverage) —
the live catalogue; this document holds the per-island-document detail and links it instead of duplicating it.
FileDb container/tag-table mechanics: `ANNO1800-01-CONTAINERS-FILEDB.md`. Load order / command stream:
`ANNO1800-08-LOAD-SEQUENCE-STREAMING.md`. Terrain pages/mesh: `ANNO1800-09-TERRAIN-PAGES-MESH.md`. Materials/tint:
`ANNO1800-10-TERRAIN-MATERIALS-BAKE-TINT.md`. Props render: `ANNO1800-12-PROPS-RENDER.md`. Water: `ANNO1800-13-WATER.md`.
Exe map / naming tools: `ANNO1800-20-EXE-MAP-TOOLING.md`.
Ledger rows: audit/ANNO1800-GAP-LEDGER.md §3 "Island documents" (none yet for most items — proposed rows in §Z)

Label legend (unchanged from the sources): **CONFIRMED / PROVEN** = address + instruction, or shipped bytes / data
counts; **INFERRED**; **OPEN / UNKNOWN**; **NOT FOUND**. Everything here is Anno 1800 (`Anno1800.exe`, image base
`0x140000000`, Steam build `430,808,600` bytes). Decompiler names (`FUN_…`, `rdgs__…`) are Ghidra's, not the engine's.
The 2026-11-02 `archive/testings/*` reports are **uncited early reports**: their facts are carried as **INFERRED**
unless a later source confirms them.

## 0. Section map

| source | its sections → this document |
|---|---|
| `readers/READER-GAMEDATA.md` | §0 → §2.0; §1 → §2.1; §2 → §2.2; §3 → §2.3–§2.5; §4 → §2.6; §5 → §2.7; §6–§9 → §3; §10 → §O1–O6 |
| `readers/READER-RD3D-HEADER.md` | §0 → §4.0; §1 → §4.1; §2 + "Field map" → §4.2; §3 → §4.3; §4 → §4.4; §5 → §4.5; §6 → §4.6; §7 → §O7–O12 |
| `readers/READER-CODE-DEFAULTS.md` | §0 → §5.0; §1 → §5.1; §2 → §5.2; §3 → §5.3; §4 → §5.4; §5 → §5.5; §6 → §5.6; §7 → §5.7; §8 → §5.8; §9, §11 → §5.9; §10 → §O13–O18 |
| `readers/READER-ISLAND-RULES.md` | §0 → §C; §1 → §6.1/§4; §2 → §6.3; §3 → §6.6; §4 → §6.7; §5 → §6.7 tail |
| `readers/READER-ISLAND-XPATHS.md` | §1 → §6.2; §2 → §6.3; §3 → §6.4; §4 → §6.5; §5 → §5.9/§6 |
| `readers/ENGINE-REFERENCE-FIELDS-2026-11-24.md` | A–D + independent check → §7.1 |
| `readers/ENGINE-IMPLICIT-LOADS-2026-11-24.md` | all → §7.2 |
| `readers/ANNO1800-ISLAND-DATA-COVERAGE-2026-11-24.md` | §0–§6 → §8 |
| `audit/READER-BUNDLE-2026-11-10.md` | §0 → §9.0; §1 → §9.0; §2 → §9.1; §3 → §9.2; §4 → §9.3; §5 → §9.4; §6–§7 → §9.5; §8 → §O |
| `audit/READER-REACH-2026-11-11.md` | §1–§7 → §10.1 (Anno 117 parts labelled, → `docs/anno117/`) |
| `island/CONTENT-LAYERS.md` | all → §10.2 |
| `island/ISLAND-OVERWRITES.md` | §1–§5 → §10.3 |
| `audit/ANNO1800-PLACEMENT-GATES-2026-11-26.md` | §1–§5 → §11 |
| `island/ISLAND-DATA-AUDIT.md` | §0, §2, §3 → §12 (condensed per manager); §1 island index and §4 optional paths → summarised (§N) |
| `island/SESSION-AUDIT-maps.md` | §0, §2–§4, §6 → §13; §1 map index, §5 optional paths → summarised (§N) |
| `island/SESSION-STUDY-colony01_l_01.md` | §1–§6 → §14.1 |
| `archive/DECODED-ISLANDS-STUDY.md` | §1–§11 → §14.2 |
| `audit/ISLAND-REFS-2026-11-07.md` | all → §15 |
| `archive/testings/{AUDIT-ISLANDS,ISLANDS-CORPUS,LINKAGE,MANAGERS-ALL,NAMES,SESSIONS}.md` | → §16.1–§16.6 (INFERRED) |
| `engine/ENGINE-PYTHON-NAMES.md`, `engine/ENGINE-VTABLE-NAMES.md`, `RE-NAMES.md` | → §17 (group 20 material) |

## 1. The island bundle in one view

```
<island>.a7m  (RDA bundle; members exactly gamedata.data + rd3d.data on 301/301, §9.0)
 ├ gamedata.data   FileDB, root GameSessionManager/<Manager>/…  — simulation manager tree, objects in AreaManagerData (§2, §12)
 ├ rd3d.data       FileDB, root Terrain + PropGrid + WaterInfos/WaterFlow — render/terrain header, prop grid (§3, §4)
 └ _gamedata/<island>/meshes|normalmaps|tintmaps/<L>/<x>x<y>.{tmc,ctt,dds}  implicit loads by naming rule (§7.2)
<island>.a7minfo   bundle member mapinfo.info — pool metadata, ActiveMapGrid, VersionList, MapSource (§6.3, §9.3)
session map:  .a7t (RDA, one gamedata.data, root Content/FileVersion 8) + .a7tinfo (MapTemplate) + .a7te (editor level) (§13, §14.1)
```

Engine readers: `gamedata.data` `0x14072f230` → `0x14088f4e0` (root serializer `vtable[0xa8]` OPEN); `rd3d.data`
`rd3d::CTerrainIsland::SerializeBinary` `0x141dd6890` (header `0x141c72510`) and `PropGrid` `0x141efe3b0`, both from
`rd3d::CSession::ProcessResource` `0x141dbdec0` / page loader `0x141dbeeb0`; `.a7minfo` `0x1411710e0`; `.a7tinfo`
`0x14072dc00` → `0x141174580` → `0x1411748d0`. Consumers per field: §8.2, §9, §12. Catalogue entry for each reader:
`readers/ENGINE-READERS-CATALOG.md` §7.1; coverage summary §8.

## 2. The `gamedata.data` reader (simulation manager tree)

Source: `readers/READER-GAMEDATA.md` (2026-11-07). All addresses PROVEN there unless marked.

### 2.0 Reader or writer — the predicate

`ghidra.ps1 role` returns `UNKNOWN - no read or write API name found` for every function here except
`FUN_14072f230` (`ROLE: READER`, via `rdsdk__CInOutBinary__ReadFromFile` + `FileDb_ParseFooter`) — a fact about the
project (FileDb primitives unnamed), not the functions. Each FileDb codec has two arms chosen by the mode byte
`*(FileDb + 0x40)`:

| branch | gate | what that arm calls |
|---|---|---|
| **write** | `CMP byte ptr [reg+0x40],0` / `JZ` (mode == 0) | `FileDb_WriteTag`, `FUN_140098f20`, `FUN_1400987a0`, `FUN_140099560`, `FileDb_WriteEnd` |
| **read** | mode != 0 | `FUN_1400b1f40` (name→id), `FileDb_SelectChunk` `0x14009c350`, `FUN_14009c2d0` (element), `FUN_140099350` (next tag), `FileDb_ReadString`, `FUN_14009db90` |

Opposite arms, e.g. `FUN_141efe3b0` (PropGrid): write `0x141efe678 CALL 0x140098f20`; read `0x141efe52a`…`0x141efe5ec`
(FNV-1a64 + tag-map probe) then `FileDb_SelectChunk`. **The caller fixes the direction**: `FileDb_ParseFooter` stores
1 into the mode byte (`0x1400991f2 MOV byte ptr [RBX+0x40],0x1`, again `0x140099314`); the constructor `FUN_1400982f0`
(called at `0x14072f2b0`) does not touch it. On the `gamedata.data` path (`FUN_1400982f0` →
`rdsdk::CInOutBinary::ReadFromFile` `0x14072f3fc` → `FileDb_ParseFooter` `0x14072f47a`, no `WriteToFile`) every codec
runs its **read** arm; every field table below is the read arm unless labelled "write path".

### 2.1 Headline: the PropGrid is in `rd3d.data`, not `gamedata.data`

| file | tags it contains | tags it does **not** contain |
|---|---|---|
| `gd_moderate_c_01.data` (island `gamedata.data`, 41,724,553 B) | `GameSessionManager`, `TerrainManager`, `WorldManager`, `SessionSettings`, `AreaManager`, `ObjectGroups`, `GameObjectLabelMap`, `HeightMap`, `block`, … | `PropGrid`, `FileNames`, `Instances`, `MapTemplate`, `TemplateElement`, `ElementCount`, `Nuggets`, `Regions`, `NuggetsMasks`, `ObjectLabels`, `TerrainSettings` |
| `rd3d-moderate.data` (island `rd3d.data`, 1,334,376 B) | `PropGrid`, `FileNames`, `Instances`, `AdaptTerrainHeight`, `Position`, `Rotation`, `Scale`, `GridWidth`, `Levels`, `TintMapLevels`, … | `GameSessionManager`, `TerrainManager`, `ObjectGroups` |

Scan: byte search for each ASCII name over both files (FileDb tag table = single-byte NUL-terminated names,
`ANNO1800-01-CONTAINERS-FILEDB.md`, formerly `READER-FILEDB.md` §1.4); counts 1 or 0. **Sample = one island pair**; the
generalisation rests on (a) the code split below and (b) the manager census over **301** islands (`MANAGERS-ALL.csv`,
44 managers, none `PropGrid`/`FileNames`/`Instances`). A file-level claim for another island is **INFERRED**.

* **PROVEN** `0x141efe40c` — `MOV RAX,qword ptr [0x145210010]` (`"PropGrid"`) in `FUN_141efe3b0`, whose only callers
  are `rd3d::CSession::ProcessResource` (`0x141dbe188`) and the page loader `FUN_141dbeeb0` (`0x141dbf903`). The former
  reads it from the FileDb it first hands to `rd3d::CTerrainIsland::SerializeBinary` (`0x141dbe0d1` → `0x141dd6890`,
  arg `*(rbx+0xf8)`, FileDb at `rbx+0x20`).
* **PROVEN** `0x1411764b6` — only code ref to `"rd3d.data"` (`0x1450763e0`), in `FUN_1411763e0`, which mounts
  `L"rd3d.data"` per island (`0x1411763e0+0x6b`: `FUN_1400927b0(path, island+3, L"rd3d.data", 0)`).

So **`gamedata.data` = simulation manager tree; `rd3d.data` = terrain island + prop grid**.

### 2.2 Envelope

**PROVEN** `0x14072f230` — only xref of `"gamedata.data"` (`0x1450dda78`, ref `0x14072f29a`):
`0x14072f2a6 CALL 0x140057310` (std::string), `0x14072f2da CALL 0x14004e7f0` (copy bundle path),
`0x14072f2ec LEA RDX,[0x145050580]` (`"|"`, bytes `7c 00 00 00`), `0x14072f2f7 CALL 0x14004e610` (append),
`0x14072f306`, `0x14072f333` (strlen), `0x14072f343`, `0x14072f3fc CALL 0x14009c4b0 ReadFromFile`,
`0x14072f47a CALL 0x140099120 FileDb_ParseFooter`, `0x14072f496 CALL 0x14088f4e0` (root envelope). The path is literally
`<bundle>|gamedata.data` — the viewer uses the same (`island.BundlePath + "|gamedata.data"`).

**PROVEN** `0x14088f4e0` — root `Serialize(FileDb*, out)`:
1. read mode: tag **`"FileVersion"`** (immediates `0x73726556656c6946` = `"FileVers"` + `0x6e6f69` = `"ion"`),
   `0x14088f79c CALL 0x14009c2d0`, type 4 (int32);
2. `version < 2` → whole document wrapped in **`"GameManager"`** (`0x14088f7ca LEA RDX,[0x145093880]`; read
   `0x14088f7d9 CALL 0x140099350`, write `0x14088f7ed CALL 0x140098f20`);
3. root name from `vtable[0x108]` (`0x14088fc83 CALL qword ptr [RAX+0x108]`), body from `vtable[0xa8]`
   (`0x14088fcb1 CALL qword ptr [RAX+0xa8]`);
4. `FileDb_WriteEnd` (`0x14088fcdd`, `0x14088fd0c CALL 0x140098ec0`).

The root object is `*(TLS_app + 0x208)` — `FUN_1400ea2a0` returns `plVar1[0x41]`, `plVar1 = *(TLS + 0x1580)`. Its
`vtable[0xa8]` (the island root serializer) is **UNKNOWN** (§O).

FileDb record type codes (`FUN_14009c2d0` → `*piVar6`):

| code | accessor | layout | used for |
|---|---|---|---|
| `1` | `FUN_140099a40` | 1 byte | bool (`AdaptTerrainHeight`) — `0x140099aa1 CMP dword ptr [RAX],0x1` |
| `4` | `FUN_1400997c0` | 4 bytes | int32 (`Index`, `ElementCount`, `ElementType`) — `0x140099820 CMP dword ptr [RAX],0x4` |
| `0xc` | `FUN_14009a690` | 3 × float | `Position`, `Scale` — `0x14009ad6e CMP ECX,0xc` |
| `0x10` | `FUN_14009a690` / `FUN_140df5ac0` / `FUN_140df5bf0` | 4 × float | `Rotation` (quaternion), `Color` |
| `0x18` | `FUN_14009a690` | 3 × int64 × `0.00024414062` (1/4096) | quantised 3-vector — `0x14009ad73 CMP ECX,0x18` |

### 2.3 Template serializer chain (`MapTemplate`)

**PROVEN** `0x14072dc00`, called from `rdgs::CSessionLoaderJob::Execute` (`0x1407323f5`):
`0x14072e23a MOVUPS XMM0,[0x145076dc8]` (`"GameSessionManager"` first 16 B), `0x14072e241`, `0x14072e244 MOVZX
ECX,word ptr [0x145076dd8]` (`"er"`), `0x14072e24f` NUL → size 0x12; write path `0x14072e583 CALL 0x1400b1cc0`
(intern); read path FNV + `0x14072e4d5 CALL 0x14009c350`; body `0x14072e674 CALL 0x141174580`.

`0x141174580`: `"FileVersion"` (`0x14117483e CALL 0x14009c2d0`), `0x141174854 LEA RDX,[0x1450dda38]` (`"MapTemplate"`),
`0x141174864 CALL 0x140099350`, body `0x14117487d CALL 0x1411748d0`.

`0x1411748d0` (`"MapTemplate"` body):

| order | name (literal) | accessor @ call | destination |
|---|---|---|---|
| 1 | `"Size"` (`0x145050510`) | `FUN_1402386c0` @ `0x14117490b` | `obj+0x08` |
| 2 | `"PlayableArea"` (`0x145150d90`) | `FUN_140926dc0` @ `0x14117491e` | `obj+0x60` |
| 3 | `"InitialPlayableArea"` (`0x145150ea8`) | `FUN_140926dc0` @ `0x141174931` | `obj+0x70` |
| 4 | `"RandomlyPlacedThirdParties"` (`0x145150e88`) | write `FUN_14024fc70` @ `0x141174954`; read `FUN_14024f820` @ `0x14117494d` (`0x141174947 CMP byte ptr [R13+0x40],0`) | `obj+0x80` |
| 5 | `"Filename"` — only kind ∈ {7,0xb} (`(kind-7) & ~4 == 0`, `0x141174959`…`0x141174964`) | `FileDb_ReadStringField` | `obj+0x10` |
| 6 | `"ElementCount"` int32 | FNV + `0x141174c21 CALL 0x14009c2d0`, `*piVar6==4` | count |
| 7 | `ElementCount ×` `"TemplateElement"` | `0x141175116 CALL 0x141175ac0` (write `0x141175169 CALL 0x1411753f0`) | `obj+0x30..0x38` |
| 8 | per manager `0x141175196 CALL qword ptr [RAX+0x30]` | virtual post-load | — |

`0x141175ac0` (one manager): `0x141175d96 CALL 0x14009c350`; `0x141175da5 LEA RDX,[0x145150ec8]` `"TemplateElement"`
(`0x141175daf CALL 0x140098f20` write tag); `"ElementType"` from immediates `0x6d656c45`/`0x54746e65`/`0x657079`,
`0x141176086 CALL 0x14009c2d0`; switch: 0 → `0x14117619b CALL 0x1411768f0(alloc(0xf8))` default manager; 1 → alloc(0x40)
vtable `PTR_FUN_145152610`; 2 → alloc(0x18) vtable `PTR_FUN_145152650`; 3 → `0x1411760f6 CALL 0x141176660(alloc(0x90))`;
4 → `0x1411760d8 CALL 0x141179560(alloc(0x90))`; body `0x1411761b2 CALL 0x14118c870`.

Template shape: `FileVersion` · `GameSessionManager { FileVersion · MapTemplate { Size, PlayableArea,
InitialPlayableArea, RandomlyPlacedThirdParties, Filename (kinds 7/0xb), ElementCount, TemplateElement × N {
ElementType, <manager fields> } } }`.

### 2.4 What the shipped island `gamedata.data` contains

**PROVEN (bytes)** — `gd_moderate_c_01.data` name table (last ≈5 KB, `≈0x27C9F00…0x27CB288`): `PlannedSettlements`,
`"/"`, `SessionSettings`, `GameSessionManager`, `HeightMap`, `SessionRandomManager`, `AreaManager`, `block`,
`VarMapData`, `SessionCoastManager`, `Data`, … attributes `m_XSize id mode bits SparseEnabled ByteCount val x
Direction …`; attribute table end: `HeightMap 0x8007 PlayableArea 0x8003 GlobalAmbientName 0x8002 FileVersion 0x8001`.
So: root chunk **is** `GameSessionManager` (id 3); its children are **manager names as tags** (`TerrainManager`,
`WorldManager`, `SessionSettings`, `AreaManagerData`, `GameObjectManager`, `ObjectGroups`, …); there is **no**
`MapTemplate`/`TemplateElement`/`ElementCount` layer; `PlayableArea`, `GlobalAmbientName`, `FileVersion` are
attributes (`0x8xxx`). The unresolved `vtable[0xa8]` walks `GameSessionManager/<ManagerName>/…`; §2.3 is the
template variant of the same family.

### 2.5 Manager type registry

**PROVEN** `0x1402a4d80` — `switch (u16 type)` allocating the manager and storing its own tag name in the object
(`puVar8[1] = "AreaFetchManager"; puVar8[2] = 0x10;`), so managers are written/read by name without a table. Literal →
name (lower bound; the 44-name island census is the upper bound):
`0x1450dca50` BlueprintManager, `0x1450dcbc0` CameraSequenceManager, `0x1450df420` MemorizeManager, `0x14507af50`
InputManager, `0x1450c9118` ShortcutManager, `0x1450948b0` GamepadActionManager, `0x14507ced8` EnvironmentManager,
`0x1450ca4a8` UnlockManager, `0x1450f8500` ParticipantUnlockManager, `0x145075fa0` CSlotManager, `0x145093738`
GameFileWatchManager, `0x1450f7248` FullscreenMovieQueueManager, `0x1450f84a0` ParticipantMessageManager,
`0x1450c8808` PreloadManager, `0x1450765f8` WeatherManager, `0x1450ca6a8` AreaEconomyDependencyManager, `0x1450cb000`
AreaFetchManager, `0x1450cb920` AreaPathManager, `0x1450cb6e0` AreaItemManager, `0x1450cb298` AreaIncidentManager,
`0x1450cb728` AreaLogisticManager, `0x1450cb740` AreaNeedUnlockManager, `0x1450f4b48` AreaWideNeedsManager,
`0x1450cb758` AreaMoneyManager, `0x1450cbe50` AreaProductDeltaManager, `0x1450cbf10` AreaRailwayManager, `0x1450f4928`
AreaResidenceConsumptionManager, `0x1450f4648` AreaRandomManager, `0x1450f4860` AreaSaturationTrackerManager,
`0x1450f4ad8` AreaTransporterManager, `0x14507b798` BlacklistManager, `0x14507b168` ActionsManager, `0x14509c240`
NewsManager, `0x1450c89e0` RewardsManager, `0x1450ca5e0` WebBrowserManager, `0x1450ddc10` HighlightManager,
`0x14509c380` AdManager, `0x1450755f0` SessionParticipantManager, `0x145076048` StreetOverlayManager.

### 2.6 `ObjectGroups` (read from `gamedata.data`)

2 occurrences in `gd_moderate_c_01.data`. **PROVEN** writer `0x140c2ae20`: `0x140c2ae5b CALL 0x140098f20` (tag literal
`0x14510d928` @ `0x140c2ae54`); per entry `FUN_14004ecc0(tmp,key)`, `0x140c2ae8e CALL 0x14009db90(param_1,
&DAT_14504cb43, tmp)` (one unnamed string element), `0x140c2ae9a CALL 0x140c36140` (group body). **PROVEN** reader
`0x140c35060` (mode != 0): `0x140c350a8 CALL 0x14004f950` (literal @ `0x140c3509c`), `0x140c350b6 CALL 0x1400b1f40`,
`0x140c350d6 CALL 0x14009c350`, `0x140c350f1 SHR RAX,0x1` (count = children `>> 1`: name + value per entry), per entry
`0x140c3512a CALL 0x14009db90`. Type `map<string, ObjectGroup>`; the `ObjectGroup` body (`FUN_140c36140`) **UNKNOWN**.

### 2.7 `Nuggets`, `Regions`, `NuggetsMasks`, `ObjectLabels`, `TerrainSettings`

| name | in `Anno1800.exe` | in `gd_moderate_c_01.data` | in `rd3d-moderate.data` | verdict |
|---|---|---|---|---|
| `Nuggets` | substring only (`NuggetsVertex` `0x1451e4be0`, `CNuggetsAPIImpl` `0x1451f6060`, "Passed Nuggets API…" `0x145498cb0`) and log category `"NUGGETS"` `0x145094500` | 0 | 0 | not a gamedata document |
| `Regions` | `0x1452d45e0` | 0 | 0 | a FileDb field of another document |
| `NuggetsMasks` / `ObjectLabels` / `TerrainSettings` | 0 hits | 0 | 0 | **NOT FOUND** (engine has `GameObjectLabelMap`) |

Scan: all initialised blocks (`SCANNED=403,488,768`) + byte scan of the 430,808,600-byte image + both samples.
`NUGGETS` log category PROVEN at `0x14033f155 CALL 0x140440d90` (same registrar as `SYSTEM`, `FILESYSTEM`, `ASSERTS`,
`RENDERER`, `PATHPLANNER`, `TEXTENGINE`, `SOUNDENGINE`); `nu::CNuggetsAPIImpl` (source text said `0x141f6060`, a typo
for the string `0x1451f6060`; `NuggetsAPIImpl.cpp`) is a render-engine array container. `Regions`: **PROVEN**
`0x142182ea0` reads a FileDb field `"Regions"` (`0x142182ee7 FUN_14008cbc0`, `0x142182f02 FUN_140077b40`); also
referenced by `FUN_142307040`, `FUN_14434c660`, `FUN_1584cf140`; none is a `gamedata.data` reader — owning document
**UNKNOWN**.

## 3. The PropGrid (`rd3d.data`) — complete layout

Source: `readers/READER-GAMEDATA.md` §6-§9. Render use of the instances: `ANNO1800-12-PROPS-RENDER.md`.

**PROVEN** `0x141efe3b0` (body `0x141efe3b0..0x141efed12`): `0x141efe40c MOV RAX,[0x145210010]` (`"PropGrid"`, 8 chars);
`0x141efe52a MOV RCX,-0x340d631b7bdddcdb` (FNV-1a64 basis `0xcbf29ce484222325`), `0x141efe550` FNV loop (`IMUL RCX,
0x100000001b3`), `0x141efe564 AND RDX,[R14+0x38]` (bucket), `0x141efe575` probe, `*(ushort*)(node+0x30)` = tag id, `-1`
→ return 1; read `0x141efe65b CALL 0x14009c350`; write `0x141efe678 CALL 0x140098f20`. Body (read mode):

* `0x141efe6e9` `FUN_14009ccc0(param_2,"FileNames")` (exists?, literal `0x1452103d8`), `0x141efe703`
  `FUN_14118d5b0(param_2,"FileNames", grid+0x18)`, `0x141efe70f LEA R8,[RBX+0x48]`, `0x141efe716 CALL 0x141f1f460`
  (`"Instances"`, literal `0x1452103e8`), `0x141efe71b` `>>6`, `0x141efe727 ADD dword ptr [R14+0x238],EAX` (session prop
  counter);
* else (legacy, no `FileNames`): `0x141efe73b CALL 0x141f2c2a0` (read `"Props"`, 0x58 stride), `0x141efe742 CALL
  0x141f2c420` (write), `0x141efe74e MOV RAX,0x2e8ba2e8ba2e8ba3` (÷0x58), `0x141efe769 ADD [R14+0x238]`;
* `0x141efe770 LEA RCX,[R14+0x220]` — append the grid to `session+0x220..+0x230`.

`PropGrid` object = 0x60 bytes (`FUN_1443d5968(0x60)` at `0x141efe689 MOV ECX,0x60` / `0x141efe68e`, pointer in `RBX` at
`0x141efe693`):

| offset | contents | proof |
|---|---|---|
| `+0x00/+0x08/+0x10` | `vector<Prop>` legacy, stride **0x58** | `0x141efe74e`; `FUN_141f2c2a0`/`FUN_141f2c420` |
| `+0x18/+0x20/+0x28` | `vector<std::string>` **`FileNames`**, stride **0x20** | `0x141efe703` |
| `+0x30/+0x38/+0x40` | third vector, untouched here | **UNKNOWN** |
| `+0x48/+0x50/+0x58` | `vector<Instance>` **`Instances`**, stride **0x40** | `0x141efe70f`, `0x141efe71b` |

`FileNames` — **PROVEN** `0x14118d5b0` generic string-array codec: read `0x14118d621 MOV EBP,dword ptr [RCX+0x28]` (child
count), `FUN_1400c8440(vec,count)`, `count × FileDb_ReadString`; write `FileDb_WriteTag`, count strings, 8-byte 0. UTF-16
`std::string`, stride 0x20 (`Rd3d.xml` declares `PropGrid/FileNames/None` as `Utf16`).

`Instances` — **PROVEN** `0x141f1f460`: `0x141f1f4a3 CALL 0x1400b1f40` + SelectChunk, `0x141f1f4db MOV EBX,dword ptr
[RCX + 0x28]` (count), resize stride 0x40, `0x141f1f533` loop `FUN_141f346e0`. `0x141f346e0`: `0x141f346ee LEA
RDX,[0x14504cb43]` (element tag `""`, anonymous), write `0x141f34737`, read `0x141f3470c FUN_140099350()`. Element layout
**PROVEN** `0x141f366e0`:

| offset | field | type | default when absent | instruction |
|---|---|---|---|---|
| `+0x00` | `Index` | int32 (type 4) | `0xffffffff` | `0x141f366f0 LEA RDX,[0x14510382c]`, R9D = -1 → `FUN_1400997c0` |
| `+0x04` | `Position` | 3 × float | `(0,0,0)` | `0x141f36705`, `0x141f3671f LEA RDX,[0x145050fa8]` → `FUN_14009a690` |
| `+0x10` | `Rotation` | 4 × float, quaternion | `(0,0,0,1)` | `0x141f3672e`, `0x141f36735 LEA RDX,[0x145102b20]` → `FUN_140df5ac0` |
| `+0x20` | `Scale` | 3 × float | `(0,0,0)` (`0x141f36745`/`0x141f36753` zero stores) | `0x141f36741`, `0x141f3675b LEA RDX,[0x145127b08]` |
| `+0x2c` | `Color` | 4 × float | `(1,1,1,1)` | `0x141f3676a` → `FUN_140df5bf0` (hardcodes `"Color"`: `0x140df5c05 LEA RDX,[0x14511f2f0]`), `0x141f36771` |
| `+0x3c` | `AdaptTerrainHeight` | 1 byte | `0` | `0x141f36776`, `0x141f3677d LEA RDX,[0x1451ea018]` → `FUN_140099a40` |

An element without `Scale` collapses the prop (default 0). **`Index` → `FileNames`**: written at save time by binary
search over the sorted `FileNames` (write path in `FUN_141efe3b0`: `0x141efea8d` mesh object `[RAX+0x30]`,
`0x141efea94`, `0x141efeaf2 LEA R12,[RDX+0x28]` descriptor string, `0x141efeaaa` Index = -1, `0x141efeab2`/`0x141efeabd`
Position, `0x141efeac4` Rotation, `0x141efead2`/`0x141efead8` Scale, `0x141efeadf` Color, `0x141efeae8`
AdaptTerrainHeight, `0x141efeb04 SAR RDI,0x5` (#FileNames), `0x141efeb10` binary search, `0x141efeb26 CALL 0x140054040`
(string compare), `0x141efeb6d`, `0x141efeb74 MOV dword ptr [R13],R14D`). On load `Index` is copied verbatim — not
validated or remapped. The descriptor reader `FUN_141f05280` reads `"MeshFileName"` (`0x145210458`, at `0x141f0542c` →
`FUN_140077c70(param_2,"MeshFileName", desc+0x48)`) plus `"VertexFormat"`, `"AlwaysVisible"`, `"Indestructible"`:
`FileNames[i]` → `.prp`/`.brp` descriptor → `MeshFileName` → `.rdm` (MeshFileName read PROVEN; the `FileNames[i]` →
descriptor step INFERRED).

Legacy `Props` (0x58), only when `FileNames` is absent — **PROVEN** `0x141f367a0`: `0x141f367b0 LEA RDX,[0x14504cd5c]` /
`0x141f367bc CALL 0x140051850` (empty default), `0x141f367ca LEA RDX,[0x145050f88]` `"FileName"` / `0x141f367d4 CALL
0x14009da60` → +0x00 string; `0x141f367f5`/`0x141f367fe`/`0x141f36808` Position +0x20; `0x141f3680d`/`0x141f36811`/
`0x141f3681b` Rotation +0x2c; `0x141f36831`/`0x141f3683a`/`0x141f36844` Scale +0x3c; `0x141f36849`/`0x141f3685a JMP
0x140df5bf0` Color +0x48. `0x20+0x0c+0x10+0x0c+0x10 = 0x58`.

**What feeds the renderer** — **PROVEN** `rd3d::CSession::ProcessResource` `0x141dbdec0`: `0x141dbe0d1 CALL 0x141dd6890`
(`CTerrainIsland::SerializeBinary(*(rbx+0xf8), rbx+0x20)`), `0x141dbe0f2 CALL 0x141e0dae0` (R8 = `*(rbx+0x100)`),
`0x141dbe10b CALL 0x141e0db60` (R8 = `*(rbx+0x108)`), `0x141dbe143` container `[RBX+0x110]` must exist, `0x141dbe160
CALL 0x141efce70` (pre-check), `0x141dbe16d MOV RAX,[0x1462d7748]`, `0x141dbe174 TEST byte ptr [RAX+0xe4],0x10` (render
feature bit), `0x141dbe17b JZ 0x141dbe195` (grid skipped when clear), `0x141dbe17d`/`0x141dbe181`, `0x141dbe188 CALL
0x141efe3b0`. Downstream (by string, consumer instruction **UNKNOWN**): `FUN_141f05280` (`MeshFileName`),
`FUN_141f03c00` (`"PropMeshVB"` `0x145210448`), `FUN_141f07da0` (`"cbProp"` `0x1452104f8`), `FUN_141f087a0`
(`"ENABLE_PROP_SHADOW_GPU_CULLING"`). Nothing in the `gamedata.data` chain touches the renderer.

**Viewer comparison** (2026-11-07):

| item | engine | viewer | difference |
|---|---|---|---|
| file / schema | `PropGrid` in `rd3d.data` → `FileNames`, `Instances` | `ReadPropGrid(rd3d)` — `IslandSceneLoader.cs:53,206`; `Rd3d.xml:6-12` | none |
| `FileNames` | UTF-16, sorted, raw | `Contents(document,"PropGrid/FileNames/None")` → UTF-16 → `Replace('\\','/')` | viewer normalises separators |
| element model | one 0x40 struct per element | parallel arrays per field, zipped | same bytes, different traversal |
| `Index` | int32, default -1 | `PropIndexSize` int32, default -1 (`IslandSceneLoader.cs:25,214`) | none; viewer keeps a bounds check + `RenderOmission` |
| `Scale` | default (0,0,0) | no default applied | absent-Scale collapse not modelled |
| `Color` / `AdaptTerrainHeight` | (1,1,1,1) / 0 | `Vector4.One` / false | none |
| legacy `Props` | read when `FileNames` absent (`0x141f2c2a0`) | **not read** | untested: the one sample uses `FileNames` |
| non-finite transforms | no engine validation (`0x141efeab2…`) | `IslandPropInstance` rejects non-finite scales | viewer-side safety check |

The viewer reads the manager tree via `GameDataTree.cs` (root `GameSessionManager/`).

## 4. The `rd3d.data` header reader (`rd3d::CTerrainIsland::SerializeBinary` `0x141dd6890`)

Source: `readers/READER-RD3D-HEADER.md` (2026-11-07). Method: `xref` on the `rd3d.data` literal and every chain
function, then a PyGhidra pass printing each field literal's `LEA RDX,[literal]` / `LEA R8,[dest]` / `CALL` triple;
bodies cross-read from `corpus\named.c` / `corpus\renderer.c` first. Catalogue entry: `ENGINE-READERS-CATALOG.md` §7.1.

### 4.0 Correction: `FUN_1411763e0` is a blob hand-off, not a header reader

`FUN_1411763e0` (`0x1411763e0`…`0x141176658`; formerly listed as "the `rd3d.data` header reader" in
`island/ISLAND-READER-CHAIN.md`) walks `*(this+0x30)…*(this+0x38)`, filters by `element->vtable[8]` ∈ {0,3,4}, casts with
`FUN_144997054`, tests `vtable[0x38]`, fetches the member with `FUN_1400927b0(out, element+0x18, L"rd3d.data", 0)` (wide
literal at `0x1411764b6`), submits `thunk_FUN_14f8ebe50(renderEngine, threadIdx, id, blobPtr, blobSize, *(byte*)(element
+0x38), threadId)` and notifies `param_3[7]->vtable[0x10]`. **PROVEN**: its only `CALL` is `0x141176358` in
`FUN_1411762d0`, whose only caller is `0x140730526` in `FUN_14072f8c0`. The other ref `0x159ae1844` (DATA) is `.pdata`
entry #48,987 (`BeginAddress`), not a vtable slot. Same correction for `ENGINE-PASS-INVENTORY.md:539` /
`ENGINE-PRIORITY.md:100` (3 data refs to `RegisterPass`): `0x159b2b8b4` is exception-table entry #74,255, so the real
count is 2. `FUN_140288470` (second `rd3d.data` hit) is the setter: copies the string to `this+0x90` and posts
session-create-terrain through `FUN_140288620` (per-thread `rd3d::CMessageQueue` at `*(*(DAT_1462d6d58+0x70) + tid*8)`,
vtable slots `+0x30` begin(opcode) / `+0x38` append / `+0x40` submit, fallback `FUN_141c626a0(DAT_1462d6d58, id, 0x10)`;
opcode is an argument, e.g. `0x76` in `rdgs::CRegrowManager::CutTree` `0x1408d59c0`, corpus `named.c:73694`); caller
`0x14072f611` in `FUN_14072f5c0`. Neither reads a header field. Command-stream detail: `ANNO1800-08-LOAD-SEQUENCE-STREAMING.md`.

### 4.1 The chain that reads the header

```
FUN_14072f8c0 (unidentified) 0x140730526 -> FUN_1411762d0 (posts create-terrain) -> 0x141176358 FUN_1411763e0 (blob) -> thunk_FUN_14f8ebe50
FUN_141dbeeb0 per-page island loader 0x141dbefac ┐
FUN_141dbdec0                        0x141dbe0d1 ┘
  └─ rd3d::CTerrainIsland::SerializeBinary 0x141dd6890 (5,073 bytes; log literal, TerrainIsland.cpp:0x1d4, corpus 317993)
       ├─ 0x141dd6f8d FUN_141c72510(island+0xa4, doc)     settings block  (FUN_1400997c0 / FUN_140099ae0 / FUN_140099a40 / FUN_140099720)
       ├─ 0x141dd6fd0 FUN_141de1aa0(island+0xf8, GridWidth, GridHeight, NodeSize, UnitScale)
       ├─ 0x141dd6fdf FUN_141de37e0(island+0xf8, doc)     "NodeSizeWS" + Levels -> FUN_141e16c00 -> FUN_141de0c00 per level
       ├─ 0x141dd7792 FUN_141dd0700(island+0x4c0, doc)    AllNormalMapLevels
       ├─ 0x141dd77ef FUN_141dd0700(island+0x5a0, doc)    TintMapLevels
       └─ 0x141dd78b5 FUN_141e13680(island+0x270, doc)    CoarseHeightMap
```

`FUN_141dbeeb0` is also the per-page loader (`/normalmaps/`, `/tintmaps/`, `.tmc`). **Direction** — PROVEN on
`FUN_1400997c0` (`0x1400997c0`…`0x140099853`): `0x1400997dd CMP byte ptr [RCX + 0x40],0x0`, `0x1400997e1 JZ 0x14009982c`
(write), `0x1400997fa CALL 0x1400b1f40`, `0x140099816 CALL 0x14009c2d0`, `0x140099820` type 4, `0x140099825 MOV EDI,[RAX
+ 0x8]`, `0x140099828 MOV dword ptr [RSI],EDI` (**the read**); write branch `0x14009982c` skip-if-default,
`0x14009983a CALL 0x140098e50`. `doc+0x40 == 0` = output (same branch calls `FileDb_WriteTag` `0x140098f20`, 8-byte TLV
header at `[doc+0x58][doc+0x70]`, and `FUN_1400987a0`); `!= 0` = input. A missing name / non-int node leaves the default
(`0x1400997d4 MOV EDI,R9D`). INFERRED: load uses the tree (read) branch, the only one that stores into the
`CTerrainIsland` fields.

### 4.2 Field table A — settings block (`CTerrainIsland + 0xa4`, `FUN_141c72510`)

PROVEN `0x141dd6f86 LEA RCX,[RDI + 0xa4]` / `0x141dd6f8d CALL 0x141c72510`. Children of `Terrain`; `FUN_1400997c0` int32
unless noted. Island offset = block offset + 0xa4 (field map tag-by-tag, PROVEN, last section of the source).

| # | element | type | block off | island off | literal | name LEA | dest LEA | read CALL |
|---|---|---|---|---|---|---|---|---|
| 1 | `GridWidth` | int32 | `+0x00` | +0xa4 | `0x14514c4e8` | `0x141c72540` | R8=RCX | `0x141c7254a` |
| 2 | `GridHeight` | int32 | `+0x04` | +0xa8 | `0x14514c4f8` (second copy of the string, undefined in Ghidra) | `0x141c72556` | `0x141c7254f` | `0x141c72560` |
| 3 | `NodeSize` | int32 | `+0x08` | +0xac | `0x1451e99d8` | `0x141c7256c` | `0x141c72565` | `0x141c72576` |
| 4 | `UnitScale` | **float** (`FUN_140099ae0`, default `0x141c72589 XORPS XMM3,XMM3`) | `+0x0c` | +0xb0 | `0x1451e9a18` | `0x141c7258f` | `0x141c7257b` | `0x141c72599` |
| 5 | `MaterialMapWidth` | int32 | `+0x10` | +0xb4 | `0x1451e9a00` | `0x141c72aaa` | not captured | `0x141c72ab4` |
| 6 | `MaterialMapHeight` | int32 | `+0x14` | +0xb8 | `0x1451e9a40` | `0x141c72ac0` | `0x141c72acf` | `0x141c72aca` |
| 7 | `MaterialIDBlockSize` | int32, **default 4** | `+0x18` | +0xbc | `0x1451e9a28` | `0x141c72ad9` | `0x141c72ae8` | `0x141c72ae3` |
| 8 | `TintMapWidth` | int32 | `+0x1c` | +0xc0 | `0x1451e9a68` | `0x141c72aef` | `0x141c72afe` | `0x141c72af9` |
| 9 | `TintMapHeight` | int32 | `+0x20` | +0xc4 | `0x1451e9a58` | `0x141c72b05` | `0x141c72b14` | `0x141c72b0f` |
| 10 | `GritMapWidth` | int32 | `+0x24` | +0xc8 | `0x1451e9a88` | `0x141c72b1b` | `0x141c72b2a` | `0x141c72b25` |
| 11 | `GritMapHeight` | int32 | `+0x28` | +0xcc | `0x1451e9a78` | `0x141c72b31` | `0x141c72b40` | `0x141c72b3b` |
| 12 | `PageSize` | int32 | `+0x2c` | +0xd0 | `0x1451e9aa8` | `0x141c72b47` | `0x141c72b56` | `0x141c72b51` |
| 13 | `TintPageSize` | int32 | `+0x30` | +0xd4 | `0x1451e9ab8` | `0x141c72b8c` | `0x141c72b9b` | `0x141c72b96` |
| 14 | `MinMeshLevel` | int32 (quadtree floor, `0x141de224d`) | `+0x34` | +0xd8 | `0x1451e9a98` | `0x141c72b5d` | `0x141c72b6c` | `0x141c72b67` |
| 15 | `MaxMeshLevel` | int32, **default 8** (ceiling, `0x141de2253`) | `+0x38` | +0xdc | `0x1451e9ac8` | `0x141c72b76` | `0x141c72b85` | `0x141c72b80` |
| 16 | `NodesPerMeshCluster` | int32 | `+0x3c` | +0xe0 | `0x1451e9af8` | `0x141c72ba2` | `0x141c72bb1` | `0x141c72bac` |
| 17 | `UsingSplitImageHeightMaps` | **bool** (`FUN_140099a40`; forces LOD floor 0, `0x141de2240`) | `+0x40` | +0xe4 | `0x1451e9ad8` | `0x141c72bb8` | `0x141c72bc7` | `0x141c72bc2` |
| 18 | `HeightPageBorderTexels` | int32 | `+0x44` | +0xe8 | `0x1451e9b28` | `0x141c72bce` | `0x141c72bdd` | `0x141c72bd8` |
| 19 | `Flags` | int32 | `+0x4c` | +0xf0 | `0x145050ffc` | `0x141c72be4` | `0x141c72bdd` | `0x141c72bee` (from instruction lengths) |

`+0x48` (island +0xec) untouched — **UNKNOWN**. `NodeSize` is an integer (`FUN_141de1aa0` `DIV` on the raw dword,
`renderer.c` 309783, arg loaded at `0x141dd6fb5`); `UnitScale` a float multiplier (`0x141dd6fa7 MOVSS XMM0,[RDI + 0xb0]`
→ `(float)GridWidth * UnitScale * 2 + 1`, corpus 318011–318014; `WorldSize = GridWidth * UnitScale`). The same 0x50-byte
block is copied from the render-message 0x84 payload by `CreateTerrainIslandPageTextures 0x141dd5f60` (`0x141dd5f8d MOVUPS
[RCX+0xa4],XMM0` and five more, through `+0xf3`). **Not header fields**: `+0x44…+0x58`, `+0x468/+0x46c/+0x470` (filled by
`CTerrainIsland_SetSubsurfaceFrom 0x141ddb400`, `0x141ddb62e/0x141ddb63f/0x141ddb650`, from page data), `+0x51c`,
`+0x528`, `+0x6a8`/`+0x6b0` (texture objects, `0x141ddba60`, `0x141ddbbf4/0x141ddbc1f`) — no header writer; the viewer
logs `RenderOmission` instead of computing `+0x51c`/`+0x528`.

### 4.3 Field table B — `Levels` (literal `0x1451f6bb4`, looked up at `0x141de384f`)

| field | type | offset | literal | name LEA | dest | read CALL |
|---|---|---|---|---|---|---|
| `Levels/None/NodeSizeWS` | int32 | level `+0x20` | `0x145201e60` | `0x141de19b4` | `param_1 + 4` | `0x141de19be` |
| `Levels/None/LevelSizeX` | int32 | level `+0x18` | `0x145201df0` | `0x141de1988` | `param_1 + 3` | `0x141de1992` |
| `Levels/None/LevelSizeZ` | int32 | level `+0x1c` | `0x145201e70` | `0x141de199e` | `param_1 + 0x1c` | `0x141de19a8` |
| `NodeSizeWS` (manager) | int32 | manager `+0x08` | `0x145201e60` | `0x141de380e` | `param_1 + 1` | `0x141de3818` |

Level stride `0x28` (writer `FUN_141de1aa0`, `renderer.c` 309830–309832, `lVar13 += 0x28` at 309881). Meaning (PROVEN):
`nodesX = GridWidth / NodeSize` (309783), `nodesZ = GridHeight / NodeSize` (309784), `NodeSizeWS = NodeSize * UnitScale`
(309786), level count = log2 table lookup + 1 (309792–309802: `*(int*)(&DAT_1451f5790 + idx*4) + 1`, `idx = (x*0x7c4acdd)
>> 27`; INFERRED `floor(log2(max(nodesX,nodesZ))) + 2`, table not read); per level sizes `(u+1)>>1` (ceil-halved),
`NodeSizeWS *= 2` (309877–309879). Per-level arrays sized `LevelSizeX * LevelSizeZ`: `MinYArray`
(`FUN_141e0f080`, 309645), `MaxYArray` (309646), `HasMeshArray` (`FUN_1402b66a0`, 309647) — a bitmap, 1 bit/node,
row-major, 32-bit word stride, bit from bit 26 of the node dword (309625–309633). Call addresses not captured.

Per-node serializer `FUN_141dde390` (record `0x30`): `HasMesh` bool, bit 26 of `+0x2c`, literal `0x145201da0`, PROVEN
`0x141ddeb5a LEA R8,[RBP + 0x77]` / `0x141ddeb5e` / `0x141ddeb68 CALL 0x140099a40`, folded at `0x141ddeb78`–`0x141ddeb8a`;
`MinY`/`MaxY` int16 default `-999` at `+0x28`/`+0x2a` (literals `0x145201db0`/`0x145201da8`, corpus 307775–307776);
`IndexCount`/`VertexCount` (`0x145201d90`, 307788–307789) gated on bit 26 clear; `BoxMin`/`BoxMax` fallback (307801,
307804). `node+0x2c` packing (307426–307431): bits 0–10 X, 11–21 Y, 22–25 level, 26 HasMesh. Callers `0x141e1fc8c`/
`0x141e1fcc2` in `FUN_141e1fc60`; owning document **not established**. Terrain node detail: `ANNO1800-09-TERRAIN-PAGES-MESH.md`.

### 4.4 Field table C — other `Terrain` children (inside `0x141dd6890`)

| element | type | dest | literal | name LEA | read site |
|---|---|---|---|---|---|
| `Terrain` | container | — | `0x145075338` | `0x141dd6b9b` | `0x141dd6b8c` SelectChunk; write `0x141dd6ba5` WriteTag |
| `Version` | int32, must be **2** | — | `0x145050318` | `0x141dd6be9` | `0x141dd6f79 CMP R14D,0x2` / `0x141dd6f7d JNZ 0x141dd7c2b` |
| `MaterialSetFileName` | UTF-16 | `+0x2b8` | `0x1452013d8` | `0x141dd7016` | `0x141dd7020` ReadStringField |
| `MaterialIDs2` | array | `+0x1c8` | `0x1452013c8` | `0x141dd7036` | `0x141dd7040 CALL FUN_1400978b0` |
| `MaterialAlphas2` | array | `+0x1e0` | `0x1452013b8` | `0x141dd704c` | `0x141dd7056` |
| `TintsMap` | 2-D map | `+0x1f8` | `0x1452013a8` | `0x141dd7065` | `0x141dd706f CALL FUN_141e0e820` |
| `GritMap2` | 2-D map | `+0x220` | `0x145201418` | `0x141dd707b` | `0x141dd708b FUN_140099350` → `FUN_141e27820` |
| `SlushMap` | 2-D map | `+0x248` | `0x145201408` | `0x141dd70e1` | `0x141dd70eb` |
| `ActiveMap` | array | `+0x298` | `0x1452013f8` | `0x141dd70f7` | `0x141dd7101 CALL FUN_1402b66a0` |
| `Tints` | array | → `+0x208` | `0x1452013ec` | `0x141dd7129` | `0x141dd713d CALL FUN_140245120` |
| `GritMap` | array | → `+0x230` | `0x145201460` | `0x141dd73b0` | `0x141dd73ba` |
| `AllNormalMapLevels` | page list | `+0x4c0` | `0x145201448` | `0x141dd7764` / `0x141dd7779` | `0x141dd7792 CALL FUN_141dd0700` |
| `TintMapLevels` | page list | `+0x5a0` | `0x145201438` | `0x141dd77c5` | `0x141dd77ef` |
| `CoarseHeightMap` | 2-D uint16 | `+0x270` | `0x145201428` | `0x141dd7887` / `0x141dd789c` | `0x141dd78b5 CALL FUN_141e13680` |

**`Version` gate (PROVEN, corrected 2026-11-07)**: `0x141dd6f73 CMP byte ptr [RSI + 0x40],0x0` / `0x141dd6f77 JZ` (write
skips), `0x141dd6f79 CMP R14D,0x2`, `0x141dd6f7d JNZ 0x141dd7c2b` (return false, `XOR AL,AL`). `0x141dd6baa MOV R14D,0x2`
seeds 2 only for the write arm; read overwrites at `0x141dd6ef5 MOV R14D,[RAX + 0x8]`; every failure arm writes R13D = 0
(`0x141dd6b68 XOR R13D,R13D`; `0x141dd6ecb` name missing, `0x141dd6ee3` lookup failed, `0x141dd6ef0` type != 4). So
`Version` is **required and must be exactly 2**.

Derived sizes (PROVEN, same function): `MaterialIDs2` count = `(MaterialMapWidth / MaterialIDBlockSize)^2` (corpus
317972–317974, `FUN_140096ac0(this+0x1c8, …)`), `MaterialAlphas2` = `MaterialMapWidth^2` (317975), `CoarseHeightMap` dims
`(int)(GridWidth*UnitScale)*2+1` × `(int)(GridHeight*UnitScale)*2+1` (318011–318014, stored `this+0x270/+0x274` at
318053–318054), sample `round(Height * DAT_14550de70)` at `x*DAT_14550d700` (318075–318085). Materials:
`ANNO1800-10-TERRAIN-MATERIALS-BAKE-TINT.md`.

### 4.5 Aside: `CEngineSettings+0x90` squared distances (belongs to `ANNO1800-17-GRAPHICS-SETTINGS.md`)

`FUN_141c72190` fills one 22-float tier record at `CEngineSettings+0x90` and squares: `ViewDistance` `+0x90`→`+0x94`
(`0x141c723e2`/`0x141c723e7 MULSS`/`0x141c723eb`), `ObjectViewDistance` `+0x98`→`+0x9c` (`0x141c723f1`/`0x141c723f7`/
`0x141c723fb`), `ClusterStartDistance` `+0xa0`→`+0xa4` (`0x141c72401`/`0x141c72407`/`0x141c7240b`), `ClusterViewDistance`
`+0xa8`→`+0xac` (`0x141c72411`/`0x141c72415`/`0x141c72419`), `LOD0..LOD4` `+0xc0..+0xd0`→`+0xd4..+0xe4`
(`0x141c7241f`…`0x141c72469`). Read sites `0x141c721b8`, `0x141c721cb`, `0x141c721de`, `0x141c721f4`, `0x141c72207`,
`0x141c7221a`, `0x141c7222d`, `0x141c72240`, `0x141c72252`. Not squared: `+0xb4` `DClusterCacheSizeFactor`, `+0xb8`
`MinimumObjectSizeInPixels`, `+0xbc` `PropFadeDistanceMultiplier`. Gate `0x141c723d5 CMP byte ptr [RDI + 0x91],0x0` /
`0x141c723dc JZ 0x141c7246f`; `+0x91` is the **read/write direction** (`FUN_140090960`: `== 0` → `FUN_14008b120` writes
the name via stream `doc+0x138`, `FUN_14008bb90` formats with `FUN_140050d00(&str, DAT_14504cbd0, …)`; `!= 0` →
`FUN_1443f3c8c` strtod), so the squares are recomputed **on every load**, for all five tiers (`FUN_141c352e0`,
`0x141c35339 MOV R12D,0x5`, call `0x141c35416`). Consumers read squares: `0x141da6dbf MOVSS XMM6,[RAX+0x9c]` /
`0x141da6dc7 DIVSS XMM6,[RAX+0xbc]`; `0x141e50380` (vs `+0xd4` and `+0x9c`, `fVar7 - 10000.0`). Island path does not
touch the singleton `DAT_1462bc5e8`. Constructor `FUN_141c720f0` (from `FUN_141c34cd0`, called `0x141c3f810` in
`rd3d::CRenderEngine::Create` `0x141c3f7b0`) writes consistent pairs: `800.0f`/`640000.0f` (`0x44480000`/`0x491c4000`),
`800`/`640000`, `200`/`40000`, `800`/`640000`, LOD `20/60/140/200/400` with squares `400/3600/19600/40000/160000`
(`renderer.c` 65311–65332). Scan: all **144** refs to `0x1462bc5e8`, 14-instruction windows, 17 store-shaped hits all
elsewhere. ⇒ the "stale-square quirk" in `engine/ENGINE-GRAPHICS-SETTINGS.md` §4 is wrong (§C).

### 4.6 Viewer vs engine (2026-11-07)

Viewer `src\IslandEditor.Viewer\Terrain\Terrain.cs` `TerrainHeader.Read` (lines 292-340) reads `GridWidth`, `GridHeight`,
`NodeSize`, `PageSize`, `NodesPerMeshCluster`, `UnitScale`, `MinMeshLevel`, `TintPageSize`, `HeightPageBorderTexels`,
every `Terrain/Levels/None` `LevelSizeX`/`LevelSizeZ`/`NodeSizeWS`, then `Terrain/Levels/None/HasMeshArray/bits`.

| # | difference | engine evidence |
|---|---|---|
| 1 | no `Version` check | `0x141dd6f79` |
| 2 | `MaxMeshLevel` not read (default 8) | `0x141c72b76`, `0x141c72b80` |
| 3 | `UsingSplitImageHeightMaps` not read | `0x141c72bb8`, `0x141c72bc2` |
| 4 | `Flags` not read | `0x141c72be4` |
| 5 | `MaterialMapWidth/Height`, `TintMapWidth/Height`, `GritMapWidth/Height` unused; material map sized from its own block (`TerrainMaterialMap.cs:18,26,103`); size cross-check not reproduced | `0x141c72aaa`…`0x141c72b3b` |
| 6 | `TintsMap`, `GritMap`, `SlushMap`, `ActiveMap`, `Tints` not read; `MaterialSetFileName`, `MaterialIDs2`, `MaterialAlphas2`, `GritMap2`, `CoarseHeightMap` read (`TerrainMaterialColors.cs:211-217`, `PropTerrainHeight.cs:49`) | §4.4 |
| 7 | per-node `HasMesh` collapsed to `bits[i].Any(!=0)` | `0x141ddeb68` |
| 8 | `Levels` matched by literal path `Terrain/Levels/None`; engine iterates positionally | `0x141de384f`, `0x141e16c00` |
| 9 | `LevelSizeX/Z` trusted as stored; engine also derives them | corpus 309783–309878 |
| — | agreement: `NodeSize` int / `UnitScale` float (`0x141c72576` vs `0x141c72599`), nine names and paths, `Terrain` container `0x145075338` | |

Scans: 45 field names `xref` (whole image), 13 chain functions, 144 singleton refs, full disassembly of `FUN_1400997c0`,
`FUN_141c72510` head, `FUN_141c72190` tail. Not performed: emulation; a `.text` scan for `MULSS`→`MOVSS` outside the
windows.

## 5. Code defaults and required fields

Source: `readers/READER-CODE-DEFAULTS.md` (2026-11-08; Capstone via `tools\annore\re\exe_bytes.py`, no Ghidra). It
extends `READER-ISLAND-RULES.md` §1.1–§1.3 (now §6) and wins for the fields it covers.

### 5.0 What a default is

Typed helpers take the substitute as an argument and store it before the lookup:

| kind | helper | default from |
|---|---|---|
| int32 | `0x1400997c0` (`mov edi, r9d` at `0x1400997d4`) | `r9d` |
| int16 | `0x140099860` (`movzx ebp, r9w` at `0x140099874`) | `r9w` |
| bool | `0x140099a40` (`movzx edi, r9b` at `0x140099a54`) | `r9b` |
| byte (tag 1) | `0x1400999a0` (`movzx ebp, r9b` at `0x1400999b4`) | `r9b` — `Rotation90` |
| float | `0x140099ae0` (`movaps xmm6, xmm3` at `0x140099af9`) | `xmm3` |
| utf-16 string | `0x14009da60` (`mov rdi, r9` at `0x14009da7a`) | `r9` → `std::wstring` |
| vector3 | `0x14009a690` (`mov rdi, r9` at `0x14009a6bb`) | `r9` → 3 floats |
| quaternion / rgba | `0x140df5ac0` / `0x140df5bf0` | built in (0,0,0,1) / (1,1,1,1) |

int32 read arm: `0x1400997dd`/`0x1400997e1` direction, `0x14009980b cmp ebx, -1` / `0x14009980e` not found, `0x140099820`
/ `0x140099823` wrong tag, `0x140099825` read, `0x140099828` store value-or-default.

**The writer omits a field equal to its default**: int32 `0x14009982c cmp r9d, dword ptr [r8]` / `0x14009982f je
0x14009983f`; float has no compare (`0x140099c10`/`0x140099c17 jne 0x140099ae0`: always written); vector3
`0x14009adf3/0x14009ae01/0x14009ae10` ucomiss x/y/z, `0x14009ae17 je 0x14009ae27`; string `0x14009db44` → `0x140054040`
(UTF-16 strcmp), `0x14009db4f`/`0x14009db51 je 0x14009db72`. Consequences: absence = "equals the code default", not 0
and not an error; a default is invisible in the data (`MaxMeshLevel` 8 is omitted everywhere; 98 islands omit
`MaterialSetFileName`); a viewer that substitutes must still print `RenderOmission` + address. Exception: `Terrain/Version`.

### 5.1 `Terrain/Version` — required, exactly 2

`0x141dd6baa mov r14d, 2` (writer value, always written `0x141dd6f5b`); `0x141dd6b68 xor r13d, r13d`; `0x141dd6b7b cmp
r15d, -1` / `0x141dd6b7f je 0x141dd7c27` (no `Terrain` chunk → success, empty island); `0x141dd6b8c call 0x14009c350`;
`0x141dd6ec6`/`0x141dd6ec9`/`0x141dd6ecb` not found → 0; `0x141dd6eeb`/`0x141dd6eee`/`0x141dd6ef0` wrong type → 0;
`0x141dd6ef5` read; `0x141dd6f73`–`0x141dd6f7d` → `0x141dd7c2b xor al, al` (same failure return as every abort in
`0x141dd6890`). Data: 301/301 islands load (`SequenceCore --island-audit`, 301 audited, 0 failed) ⇒ all carry 2.

### 5.2 Header numeric defaults (`ReadRd3dHeader 0x141c72510`, `+0xNN` from `island+0xa4`)

| field | dst | default | proof |
|---|---|---:|---|
| `GridWidth` / `GridHeight` / `NodeSize` | `+0x00/+0x04/+0x08` | 0 | `0x141c7253a`/`0x141c72553`/`0x141c72569 xor r9d,r9d` |
| `UnitScale` | `+0x0c` | **0.0f** | `0x141c72589 xorps xmm3,xmm3` → `0x141c72599 call 0x140099ae0` |
| `MaterialMapWidth` / `MaterialMapHeight` | `+0x10/+0x14` | 0 | `0x141c72aa7` / `0x141c72abd` |
| `MaterialIDBlockSize` | `+0x18` | **4** | `0x141c72ad3 mov r9d,4` → `0x141c72ae3` |
| `TintMapWidth/Height`, `GritMapWidth/Height` | `+0x1c..+0x28` | 0 | `0x141c72aec`, `0x141c72b02`, `0x141c72b18`, `0x141c72b2e` |
| `PageSize` | `+0x2c` | 0 | `0x141c72b44` |
| `MinMeshLevel` | `+0x34` | 0 | `0x141c72b5a` |
| `MaxMeshLevel` | `+0x38` | **8** | `0x141c72b70 mov r9d,8` → `0x141c72b80` |
| `TintPageSize` | `+0x30` | 0 | `0x141c72b89` |
| `NodesPerMeshCluster` | `+0x3c` | 0 | `0x141c72b9f` |
| `UsingSplitImageHeightMaps` | `+0x40` | false | `0x141c72bb5` → `0x141c72bc2 call 0x140099a40` |
| `HeightPageBorderTexels` | `+0x44` | 0 | `0x141c72bcb` |
| `Flags` | `+0x4c` | 0 | `0x141c72be1` → `0x141c72bee` |

Consumers and survivability:

| field | consumer | absent behaviour |
|---|---|---|
| `MaterialIDBlockSize` | `0x141dd7854 div dword ptr [rdi + 0xbc]` in `0x141dd784a`–`0x141dd786c` | **4 is load-bearing** (0 would divide by zero) |
| `MaxMeshLevel` | `0x141de2253 mov eax,[rbx + 0xdc]` | ceiling 8, survivable |
| `MinMeshLevel` | `0x141de224d mov ecx,[rbx + 0xd8]` | floor 0, survivable but below the finest shipped mesh level (L0/L1 are empty placeholders) |
| `NodesPerMeshCluster` | `0x141de2de1 mov ecx,[r10 + 0xe0]`, `0x141de2e00`/`0x141de2e13 div ecx`; also `0x141de2f51`/`0x141de2f71` | **0 is fatal** (`#DE`); viewer: `NOT FOUND`, refuse |
| `HeightPageBorderTexels` | `0x141dda521 mov eax,[r14 + 0xe8]` → 5th arg of `0x141dd4610`; `0x141dd46a1`, `0x141dd46a8 add eax,eax`, `0x141dd46aa`, `0x141dd46ac` | 0 → page = `PageSize` not `PageSize + 2·8`; `0x141dd46b4 test al, 3` still passes for 512; must be printed |
| `TintPageSize` | `TerrainHeader.TintPageWorld` (`PageSize · 2^level · UnitScale`); exe consumer not traced | 0 → zero tint-page span |
| `UnitScale` | `0x141dd79e5 movss xmm1,[rdi + 0xb0]`, `0x141dd79f6 cvtsi2ss`, `0x141dd79fb mulss`, `0x141dd7a04 lea r15d,[rax*2+1]`; `0x141dda52b` | 0 → every extent 1; no guard among 155 `+0xb0` hits (20 `movss`) in `0x141dc0000–0x141e40000` |
| `UsingSplitImageHeightMaps` | `0x141de223e cmp byte ptr [rbx + 0xe4], 0` | false → forced-LOD path not taken |
| `Flags` | **not traced** | 0 (§O) |

### 5.3 `CoarseHeightMap` — absent is regenerated

Read `0x141dd78b5 call 0x141e13680` (width `+0x270`, height `+0x274`, count `+0x278`, data `+0x280`). `0x141dd78f4 cmp
dword ptr [rdi + 0x278], 0` / `0x141dd78fb jne 0x141dd7c00`; `0x141dd79e5` UnitScale, `0x141dd79ed` GridWidth,
`0x141dd79f6`, `0x141dd79fb`, `0x141dd79ff cvttss2si` (**trunc**), `0x141dd7a04` width = `2·trunc(GridWidth·UnitScale)+1`,
`0x141dd7a0c..0x141dd7a23` height; fill `0x141dd7ba0..0x141dd7bf6`: `0x141dd8a00(island,x,z)` → `0x141dd7bc6 mulss xmm0,
256.0`, `0x141dd7bcb`, `0x141dd7be5 mov word ptr [rax + rcx*2], dx`. `0x141dd8a00` samples ±1 texel (`0x141dd8a6d`,
`0x141dd8ac5`, `0x141dd8b11` → `call 0x141dd7df0`); stored `trunc(world · 256)`; `0x14550de70` = `256.0` (`exe_bytes.py
--f32`). Wrong size: `0x141dd7a2b cmp r15d,[rdi+0x270]` / `0x141dd7a32 jne 0x141dd7a41` → resize, copy `min(old,new)`
(`0x141dd7a7a`–`0x141dd7afb`), silent. Data: present 301/301, sizes `2·worldSize+1`.

`MinY`/`MaxY` (`FUN_141dde390`): `0x141ddeb25 mov r12d, 0xfffffc19` (-999), `0x141ddeb2b`, `0x141ddeb2e lea r8,[r14 +
0x28]`, `0x141ddeb32` `"MinY"` (`0x145201db0`), `0x141ddeb3c call 0x140099860`, `0x141ddeb41`, `0x141ddeb44`, `0x141ddeb48`
`"MaxY"` (`0x145201da8`), `0x141ddeb52`; `0x141ddec16 cmp word ptr [r14 + 0x28], r12w` / `0x141ddec1b jne 0x141ddeca8`;
`0x141ddec4e`, `0x141ddec56` `"BoxMin"` (`0x1451eca04`), `0x141ddec60 call 0x14009a690`, `0x141ddec7c` `"BoxMax"`,
`0x141ddec86`, `0x141ddec8b cvttss2si` (MinY = trunc(BoxMin.y)), `0x141ddec90`, `0x141ddec9a call 0x14499c1dc` (**ceilf**),
`0x141ddec9f`, `0x141ddeca3` (MaxY = ceilf(BoxMax.y)). Read arm only (`0x141ddec0b cmp byte ptr [r13 + 0x40], 0`); box
defaults zero (`0x141ddec30`/`0x141ddec38`) ⇒ no bounds and no box → 0/0. -999 is a sentinel, never a height
(`TerrainHeader.cs:24-26`; matched on 372,736 nodes of 5 islands).

### 5.4 `TintsMap` / `GritMap2` / `SlushMap` — strides and fallbacks are code

| map | element | stride proof | count proof |
|---|---:|---|---|
| `TintsMap` (`+0x1f8`) | 8 B (4 words) | `0x141e277d1 and r8d, 0xfffffff8`; consumer `0x141dd724d mov rdx,[rax + rcx*8]` | `0x141e277f1`/`0x141e277f3 imul`/`0x141e277f6` |
| `SlushMap` (`+0x248`) | 8 B (4 words) | helper `0x141e27330` (via `0x141e0e820` → `0x14f9a0f50`); consumer `0x141dd7647` | same |
| `GritMap2` (`+0x220`) | 16 B (8 words) | `0x141e27b45 shr rdx, 4` after `0x141e27b30`/`0x141e27b32 test al,0xf` (non-multiple of 16 → `0x141e27b36` empty); `0x141e27f80 and r8d, 0xfffffff0`; consumer `0x141dd745f add rcx,rcx` + `0x141dd7469 movups` | `0x141e27f9a..0x141e27fa7` |

So 8/4/4 words are reader strides (viewer `GameProfiles.cs:23`, `Rd3dBlockMapFormat("GritMap2", 8)`, `("SlushMap", 4)`,
`("TintsMap", 4)` — correct, source = these instructions). Fallbacks, read arm only (`0x141dd7106 cmp byte ptr [rsi +
0x40], 0` / `0x141dd710a je 0x141dd7591`):
- `TintsMap` absent (`0x141dd7110 cmp dword ptr [rdi + 0x200], 0`) → read `Tints` (`0x141dd713d call 0x140245120`,
  `0x1452013ec`); expected count `(TintMapWidth >> 2) · (TintMapHeight >> 2)` (`0x141dd7187`, `0x141dd718d shr ebx,2`,
  `0x141dd7190`/`0x141dd7197`, `0x141dd71a2 imul`) — one palette entry per 4×4 blocks; mismatch repaired (`0x141dd71b5` /
  `jne 0x141dd7351`, rebuild `0x141dd71cd`–`0x141dd72fe`).
- `GritMap2` absent (`0x141dd7387 cmp dword ptr [rdi + 0x228], 0`) → read `GritMap` (`0x141dd73ba`, `0x145201460`), widen to
  16 B, second qword 0 (`0x141dd7550 mov qword ptr [r8 + rdx + 8], r13`).
- `SlushMap` absent (`0x141dd7591 cmp dword ptr [rdi + 0x250], 0`) → all-zero map at `GritMap2` dims (`0x141dd759e`,
  `0x141dd75a5`, fill `0x141dd7710`, count `0x141dd767f`–`0x141dd768c`).

Both absent → empty map (legal; viewer `TerrainGritMap` reports "did not decode"). **Short payload not detected**: count
forced to w·h (`0x141e277f6`/`0x141e27fa7`) without a length compare — viewer must check `payload / stride == w·h` (§O).

### 5.5 `MaterialSetFileName` — default is a UTF-16 literal

`0x141dd6ffb lea rdx,[rip + 0x341e70e]` → `0x1451f5710`; `0x141dd7002`; `0x141dd7006 call 0x140051850` (`std::wstring`
ctor, terminator scan `0x1400518a3`); `0x141dd700c lea r8,[rdi + 0x2b8]`; `0x141dd7013 mov r9, rax`; `0x141dd7016 lea
rdx,[rip + 0x342a3bb]`; `0x141dd7020 call 0x14009da60`. `0x1451f5710` = UTF-16LE `data/config/engine/material_sets/terra_01.xml`
(45 chars + NUL, `64 00 61 00 74 00 61 00 2f 00 ...`). Data: **203/301** declare it; **98** do not = 94 `moderate_*`, 2
`campaign_moderate_*`, 2 `community_*` (same split as `AUDIT-MATERIALS.md:228`, `AUDIT-MATERIALS.md:121`,
`ISLAND-DATA-AUDIT.md:21`). Label it `engine default (0x1451f5710)`.

### 5.6 `UnitScale` — `0.03125` is data, 0.0 the code default

Present 301/301, `0.03125` on all (CSV column `unitScale`, one distinct value `0.0313` at 4 decimals; decoded
`moderate_3rdparty06_01` prints `0.03125`). Floats are always written, so presence alone does not prove ≠ default. Never
type 0.03125 into the viewer; absent → `NOT FOUND`.

### 5.7 Template element and prop-instance defaults

`.a7tinfo` `MapTemplate/TemplateElement/Element`: `0x141177cf7 xor r9d,r9d`, `0x141177cfa` `"Locked"` (`0x14506b5f0`),
`0x141177d04 call 0x140099a40` (false); `0x141177d4d mov r9b, 4`, `0x141177d53` `"Rotation90"` (`0x145151158`),
`0x141177d5d call 0x1400999a0` (default **4**). Both 1-byte (`0x140099a01 cmp dword ptr [rax], 1` /
`0x140099aa1`; `0x140099a0a mov byte ptr [rdi], al`) — corrects `READER-ISLAND-XPATHS.md:95` (int32) (§C). 4 is outside
the shipped 0..3 (`SESSION-AUDIT-maps.md:154`); consumer treatment **not established** — never fold `4 & 3`.

`PropGrid/Instances/None` (`0x141f366e0`): `0x141f366f0` Index, `0x141f366f7 mov r9d, 0xffffffff`, `0x141f36700`;
`0x141f36709..0x141f36729` Position 12 zero bytes; `0x141f36735` Rotation; `0x141f36745..0x141f36765` Scale zero;
`0x141f36771` Color; `0x141f3677a`, `0x141f3677d`, `0x141f36791 jmp 0x140099a40` AdaptTerrainHeight false. Rotation absent →
`0x140df5b34`/`0x140df5b36`/`0x140df5b3c mov dword ptr [rdi+0xc], 0x3f800000` = identity; Color absent →
`0x140df5c6f`–`0x140df5c83` four × `0x3f800000`. Position/Scale omitted when (0,0,0) (`0x14009adee`–`0x14009ae17`);
Rotation/Color always written (`0x140df5b53` / `0x140df5c9a`). Scale 0 cannot occur on a well-formed document
(`ISLAND-DATA-AUDIT.md:345`: 287/301 islands, 2,181,668 values, ≈0.83..1.1). No `Flags` on a prop instance.

### 5.8 Population scan

`SequenceCore --island-audit "<game>" <csv>` → `islands 301  audited 301  with findings 1  failed 0` (the finding: the
`data/sessions/_benchmark/...` fixture lacks `Terrain/MinMeshLevel` and `Terrain/Levels/None/HasMeshArray`).

| field | value / presence | population | source |
|---|---|---|---|
| `Terrain/Version` | 2 | 301/301 | load argument |
| `Terrain/UnitScale` | 0.03125 | 301/301 | CSV `unitScale` |
| `Terrain/MinMeshLevel` | 2 | 300/301 (+benchmark) | CSV `minMeshLevel`, `missingFields` |
| `Terrain/MaxMeshLevel` | absent ⇒ 8 | 0/100 present | `--doc-tree` + omit rule |
| `Terrain/NodesPerMeshCluster` | 32 | 301/301 | CSV `nodesPerMeshCluster` |
| `Terrain/TintPageSize` | 512 | 301/301 | CSV `tintPageSize` |
| `Terrain/HeightPageBorderTexels` | 8 | 301/301 | CSV `heightPageBorderTexels` |
| `Terrain/MaterialSetFileName` | present | 203/301 | CSV `materialSetFileName` |
| `Terrain/CoarseHeightMap` | `2·world+1` | 301/301 | CSV `coarseWidth`/`coarseHeight` (`IslandGeometryAudit.cs:317,321`) |
| `TintsMap`, `GritMap2`, `SlushMap` | present | 100/100 (name scan) | decoded `rd3d.data` |
| prop `AdaptTerrainHeight` | true | 258/301 islands, 384,173 records | `ISLAND-DATA-AUDIT.md:340` |
| `.a7tinfo` `Rotation90` | 0..3 | 4/71 templates, 27 values | `SESSION-AUDIT-maps.md:154` |

Independent name scan (`RdaConsole filedb` → XML, header-indented `    <FieldName>`), **n = 100 of 301** (stopped at 100):
`MaxMeshLevel` 0/100 (matches the port audit `18-PORT-RULES.md:340`, "lost on all 301"); `MinMeshLevel`, `TintsMap`,
`GritMap2`, `SlushMap`, `CoarseHeightMap`, `HeightPageBorderTexels`, `NodesPerMeshCluster`, `TintPageSize`,
`UsingSplitImageHeightMaps` 100/100; `MaterialSetFileName` 83/100 (`dlc01`–`dlc03` slice). `Flags`/`Version` excluded
(also nested under `Levels/None`).

### 5.9 What the viewer must print

Default in use → `RenderOmission` with field + address (e.g. `RenderOmission terrain header MaxMeshLevel: absent, engine
default 8 (0x141c72b70)`); `Version` absent/≠2 → `NOT FOUND`, refuse; `NodesPerMeshCluster` absent → refuse; `UnitScale`
absent/0 → `NOT FOUND`; `CoarseHeightMap` absent → regenerate by the engine rule and say so, never a 1×1 map; empty map
after fallbacks → `RenderOmission`; MinY/MaxY -999 → box substitution; `MaterialSetFileName` absent → `engine default
(0x1451f5710)`; prop `Scale` absent → print, never 1; `Rotation90` 4 → `engine default 4 (0x141177d4d)`. Viewer status
2026-11-08: `Version` and the -999 marker are applied in `TerrainHeader` and `TerrainBuilder.Header`; other rows not
re-audited. Reproduce: `python tools\annore\re\exe_bytes.py $exe 0x141c72ad3 0x141c72b70 0x141c72b5a 0x141c72b9f
0x141c72bcb 0x141c72589 --disasm 3`; `--f32` on `0x14550de70`; `RdaConsole filedb … moderate_3rdparty06_01.a7m`.

## 6. Island reader rules and the XPath catalogue

Sources: `readers/READER-ISLAND-RULES.md` and `readers/READER-ISLAND-XPATHS.md` (both 2026-11-07, capstone at image
base `0x140000000`, Ghidra not started). RULES supersedes the parts of READER-RD3D-HEADER it contradicts (listed in §C).

### 6.1 Name lookup — no schema table

Every field is a runtime **FNV‑1a‑64** hash of its name (`0x141dd68d1 MOVABS 0xcbf29ce484222325`, `0x141dd6a6b MOVABS
0x100000001b3`), bucket `hash & doc[0x38]` (`0x141dd6a94`), chain at `doc[0x20]` (`0x141dd6a9e`), `memcmp`
(`0x141dd6ada CALL 0x1443d8d00`), 16-bit id at `node+0x30` (`0x141dd6b0c`). Missing/wrong type → call-site default,
except `Version`. Type tags: `1` bool (`0x140099aa1`), `4` 4-byte scalar int/float raw bits (`0x140099820`,
`0x140099bdd`), `8` 8-byte scalar (`0x140099b61`), `0x10` 16-byte rect (`0x140926e18`); strings and arrays have no
assertion. `LevelSizeX/Z` use accessor `FUN_140099720` (`0x140099780 CMP [rax],4`), not `FUN_1400997c0`
(`0x141de1992`, `0x141de19a8`).

LOD ladder (`FUN_141de0c00`): level-manager `NodeSizeWS` (`manager+8`, `0x141de380e`) is read **before** `Levels`; per
level `HasMeshArray`, `MaxYArray`, `MinYArray` are read **before** `LevelSizeX`/`LevelSizeZ`/`NodeSizeWS`
(`0x141de17b3`–`0x141de19be`) — never size the arrays from the stored sizes.

### 6.2 XPath catalogue — `rd3d.data` (root `Terrain`)

Header fields and `Terrain` children: §4.2 / §4.4 / §5.2 (all `Terrain/<name>`; `Terrain/Version` **REJECT** unless 2,
`0x141dd6ef5`). Additional paths:

| XPath | type | absent → | engine site |
|---|---|---|---|
| `Terrain/AllNormalMapLevels/Levels/None/Flags` | bitmap | empty | `0x141dd7792` |
| `Terrain/AllNormalMapLevels/Levels/None/HasMeshArray` | bitmap | empty | `FUN_141de0c00` |
| `Terrain/AllNormalMapLevels/Levels/None/MinYArray` / `MaxYArray` | int16[] | empty | `0x141de17b3` / `0x141de17c6` |
| `Terrain/TintMapLevels/Levels/None/Flags` / `HasMeshArray` / `MinYArray` / `MaxYArray` | as above | empty | `0x141dd77ef`, `FUN_141de0c00` |
| `Terrain/Levels/None/LevelSizeX` / `LevelSizeZ` / `NodeSizeWS` | int32 | 0 | `0x141de1992` / `0x141de19a8` / `0x141de19be` |
| `Terrain/Levels/None/Nodes` | records | empty | `0x141de0ee0` → `FUN_141dde390` |
| `Terrain/CoarseHeightMap/width` / `height` / `map` | int32 / int32 / int16[] | 0 / 0 / empty | `0x141e136ba` / `0x141e136d7` / `0x141e136f7` |

Derived checks: `MaterialIDs2 = (MaterialMapWidth/MaterialIDBlockSize)²`, `MaterialAlphas2 = MaterialMapWidth²`,
`CoarseHeightMap = (GridWorld·2+1)²`. A 117→1800 port must rewrite `MaterialMapWidth` to satisfy them
(`ANNO1800-24-PORT-1800-117.md`).

### 6.3 `.a7minfo` — bundle with payload member `mapinfo.info`

Resolver `.a7m` → `.a7minfo` (`0x141171137`/`0x141171169`), member `mapinfo.info` (`0x1411711d1`), FileDB open
(`0x14117122b`). Gates: open failure (`0x1411712b8`), blob < 4 bytes (`0x1411712c5`), trailer marker `-3`
(`0x140099164`). **No version gate.** `.a7minfo` absent is tolerated and the world becomes **1024×1024**
(`0x1407328d7 MOV dword [rsp+0x50],0x400` / `0x1407328df … 0x400`). `MapSource`/`SourceMap` (read by the viewer) do
**not** exist in the exe: 0 ASCII and 0 UTF-16 occurrences in the 430 MB image.

| XPath | type | absent → | engine site |
|---|---|---|---|
| `MapSize` | 8-byte (2×int32), `0x14025d4e2 CMP [rax],8` | 0 → session 1024×1024 | `0x14025d4e2`; `0x1407328d7` |
| `DefaultSessionGUID` | int32 | 0 | `0x1411709d1` |
| `ActiveMapGrid/x` / `y` / `bits` | int32 / int32 / bytes | grid skipped | `0x141170c8f` |
| `ActiveMapRect` | 16-byte rect | 0-rect | `0x141170cc8` |
| `ObjectMetaInfo/SlotObjects` | container | skipped | `0x141170fe4` |
| `Version/VersionList/None/FileTypeName` | string | optional | `0x1411921ff` |
| `Version/VersionList/None/FileVersion` | int32 | optional | `0x14117075e` |

### 6.4 `.a7tinfo` — session map template

| XPath | type | absent → | engine site |
|---|---|---|---|
| `FileVersion` | int32 | — | `0x1411745e5` |
| `MapTemplate/Size` | 2×int32 (X `+8`, Y `+0xc`) | — | `0x14117b5f1`/`0x14117b5fa` |
| `MapTemplate/PlayableArea` / `InitialPlayableArea` | rect | — | `0x141174901` / `0x141174914` |
| `MapTemplate/RandomlyPlacedThirdParties` | bool | — | `0x14117493d` |
| `MapTemplate/Filename` | string | — | `0x14117497f` |
| `MapTemplate/TemplateElement/Element/Type` | int | dispatch (`0x14118c8aa CALL [rax+0x10]`) | `0x14118ca06` |
| `…/Element/Difficulty` | int | — | `0x14118ca22` |
| `…/Element/MapFilePath` | string | empty | `0x141177d2b` |
| `…/Element/Position` | 2×int32 | 0 | `0x141177cee` |
| `…/Element/Locked` | bool (1 byte) | false | `0x141177d04` |
| `…/Element/Rotation90` | 1 byte (XPATHS said int32; corrected §5.7) | 4 | `0x141177d5d` |
| `…/Element/IslandLabel` | container | skipped | `0x141177e1d` |
| `…/RandomIslandConfig/FertilityGuids` / `RandomizeFertilities` / `MineSlotMapping` | array / bool / map | empty / false / empty | `0x141176e9e` / `0x141176eb8` / `0x141176ed5` |

### 6.5 `gamedata.data` paths the viewer reads (engine sites not located)

`GameSessionManager/TerrainManager/WorldSize` (2×int32; the second is the extent), `GameSessionManager/WorldManager/Water`
and `GameSessionManager/WorldManager/RiverGrid` (`x`,`y`,`bits`), `GameSessionManager/SessionSettings/GlobalAmbientName`,
`GameSessionManager/SessionSettings/VegetationPropSetName`, `AreaManagerData/AreaObjectManager/GameObject/objects`
(guid, `Variation`, …), `DynamicVariation/ConfigFilename` (per-placement direct config).

### 6.6 Registration — four routes (dispatch by the template element's `Type`, not a pool name)

1. **Explicit**: `.a7tinfo` `MapTemplate/TemplateElement/Element/MapFilePath` (`0x141177d2b`) — no pool, region or
   difficulty.
2. **Template slot with a candidate pool**: `RandomIslandConfig` (`0x1411771f9`) supplies placement + `FertilityGuids` +
   `RandomizeFertilities` + `MineSlotMapping`.
3. **`RandomIsland` asset**: `FilePath` + `IslandRegion`/`IslandType`/`IslandDifficulty`/`IslandSubRegion`
   (`0x1423583e0` ff.), weighted by `RandomAssets`/`SpawnProbability` (`0x142357b53` ff.). Region/Type/Difficulty filter
   the pool, never the file.
4. **Scenario**: `ScenarioBaseAssetGUID` / `DeletedBaseAssetGUID` GUID-set resolution (`0x142034350`) — selects a base
   asset, not an island file.

The literal `RandomIsland` (`0x1452ae210`) is not a lookup key (0 RIP-relative, 0 qword, 0 RVA-dword, 0 FNV‑1a‑64 refs);
route 3 is reached by class/vtable. An island file named by none of these is **not selectable**.

### 6.7 Load order — route-dependent

- **Template route**: `.a7tinfo` (`0x14073282c`) → map generation (`0x14072fb11`) → `gamedata.data` (`0x14073020b`) →
  `rd3d.data` (`0x140730526` → `FUN_1411762d0`) → header/levels/pages (`0x141dd6f8d` → `0x141de37e0` → `0x141dd0700`).
  `.a7minfo` is not read before `rd3d.data` on this route.
- **Load route**: asset GUID resolve (`0x14073284d`) → `.a7minfo`/`mapinfo.info` (`0x1407328ce`) → world size applied
  (`0x140732902`) → `gamedata.data` (`0x140732960`) → terrain post + island object (`0x140732983`).

First gate that can abort: `rd3d.data` `Version` (`0x141dd6f79`); the tolerated-absent `MapSize` is the one that silently
changes the world. Full boot/session order: `ANNO1800-08-LOAD-SEQUENCE-STREAMING.md`.

Fields the viewer's reader does not read (2026-11-07): `Version` gate, `MaxMeshLevel`, `UsingSplitImageHeightMaps`,
`Flags`, `MaterialMapWidth/Height`, `TintMapWidth/Height`, `GritMapWidth/Height`, level-manager `NodeSizeWS`, `TintsMap`,
`GritMap`, `SlushMap`, `ActiveMap`, `Tints`, per-node `Nodes`, the two derived count checks; `TerrainHeader.Read` agrees
on the other 13 fields. (Viewer state moved since — §9 and `ENGINE-READERS-CATALOG.md` §8.)

## 7. File-reference fields and implicit loads (2026-11-24)

Sources: `readers/ENGINE-REFERENCE-FIELDS-2026-11-24.md`, `readers/ENGINE-IMPLICIT-LOADS-2026-11-24.md`.

### 7.1 Which fields are file references

`FUN_14009da60` = `FileDb_ReadStringField`; `FUN_140099f60`, `FUN_1400b17a0` numeric/other variants. Census
occurrences: `Meshes/map/None/GroundObjects/None/FileName` 7,105; `Config/LowPolyData/TextureSets/None/DiffTexFileName`
3,745, `GlossTexFileName` 3,561, `MetalTexFileName` 3,036; `Prop/LowPolyData/TextureSets/None/DiffTexFileName` (Gloss/
Metal) 606 / 459 / 458; `PropGrid/FileNames` (and `/None`) 602 / 574; `Terrain/MaterialSetFileName` 406;
`EffectFile/Shaders/None/PrecompiledBinaryFileName` 96.

- **`FUN_141cd51d0`** LowPolyData texture-set reader: `DiffTexFileName` (`0x1451ec808`) → `+0x00`, `GlossTexFileName`
  (`0x1451ec868`) → `+0x20`, `MetalTexFileName` (`0x1451ec850`) → `+0x40`, `MinUV` (`0x1451ec884`) / `MaxUV`
  (`0x1451ec87c`) via `FUN_140099f60`; then `"DiffAlphaData"` looked up in an FNV-1a 64 map. CONFIRMED independently:
  `tools/annore/field_types.py` finds `0x141cd5221` → `0x14009da60` (UTF-16).
- **`FUN_141e0ed00`** / **`FUN_141e162e0`** — `GroundObjects` (`0x145201db8`) via `FUN_14004f950`, `FUN_1400b1f40`,
  `FUN_14009c350`, then `FUN_141e117d0` / `FUN_141e24f50` / `FUN_141e22cb0` read the ground-object meshes.
- `FUN_141dd6890` reads `MaterialSetFileName` (`0x1452013d8`, LEA `0x141dd7016`).

Material slots — `FUN_141cd5d10` branches on `param_2[1]`: mode 0 `DIFFUSE_ENABLED` (`0x1451eac70`) + `cModelDiffTex`
(`0x1451ea598`) → `+0x00`, `NORMAL_ENABLED` (`0x1451ec8f0`) + `cModelNormalTex` (`0x1451ec8e0`) → `+0x20`,
`METALLIC_TEX_ENABLED` (`0x1451ec918`) + `cModelMetallicTex` (`0x1451ec900`) → `+0x40`; mode 1 `cPropDiffuseTex`
(`0x1451ec948`) → `+0x00`. Pairs CONFIRMED at `0x141cd5d4a`/`0x141cd5d5b` call `0x141cd5d7b` and following calls to
`FUN_141cd6000` (flag lookup `FUN_141ecca20`, empty name when bool `+0x20` is 0). Only caller `FUN_141cd9050`
("Unexpected material index {} in '{}'"). **3,948 shipped `.prp` materials name `cPropDiffuseTex` with no
`DIFFUSE_ENABLED`** (flag in 10 `.prp`), so the loader records `DisabledByFlag` (9,915 references) and still follows the
texture. The proposed rule set (only `*FileName` + gated `c*Tex`, never by `data/` shape) was **not adopted**: it drops
`cHeightMap` (2,622), `cSeparateAOTex` (8,438), cloth / wind-ripple textures, `MovieTexPath`, `TexturePath`; no
over-following observed (`.a7me` only), `Terrain/TintMapLevels/BaseTextureData/{map,width,height}` is never followed.

`guid`: first verdict INFERRED (schema + 4-byte size; 285 `GUID\0` VAs × string/vector/chunk APIs = 0 hits; census
fields `Objects/None/GUID`, `Streets/None/GUID`, `GameSessionManager/CameraSequenceManager/Sequence/Asset/GUID`).
**CONFIRMED** later for `Objects/None/GUID`: `0x140ab200e LEA RDX,[0x1450580ec "GUID"]`, `0x140ab200b XOR R9D,R9D`,
`0x140ab2018 CALL 0x140099720` in `FUN_140ab1fa0` (Objects serializer, also `InternalID`/`ParentID`); int readers
`0x140099720`, `0x1400997c0`, `0x140708c60` had been missed. Lowercase AreaManagerData `guid` stays INFERRED (§C).

### 7.2 Implicit loads — UTF-16 naming templates

| template | VA | used by | shipped shape |
|---|---|---|---|
| `/_gamedata/` | `0x145150e20` | `FUN_141177b00` (`0x141177b54`), `FUN_141dd96a0` (`0x141dd9705`) | `<island folder>/_gamedata/<island name>/…` |
| `/gamemapimage.png` | `0x145150df8` | `FUN_141177b00` (`0x141177bfa`) | `…/_gamedata/<island>/gamemapimage.png` |
| `/meshes/` | `0x145201d60` | `FUN_141ddcd00` (`0x141ddcd73`), `FUN_141ddc8f0` (`0x141ddcf86`) | `…/meshes/<level>/…` |
| `%ls%d/%d%s%d.tmc` | `0x145201d38` | `FUN_141ddc8f0` (`0x141ddc98b`), `FUN_141dde0f0`, `FUN_141dde370` | `…/meshes/<level>/<x>x<y>.tmc` |
| `.a7m` / `.a7minfo` | `0x145150d18` / `0x145150d28` | `FUN_1411710e0` (`0x141171137`/`0x141171169`), `FUN_141188cf0` | `<island>.a7m` → `.a7minfo` |

`FUN_141177b00` (0x1a3 bytes): `FUN_1400883d0` base from island `+0x40`, `FUN_140088a30`, `FUN_140088700`,
`FUN_140051850(buf,&UNK_145150e20)`, `FUN_14004e610`, `FUN_14004e7f0`, append `&UNK_145150df8` length `0x11`. Examples:
`data/sessions/islands/pool/moderate/moderate_l_01/_gamedata/moderate_l_01/meshes/0/0x0.tmc`, `…/meshes/0/1x0.tmc`,
`data/dlc01/sessions/islands/pool/moderate_3rdparty06_01/_gamedata/moderate_3rdparty06_01/gamemapimage.png`.
**Correction**: `FUN_141ddc8f0` runs on island destroy (releaser); the page requester is `FUN_141dde030` (also
`0x141dde330` in `ANNO1800-ENGINE-FILE-LOADERS-2026-11-24.md`). Whole-level rule (CONFIRMED, `0x141ddcdf7`–`0x141ddce27`):
whole when `(int)(NodeSize · 2^L · UnitScale + 0.5) ≥ 128` (`CMP EAX,0x80`, 0.5 = `0x3F000000`) or last level; else
streamed. `moderate_l_01`: 7/8/9 whole, 0–6 streamed; 136/136 islands: 302 whole-level pages, 948 streamed levels.
**NOT FOUND**: `mapimage.png`, `activemapimage.png` have no literal — follow explicit references only.

## 8. Bundle data coverage — files and fields (2026-11-24, current viewer state)

Source: `readers/ANNO1800-ISLAND-DATA-COVERAGE-2026-11-24.md` (it superseded `READER-REACH` §1/§3 island rows,
`READER-ISLAND-XPATHS` §1/§4, `READER-GAMEDATA` §3.2/§7; `audit/READER-UNREAD-2026-11-10.md` / `READER-UNREAD-FORMATS.md`
cover asset families, not bundle members, and stay valid → `ANNO1800-22-UNREAD-FORMATS-SOUND.md`).

Method: `SequenceCore --island-files <game>` (442,067 files; 258 island folders; 301 `.a7minfo`; 394 `gamedata.data`, 301
`rd3d.data` members); `--dump-island` (moderate_c_01, colony01_l_01, colony02_l_01, colony03_a01_01);
`--island-data-audit <game> <csv>` **301/301 bundles, 0 failed** (gamedata 297 paths, rd3d 111 paths,
`%TEMP%\claude\cov\paths-*.tsv`); object census XPath over `d_moderate_c_01\bundle\gamedata.xml`, `//objects/None/*`,
**1 island, 6,365 objects** (sample); consumers by string search of `src/**/*.cs` and `*.Schemas.*.xml` (source level,
not a frame diff). `--island-data-audit` stops at `AreaManagerData/None/Data` (2.9–1,206 KB per island).

### 8.1 Files per island

| file | count (moderate_c_01) | reader (src) | rendered |
|---|---:|---|---|
| `<name>.a7m` (RDA bundle) | 1 | `Formats/Archive/RdaFileSystem*`, `Sequence/IslandSceneLoader.cs` | container |
| ` ├ rd3d.data` (`Terrain`, `PropGrid`, `WaterInfos`, `WaterFlow`) | 1 | `Formats/FileDb/FileDbDocument.cs` + `Anno1800Island.Rd3d.xml` | yes |
| ` └ gamedata.data` (`GameSessionManager`) | 1 | same + `Anno1800Island.GameData.xml`; `Sequence/AreaObjectPlacement.cs` | partly |
| `<name>.a7minfo` (`mapinfo.info`) | 1 | `Core/Models/IslandMetadata.cs`, `ActiveMapGridMaskCodec.cs`, `IslandInfo.xml` | metadata/mask |
| `_gamedata/<name>/meshes/<L>/<x>x<y>.tmc` | 775 | `Core/Data/MeshPage.cs`, `Viewer/Terrain/TerrainBuilder.MeshPages.cs` | yes |
| `_gamedata/<name>/normalmaps/<L>/<x>x<y>.ctt` | 1,787 | `Formats/FileDb/HeightPageTerrain.cs`, `Viewer/Terrain/TerrainHeightPages*.cs` | yes |
| `_gamedata/<name>/tintmaps/<L>/<x>x<y>.dds` | 2,933 | `Sequence/IslandTintPageSet.cs`, `Viewer/Terrain/TintAtlas.cs` | yes |
| other families in island folders | 0 | "families inside island folders that are not READ: 0" | — |
| `.mem_bnk` (`data/dlc06/sessions/islands/membnks/`, 5) | — | none (sound) | no |
| `.a7t/.a7te/.a7tinfo` (93 each) | — | session templates | n/a |

No `.a7me`, map image or separate water grid inside island folders; water grids are FileDB members (`WaterInfos`/
`WaterFlow`, `WorldManager/Water`, `RiverGrid`).

### 8.2 Fields — class **a** reaches rendering / **b** parsed, no consumer / **c** not parsed

`rd3d.data`: header `Terrain/{GridWidth,GridHeight,UnitScale,NodeSize,NodeSizeWS,PageSize,MinMeshLevel,NodesPerMeshCluster,HeightPageBorderTexels,UsingSplitImageHeightMaps,TintPageSize,TintMapWidth/Height,MaterialMapWidth/Height,MaterialIDBlockSize}`
300–301 **a** (`DefaultSequence.cs`, `Viewer/Terrain/TerrainHeader.cs`); `MaterialIDs2`/`MaterialAlphas2`/
`MaterialSetFileName` (203) **a** (`Core/Data/TerrainMaterialMap.cs`); `CoarseHeightMap` **a** (`Core/Data/CoarseHeightMap.cs`);
`Terrain/Levels/None/{LevelSizeX/Z,NodeSizeWS,HasMeshArray,MinYArray,MaxYArray}` 300 **a** (`TerrainNodeSelection.cs`,
`TerrainMesh.cs`); `TintMapLevels`/`AllNormalMapLevels` (`BaseTextureData`, `Levels/None/Flags`) **a** sizes / **b** bitmaps
(`IslandGeometryAudit.cs:89-90`); `GritMap2`, `SlushMap` **a** (`Viewer/Terrain/TerrainGritMap.cs`); `TintsMap` **b**;
`GritMapWidth/Height` **c**; `Terrain/ActiveMap` (`x`,`y`,`bits`) **b**; `Terrain/Flags` (values 5/9/10) on **3** islands **b**;
`Terrain/Version`, `Levels/None/Version` **b**; legacy `Terrain/Levels/None/Nodes/None/{HasMesh,MinY,MaxY,l,x,z}` on **1**
island **c**; `PropGrid/FileNames`, `Instances/None/{Index,…}` 287 islands (2,181,668 inst.) **a** (`IslandSceneLoader.cs:354`,
`PropModels.PlacementLoad.cs:382`, `Program.Vegetation.cs`); `WaterInfos`, `WaterFlow` **a** (`Dx12Viewer.Water.cs:257,615`).

`gamedata.data`: `TerrainManager/HeightMap`, `WorldSize` **b** (cross-check `IslandGeometryAudit.cs:330`);
`SessionSettings/GlobalAmbientName` 301 **a** (`AmbientWater.cs`, `AmbientSettings.cs`); `VegetationPropSetName` 240 **a**
(`PropModels.cs`); `TimeOfDay` 28 **a** (`SkyPass.cs`); `PlayableArea` 301 (all `0,0,0,0`) **b**; `HasAirGrid`,
`WorldManager/AirBlockerGrid` 27 **b**; `AreaManagerData/None/Data` **a** partly; `WorldManager/Water`/`RiverGrid` **b**
(parsed `IslandWater.cs:38-53`); `WorldManager/StreetMap/{StreetID,VarMapData,V2_VarMapData}` 301/179/121 **b** (values on
13/23); `WorldManager/EnvironmentGrid/EnvironmentGRid`, `RegrowManager/TreeMap`, `AreaIDs` **b**;
`IrrigationManager/m_StaticTileGrid` 155 **b**; `SessionCameraManager/EditorSavedCameraStates/None/{View/From,Direction,At,Up,Projection/FOV,NearClip,FarClip}`
301×10 **b**; `CameraSequenceManager/*` 50, `SeasonManager/*` 94 **b**; `AnimalManager/{HerdGrid,HerdAreas/*}` 301/166 b/c;
`SpawnAreaPoints/*` **b**; `SessionSoundManager/AmbientMoodGrid/*` **c**; other managers **c**.

GameObject fields (`objects/None`, moderate_c_01, 6,365 objects):

| field | objects | class | example | consumer |
|---|---:|---|---|---|
| `guid`, `ID`, `Position`, `ObjectFolderID` | 6,365 | a | — | `AreaObjectPlacement.cs` |
| `Mesh/Orientation` | 6,365 | a | `0 -0.70710677 -0 -0.70710677` ×1,830 | `IslandPlacementAssets.cs:249`, `WaterfallScene.cs` |
| `Direction` | 5,806 | a (fallback yaw) | `4.712389` ×2,333 | `IslandPlacementAssets.cs:255` |
| `Mesh/Scale` | 526 | a | `4.3275604` | `IslandPlacementAssets.cs:244` |
| `Variation` | 1,582 | a | `1` ×715 | `IslandPlacementAssets.cs:70` |
| `Mesh/DyeColorDetail` | 6,347 | a | `255 255 255 255` | `IslandPlacementAssets.cs:544` |
| `River/{WaterColor,RenderOrder,RenderFlags}`, `BezierPath/*`, `CoastLine` | 22 / 79 / 3 | a | `RenderOrder 16` | `IslandWater.cs`, `RiverFlowMap.cs` |
| `Mesh/DyeColor` | 64 | c | `-1` ×59, `-1052689`, `-4144960` | — |
| `Mesh/Flags/flags` | 6,364 | c | `1` ×6,361, `3` ×3 | — |
| `Mesh/SequenceData/{CurrentSequenceID,IdleSequenceID}` | 169 | c (`FileDbSchemaSet.cs:17`) | `1000` ×83, `3000` ×12, `0` ×73 | — (now gated, §11) |
| `Mesh/SequenceData/CurrentSequenceStartTime`, `Dirty` | 6,365 / 17 | c | — | — |
| `FeedbackController/{CurrentSequence,OverrideSequence,SequenceStartTime}` | 5,403 | c | `-1` ×5,403 | — |
| `QuestObject/{QuestIDs,ObjectWasVisible,OverwriteVisualParticipant}` | 596 (1,192 rows) | c | — | — |
| `ParticipantID/id` | 6,365 | c | `8` ×6,364, `15` ×1 | — |
| `BirdFlock/{AreaExtents,AnimalCount}`, `Herd/AnimalCount` | 21 / 11 | c | `10 2 10` | — |
| `RandomMapObject` | 112 | c | — | — |
| `Building`, `Blocking`, `Selection`, `Infolayer`, `SoundEmitter`, `AmbientMoodProvider`, `Pausable`, `Walking` | 2–6,093 | c | — | — |

Changes vs 2026-11-10/11: `Mesh/Orientation`/`Mesh/Scale`/`DyeColorDetail` now read (transform `S·R·T`);
`PropGrid/Instances/Color` reaches `PaletteColor`; `SlushMap`/`GritMap2` consumed; `RiverGrid`/`WorldManager/Water`
parsed only; legacy `Nodes` present on 1 island, unparsed.

Ranked unused (impact × population) — all engine read sites **NOT FOUND** unless noted: 1 `SequenceData`
`CurrentSequenceID`/`IdleSequenceID`; 2 `Mesh/DyeColor`; 3 `Mesh/Flags/flags`; 4 `QuestObject/*`; 5 `ParticipantID/id`;
6 `Terrain/ActiveMap` (`x=16..96`, `0x141dd7101`); 7 `StreetMap/StreetID` + `VarMapData` (`data 771`); 8 `RiverGrid`,
`WorldManager/Water`; 9 `EditorSavedCameraStates` (`FOV 0.79279`, `NearClip 0.5`); 10 `Terrain/Flags` (`0x141c72bee`);
11 `BirdFlock`/`Herd`/`HerdAreas`; 12 `FeedbackController/*`; 13 `RegrowManager/TreeMap`; 14 `SeasonManager/*`
(`AddedTime`); 15 legacy `Nodes` (`MinY -8`). Lower: `AreaIDs`, `EnvironmentGrid`, `AirBlockerGrid`, `PlayableArea`,
`CameraSequenceManager`, `TintsMap`, `Flags` bitmaps. Next action: extend `IslandDataAudit` to descend
`AreaManagerData/None/Data`; locate read sites with `ghidra.ps1 find SequenceData|DyeColor|QuestObject` (§Z).

**`Mesh/DyeColor` + `Mesh/Flags` read site (CONFIRMED, 2026-11-28).** `FUN_141067810` is the object
gamedata read/write for these fields: it hashes the 5-byte `Flags` key with FNV-1a64 and looks it up in the
field map (value ushort at `node+0x30`); `DyeColor` (`0x1451440c8`) is read/written as a 4-byte value at
`0x141067ea4` (`FUN_1400b1cc0` read / `FUN_140098f20` write). `SequenceData`, `QuestObject` and
`ParticipantID` are not in this function.

**`Mesh/SequenceData` container (2026-11-28).** `FUN_1410af0c0` reads the `SequenceData` tag
(`0x1451440a8`) and calls `FUN_14106a1c0`; that body builds `CurrentSequenceSpeed` / `IdleSequenceSpeed`
strings and looks them up in the object's FNV-1a64 field map (floats at the block). The IDs are read in the
same body: `CurrentSequenceID` tag `0x145144078` at `0x14106a1f1`, `IdleSequenceID` tag `0x145144168` at
`0x14106a770` (`FUN_140099720`). The `SequenceData` read site is no longer MISSING.

**`QuestObject/QuestIDs` reader (2026-11-28).** `FUN_140e03e00` reads the `QuestIDs` chunk (tag
`0x145127c20`), count `field+0x28`, each element **4 bytes** (a quest ID); the writer is `0x140e04768`.
`ObjectWasVisible` has **no valid code site**: the earlier `0x140d94c2e` hit is the **rel32 operand of a
`JMP`** (`0x140d94c2c E9 …`), a RIP-relative scanner false positive; the string is data-only in the
examined code. `OverwriteVisualParticipant` has a **read site** `0x140d94c67`: it sets `RDX=tag`, `RCX=RDI`, target
`R12+0x10`, `R9D=-1`, then tail-calls `JMP 0x140238070` — the same generic field reader used for
`ParticipantID` (`0x14021acf3`). `ObjectWasVisible` remains without a valid code site.

**`ParticipantID` read site (2026-11-28).** `0x14021acf3` in `FUN_14021abe0` calls
`FUN_140238070(param_2, tag 0x14506ed10, param_1 + 8, 0xffffffff)`: the field is read into the object at
`+8` (int). The containing function is the large object/session serializer; `ObjectWasVisible` /
`OverwriteVisualParticipant` remain write-side only.

## 9. Bundle partial-read audit (2026-11-10) and reader reach (2026-11-11)

Source: `audit/READER-BUNDLE-2026-11-10.md` (Anno 1800 retail `maindata`, 301 bundles; measuring tool
`tools/BundleCensus/` — `Program.cs`, `BezierDetail.cs`, `Rd3dCensus.cs`, `MinInfoCensus.cs`, `MemberCensus.cs`, decoding
with the project's `FileDbDocument` + `FileDbXmlConverter` and reading the reader's view through
`GameDataTree.StaticPlacements` / `IslandWater` / `IslandCatalog`). Viewer line numbers are as of 2026-11-10; several
gaps were closed later (§8).

### 9.0 Runs

| run | result |
|---|---|
| `SequenceCore --island-audit` | 301: **300 PASS, 1 FINDING, 0 failed** |
| `--island-data-audit` | 301 bundles, 0 failed, 297 / 111 paths |
| `--water-audit` | 301 read, all four grids on 301/301 |
| `BundleCensus --members` | 301/301 exactly `gamedata.data + rd3d.data` |
| `BundleCensus` objects/Bezier | 0 failed; 93,195 objects file = 93,195 reader |
| `--bezier` | 3,125 curves / 29,150 points; 10 owners |
| `--rd3d` | 111 paths, **1,462,127,919 B** |
| `--info` | 301 `.a7minfo`, 0 unreadable, 12 fields |

The finding is the fixture `data/sessions/_benchmark/islands/benchmark_island/benchmark_island.a7m` (`MinMeshLevel`,
`HasMeshArray` absent → 0; the only island with `Terrain/Levels/None/Nodes`, 136,539 node records, and without
`MinYArray`/`MaxYArray`). **There is no partial island.** Evidence: `%TEMP%\opencode\bundle-audit\{island-audit-1800.csv,
islands.csv, paths-gamedata.tsv, paths-rd3d.tsv, water-audit-1800.log}`, `census-all\{objects-*.tsv, bezier-*.tsv,
islands-objects.csv}`, `bezier\{bezier-owners.tsv, bezier-islands.csv}`, `rd3d\rd3d-blocks.tsv`, `info\a7minfo-fields.tsv`,
`members\bundle-members.csv`. One `--dump-island` end to end (`moderate_l_01_river_01`: 2 members, 603 pages, 522 tint
textures, 645.8 MB); a 301-island dump would write 194 GB.

Container: the reader reads exactly the two names (`IslandSceneLoader.cs:41-42`, `IslandDump.cs:56-80`); the 93 extra
archive-wide `gamedata.data` are the 93 `.a7t` session worlds (`island-files-1800.csv`, `IslandFileAudit.cs:144`).

### 9.1 `gamedata.data` objects

`AreaManagerData/None/Data/Content/AreaObjectManager/<container>/objects/None`: `GameObject` 254 islands / 57,757;
`EditorObject` 238 / 14,260; `Prop` 35 / 21,178; total **281 islands** (20 none), **93,195**. The reader walks every
container (`GameDataTree.cs:93-97`; only-`GameObject` was the earlier behaviour, `:90-92`) — water paths are
`EditorObject` children (`CoastLine` 369/369, `Lake` 6/6, `River` 521/536). 279 distinct names, 376 relative paths; the
`AreaObjectDataNode` tree (`GameDataTree.cs:130-134`) matches for all 279.

`AreaObjectPlacement` (`AreaObjectPlacement.cs:9-23`) projects 14 fields: `guid` 93,195 → `Guid` (`GameDataTree.cs:112`,
`IslandAssetIndex.cs:202-212`, `IslandPlacementAssets.cs:75-102`); `ID` not consumed; `ObjectFolderID` 268 / 61,511
(`:113`); `Position` (`:114`, `IslandPlacementAssets.cs:448`) with `Prop/Position` override 49 / 21,804; `Direction` 273 /
79,290 (scalar yaw, `IslandPlacementAssets.cs:454-457`); `Variation` 259 / 47,840 (`:116-117`, `IslandAssetIndex.cs:250-257`);
`SkinGuid` (`:118`, "not resolved" `IslandAssetIndex.cs:206-208`); `Mesh/Scale` 259 / 24,009 (`:120`, `:482`);
`Mesh/Orientation` 71,391 (`:121`, `:498`); `Prop/{Position,Rotation,Scale,Color}` overrides (`:114,120,121,122`);
`Mesh/DyeColorDetail` 228 / 30,612 (`:123`, `:513-514`); `DynamicVariation/ConfigFilename` 2 (`:125`, `:102`). Carried, not
read: `ParticipantID/id` 92,211 (984 none); `Selection/Detected`, `Blocking`, `QuestObject`, `QuestIDs`, `Mesh/Conditions`
(45-245 islands, 9,347-37,019); `SoundEmitter` 161 / 34,518; `Building`, `Residence7`, `ProductionState`, `Factory7` 179 /
18,305; `Mesh/Flags`, `Mesh/Flags/flags`, `Prop/RenderFlags`, `River/RenderFlags` (281/281/26/80; 71,391/71,360/5,464/306);
`River/RenderOrder` (76, 350); `Prop/DisablePropGridHandling` (29, 11,754); `BezierPath/Path/...` 167 / 3,125;
`River`/`Lake`/`CoastLine` + `River/WaterColor` 114/6/159 (536/6/369, +515 colour) — printed, not drawn;
`ItemContainer/KamikazeDecal` 7 / 21 (the only `Decal` name; decal placements are `effects/decals` configs, 35 on 3
islands, `docs/audit/PLACEMENT-SCAN-2026-11-08.md`); `Infolayer/Icons`, `AmbientMoodProvider`, `SaturationTracker`,
`FeedbackController`, `Upgrade*`, `AttachObject`, `Walking`, `AreaExtents`. **No cloth node** (substring `cloth` → 0 of
279). `QuestObject/ObjectWasVisible`/`OverwriteVisualParticipant` are quest state, not scene visibility.

### 9.2 `rd3d.data` per block (111 paths, 1,462,127,919 B)

Read (2026-11-10; refs `IslandSceneLoader.ReadHeader` `:157-176`, `ReadMaterialMap` `:195-205`, `ReadTintPages`
`:207-227`, `FlagPages` `:671-695`, `MeshPages` `:698-727`, `ReadPropGrid` `:237-281`, `TerrainHeader.cs:134-213`,
`TerrainGritMap.cs:185-272`, `IslandWater.cs:47-56`): `GridWidth`/`GridHeight` 2.4 kB (`:160-161`, `TerrainHeader.cs:140-141`);
`NodeSize`/`PageSize`/`UnitScale` (`:168-172`); material sizes (`:162-164`, default `:183-193`); `MaterialIDs2` +
`MaterialAlphas2` **74.6 MB + 298.3 MB** (`:202-203`, `TerrainMaterialMap.cs:229`); tint sizes (`:165-167`);
`MinMeshLevel`/`NodesPerMeshCluster` 300/301 (`:170-171`); `HeightPageBorderTexels` (`:174`, `TerrainHeader.cs:58-66`);
`MaterialSetFileName` 203 (`:175`, `ReadMaterialSet :560-589`); `Version` (`TerrainHeader.cs:139`); `Levels/None/{LevelSizeX,
LevelSizeZ,NodeSizeWS}` 2,665 nodes (`TerrainHeader.cs:155-166`, `TerrainBuilder.BuildState.cs:78-81`); `HasMeshArray/{bits,x,y}`
2,655, 3.1 MB (`TerrainHeader.cs:169-174`, `:705-707`); `MinYArray`/`MaxYArray` 98.9 MB (`TerrainHeader.cs:183-213`);
`AllNormalMapLevels/Levels/None/Flags` and `TintMapLevels/Levels/None/Flags` 1,461 each, 97.6 kB (`IslandSceneLoader.cs:48`,
`:209`); `CoarseHeightMap` 149.7 MB (`HeightFieldCheck.cs:61`, `PropTerrainHeight.cs:141`); `GritMap2` 74.6 MB
(`TerrainGritMap.cs:204-208`); `PropGrid` 133.7 MB (`:239-272`); `WaterInfos` 18.6 MB (`IslandWater.cs:45,50` →
`cWaterInfoMap`, `Dx12Viewer.Terrain.cs:513-575`); `WaterFlow` 18.6 MB (`IslandWater.cs:51`, **read, never used**,
`Program.Viewer.cs:341`).

Present on 301, read by nothing (≈ **484 MB of 1,462 MB, 33 %**, no log line): `Terrain/AllNormalMapLevels/BaseTextureData/
{width,height,map}` **149,127,168** B (normals approximated from `.ctt`, `ISLAND-READER-CHAIN.md:173-184`);
`Terrain/TintMapLevels/BaseTextureData/*` 149,127,168; `Terrain/TintsMap/*` 149,127,168 (same leading values as the tint
base on `moderate_l_01_river_01`, differs after — **UNKNOWN**); `Terrain/SlushMap/*` 37,281,792 (only a provenance
`words_per_block` in `GameRd3dBlockMaps`, `GameProfiles.cs:61-63`); `Terrain/ActiveMap/{x,y,bits}` 54,048
(`ActiveMapGridMaskCodec` has no caller, `ActiveMapGridMaskCodec.cs:11`). Flag `IslandProject.PreserveManualGlobalTintBaseTextureData`
(`IslandProject.cs:59`) is declared and unused. Few islands: `Levels/None/Nodes/*` 1 (1.7 MB; engine reads at
`0x141de0c00`, `ISLAND-READER-CHAIN.md:88-91`), `Terrain/Flags` 3 (12 B), `Levels/None/Version` 300, top-level
`NodeSizeWS` 301 (only per-level used, `IslandSceneLoader.cs:64`, `TerrainHeader.cs:163`). `UsingSplitImageHeightMaps`
read into `IslandSceneHeader` (`:173`), unused. `GritMap2/map` = `blocks × 16 B`, BC5 via `DdsTexture`
(`TerrainGritMap.cs:33-44,281-289`). (Viewer state since 2026-11-24: `GritMap2`/`SlushMap` consumed, §8.)

Assumed vs proven: `HasMeshArray/bits` LSB-first (`IslandSceneLoader.cs:717-723`) consistent on 300/300 (`meshDeclared`
vs `meshPages`, `meshGridOk`), bit order not read in the exe; `Levels/None` order = LOD index consistent 301/301
(`TerrainHeader.cs:154-166`, `levelGridOk`); one `Flags` per level (`:673-693`, `heightGridOk`/`tintGridOk`);
`Instances/None/Index` Int32 **proven** (`IslandSceneLoader.cs:24-25,254-256`, schema `Island_RD3D.xml:3` in
`reference/decoded/native-islands/tools/IslandFormats-46.182/`, `0x141f366f7`); `CoarseHeightMap/map` Int16 proven
(`HeightFieldCheck.cs:294`, `Island_RD3D.xml:8`); `WaterInfos` RGBA8 proven (`IslandWater.cs:20-26`, payload `w·h·4` on
301/301, format id 6 at `0x141d191a3`, `0x141d19444`).

### 9.3 `.a7minfo` fields (301 documents, 12 fields)

| field | islands | occurrences | value | read by `IslandCatalog` |
|---|---:|---:|---|---|
| `MapSize` | **0** | 0 | — | yes `IslandCatalog.cs:80-82` → silently 0,0 |
| `ActiveMapGrid/x`, `/y` | 301 | 301 | 16, 32, 96 … | yes `:83-85` |
| `ActiveMapGrid/bits` | 301 | 301 | 32–1,152 B | no |
| `MapSource/SourceMap` | 301 | 301 | UTF-16 `.a7me` path | yes `:99-102` (data field; the exe never reads it, §6.3) |
| `MapSource/SourceLayerGridUUID` | 43 | 43 | 36-char GUID | no |
| `MapSource/SourceLayerGridName` | 43 | 43 | 8 B, int64 `3544437851673749874` though schema says `String/UTF-8` | no |
| `Version/VersionList/None/FileTypeName` / `FileVersion` | 301 | 2,709 | `EditorFile`, `SessionSettings`, `CameraSequences`, … / 1..15 | yes `:87-98` |
| `ObjectMetaInfo/SlotObjects/None/None/{ObjectGuid,ObjectId,Position}` | 153 | 5,809 | 4 / 8 / 12 B | no |
| `ObjectMetaInfo/SlotObjects/None/value/id` | 153 | 417 | Int16 | no |
| `ActiveMapRect` | 0 | 0 | declared in `a7minfo.xml` only | — |

**`SlotObjects` reader (2026-11-28).** `FUN_141197fb0` reads the `SlotObjects` chunk: tag lookup
`0x145150ce8` via `FUN_14004f950` → `FUN_1400b1f40`, chunk select `FUN_14009c350`; the element count is
`field+0x28 >> 1`, and each element goes through `FUN_14118e920`; depth `+0x78`, stack `+0x90`. The
`ObjectMetaInfo` container itself appears only on the **write** path (`0x14117100d` calls
`FileDb_WriteTag 0x140098f20`) in this pass; its read path is not in `FUN_141197fb0`.

Defect: `MapSize` exists in **no** shipped `.a7minfo` (comment `IslandCatalog.cs:16-20` claimed `128 128` on
`moderate_3rdparty06_01`); consumers show `0x0 WS` (`Win32Window.Islands.cs:43,68,112`, `Program.FileCommands.cs:66`,
`Program.Viewer.cs:107`); `IslandPortValidator.cs:119-130` already fails rule 2 "`.a7minfo MapSize absent`". Real world size
= `GridWidth·UnitScale`. Engine-side, absent `MapSize` → 1024×1024 session (§6.3) — see §C.

### 9.4 Bezier point tags

`IslandWater.ReadSplines` (`IslandWater.cs:90-127`) reads `p`, `i`/`o`, `w` (`:114`); not `TangentScale`, `Minimum`,
`Maximum`, `PathColor`, `d`, `u0`. Per path: `Path/BezierCurve` 167 / 3,125, `Minimum`/`Maximum` 3,125 each,
`Path/TangentScale` 143 / **1,813** (1,312 none), `Path/PathColor` 1 / 1; `Closed`, `SegmentMinimum`, `SegmentThreshold` 0
(also 0 in Anno 117, `docs/anno117/BEZIERPATH.md` §12.3). Per point: `p` 29,150; `i`/`o` 28,626; `w` 113 islands **8,357**
(`1001608` `River` 8,217, `80066` "River as GameObject" 140), range **[0.103, 184.85]**, mean 5.64; `u0` **8,340**, 3 floats
in [0, 8], means 1.50 / 3.35 / 1.46; `d` 159 / **2,968**, `1003910` `Coastline` only, |d| = 1.0000 (`(1,0)` 898, `(0,-1)` 740,
`(0,1)` 642, `(-1,0)` 488; 93 % axis-aligned; noise like `-1 -4.37e-08`, `6.5e-07 -0.99999994`). Signatures: `p i o` 17,738
/ 154; `p i o w u0` 8,212 / 113; `p i o d` 2,659 / 155; `p d` 309 / 30; `p w u0` 128 / 7; `p` 87 / 6; `p i o w` 17 / 13. 911
paths carry water (`River` 536, `CoastLine` 369, `Lake` 6), 2,214 none; 524 points no `i`/`o`. Owners from
`data/config/export/main/asset/assets.xml`: `River` 1001608, `Coastline` 1003910, `Lake` 1001607, `BezierPath` 1001475,
`WorkAreaSlot` 1000253, 100419, 618, 117742 (same split as Anno 117, measured independently). Schema
`Island_Gamedata_v3.xml:35` types `//BezierPath/Path/BezierCurve/None/*` as `Single, Structure=List`. `d`/`u0` meaning
**UNKNOWN** in 1800 (117 sampler `0x143c68550` reads `[point+0x30]` — 117 only); `w` read into `WaterKnot.Width`, unused
(`RO-WATER`, `Program.Viewer.cs:350-353`). Water detail: `ANNO1800-13-WATER.md`.

### 9.5 Ranked fix list (2026-11-10)

1. `IslandCatalog` silent `MapSize` zero → nullable + `NOT FOUND MapSize`. 2. Four unread base rasters + `ActiveMap`,
`Nodes`, top-level `NodeSizeWS` → consume or one `RenderOmission` per block with byte size (pattern
`Dx12Viewer.Terrain.cs:522`). 3. Bezier `d`/`u0`/`TangentScale`/`Minimum`/`Maximum`/`PathColor` dropped (`IslandWater.cs:114`,
`WaterKnot` `:208`) → carry verbatim (117 record reserves `Extra0..Extra3`, `IslandEditor.Core/Paths/BezierPath.cs:22-34`).
4. `.a7minfo` `SlotObjects`, `ActiveMapGrid/bits`, `SourceLayerGrid*` unreported. 5. `WaterFlow` unused. 6.
`UsingSplitImageHeightMaps` unconsumed. 7. `MeshPages` empty when `NodesPerMeshCluster == 0`, silent
(`IslandSceneLoader.cs:701-704`; reuse `OrNeutral` `:767-776`). 8. object render flags carried, unread. 9. benchmark fixture
reported as `FINDING`. Anno 117: this build cannot open 117 (`GameId.cs`; `IOException … (GameInstall.cs:29)` at
`IslandGeometryAudit.Run (IslandGeometryAudit.cs:130)`); 117 docs report 173 bundles (`docs/anno117/01-CONTAINER.md` §1b).

## 10. Reader reach, content layers, overwrites

### 10.1 Do the readers reach their data? (`audit/READER-REACH-2026-11-11.md`)

Anno 1800 (measured): `--verify-all` **files 442,067  ok 442,067  failed 0  bytes 80,587,678,611**
(`%TEMP%\opencode\readers\index-1800.csv`); `--island-audit` 301/301, 300 PASS + `_benchmark`
(`%TEMP%\opencode\terr\island-audit-gate1.csv`, `RUNTIME-DELIVERY.md`); material sets **20 sets / 527 materials**, every
`Repetition`/`AlphaSharpness` present (`MATERIAL-SET-CROSS-REFERENCE.md`). Batch (`summary-1800.txt`, all exit 0):
`--archive-files` PASS (1 documented unknown); `--island-refs` 104 fields carry a game path, **98,318 occurrences have no
reader** (`island-refs-1800.unresolved.csv`), 250,907 followed; `--scale-audit` 2,181,668 prop instances 0 non-finite, 93,195
objects / 45,813 with a shipped scale; `--water-audit` 521 River splines / 8,217 knots (500 with `WaterColor`), 2,010 other
paths; `--sessions` 93 templates / 176 elements, 301 island infos, 0 missing; `--editor-level-audit` 301 match
`GridWidth*UnitScale`.

The 98,318 by family: `.cfg` → `.png` 10 fields / 29,506; `.cfg` → `.rdm` 2 / 22,446; `.cfg` → `.psd` 17 / 21,622; `.prp` →
`.psd` 8 / 15,026; `.prp` → `.png` 8 / 5,899; `.cfg` → `.prp` 1 / 3,483; `materialset.xml` → `.png`/`.psd` 4 / 336. Largest:
21,459 `Config/Models/Config/Animations/Config/FileName` `.rdm` (class 5/8, `ObjectConfig.cs:74-81`); 17,483 `cSeparateAOTex`
(8); 13,438 `Prop/Materials/Material/cPropNormalTex` (7); 7,705 `cHeightMap` (8); 7,665 `cWindRippleTex` (8). Material-set:
`SlushDiffuseTexture`/`SlushNormalTexture`/`SlushHeightTexture` 101 each + `SubSurfaceTexture` 33 = 336, class 8.

**Anno 117** (refused, not a format problem): `GameProfiles.cs:43` lists only Anno 1800 (`GameInstall.cs:34-37`; every
`GameInstall.Detect` caller throws: `EditorLevelAudit.cs`, `IslandCorpus.cs`, `IslandDataAudit.cs`, `IslandDump.cs`,
`IslandGeometryAudit.cs`, `IslandPacker.cs`, `IslandPortValidator.cs`, `IslandReferenceAudit.cs`, `IslandScaleAudit.cs`,
`IslandWaterAudit.cs`, `LinkageAudit.cs`, `ManagerCatalog.cs`, `NameCatalog.cs`, `SessionAudit.cs`, `StreamingSequence.cs`,
`ViewerSession.cs`; exit -532462766). 117 archive layer reaches: 429,641 / 429,641 files, 173.9 GB; 17 sets / 382 materials;
669 `.a7m*` entries, 145 `rd3d.data` (`GameFileDatabase.cs:46,247,372,445,476`). 117 material/shader differences
(`SubSurface*` absent; `DisplacementAdd`/`DisplacementCeil`/`DisplacementFloor`, `ImportLabel`,
`VegetateNormalTexture`/`VegetateTransitNormTexture` 117-only; `BlendSplatSmooth` `functions.fxh:2299-2306`,
`terrain_baking.fx:579, 685, 819`, `terrain_baking.fx:48-49,108-109`, `terrain_baking.fx:559,664,785`;
`functions_terrain_internal.fxh:299-306`; slush only a comment `terrain.fx:25`; variants `terrain_britannia.fx`,
`terrain_dawn.fx`) are **Anno 117** facts → `docs/anno117/`. The 1800 note: an ASCII scan of `Anno1800.exe` for
`terrain.fx` returned 0 although `ANNO1800-SHIPPED-TERRAIN-EFFECT.md:18` records it at `0x1451f5d18` — effect paths are not
contiguous ASCII (→ `ANNO1800-06-SHADERS-FXO.md`). Viewer accepts only `GameRendererKind.Forward1800`
(`Program.RunSession`, exit 4).

### 10.2 What ships where (`island/CONTENT-LAYERS.md`, 2026-11-06, `file.db` v3, 442,067 files, 38 archives)

| folder | files | bytes | content |
|---|---:|---:|---|
| `data\script` | 4,850 | 70,091,825 | CPython **3.5** (`lib\` 4,630 / 68,682,814: 2,078 `.py`, 2,053 `.pyc`, pip 8.1.2, requests 2.11.1, jira 1.0.7, tlslite 0.4.9), `pydevd\` 191 / 1,363,077, **29 Anno files / 45,934 B** |
| `data\config` | 417 | 658,168,857 | `assets.xml` 289,292,488; `properties.xml`+`templates.xml` 2,076,316; `gui\texts_*.xml` 13 / 107,214,725; `engine\` 154 / 1,039,041; `http\` 78 / 8,685,289; `portraitcam\` 84 / 11,640; `street\` 47 / 14,583; `game\` 5 / 18,532; `online\` 2 / 2,605; `defaultstamp\`+`scenedata.json` 17 / 9,260 |
| `data\infotips` | 788 | 6,164,163 | one JSON per GUID (`25000020.json` 186,862 B) |

`engine\`: `ambientsettings\` 27 global + 89 local, 116 / 465,766; `material_sets\` 19 / 156,527 (`terra_01.xml` 11,606 B);
`posteffects\post\` 12 / 11,002; `prop_sets\prop_sets.xml` 61,715; `enginesettings\default.xml`/`extended.xml` 7,731;
`underwater\underwater.xml` 1,788; `unit_scales\unit_scales.xml` 6,080; `animations.db` + `imageinfos\` 328,432.

The 29 Anno script files: `flow\__init__.py` 187, `flow\trigger.py` 1,341, `flow\level.py` 332, `flow\decorator.py` 1,095,
`flow\condition.txt` 63, `benchmark\bench.lua` 934, `benchmark\benchmark.lua` 1,907 (playlist `{12,12,12,13,13,13,14,14,14}`),
`benchmark\test1.py` 688 (session 5100000), `benchmark\__init__.py` 25, `system\__init__.py` 565 (`Anno6` module),
`system\stdoutcatcher.py` 253, `support\jira.py`/`jira.txt` 2,171 / 235, `predefs\anno6.pypredef` 827, `core\json.lua`
10,024, `automation\visitallmarkets.lua` 691, 13 `.pyc` 24,596. Hosts: `Bin\Win64\python35.dll` 4,426,752 B (magic
`16 0d 0d 0a` = 3350); `Lua 5.3` string in the exe. Geometry: `.ctt` 63 / `.tmc` 26 per medium island; `rd3d.data` 35
attributes, 19 tags; `gamedata.data` 87 tags, 34 attributes; models 244 / 3,459 instances on one island; `.rdm` 23,790;
`.dds` 160,374; shaders 156 source (89 + 67), 56,832 `.fxo`. Exe strings: `startSequence`, `startSequenceByAsset`,
`startIslandSequence`, `recordCameraSequence`, `forceSequenceCamera`, `OnCameraSequenceEnd`,
`CameraSequenceEventIdentifier`, `cameraSequenceID`, `MyCameraSequenceID`, `MaterialSetFileName`. Rules: parameters from
`data\config`, semantics from the exe, geometry from the bundle and `data\graphics`.

### 10.3 Files that overwrite island values (`island/ISLAND-OVERWRITES.md`, 2026-11-06; viewer sites of that date)

| # | site | overwritten → replaced by | verdict |
|---|---|---|---|
| 1 | `Viewer/Terrain.cs:840` | packed `TintUV` (`UNPACK_TEXCOORD_V`) → `(x,z)/atlasWorld` | equivalent |
| 2 | `Viewer/Terrain.cs:844` | adds skirts (duplicate XZ, lower Y); engine negates `normal.Y`, not shipped | viewer-only |
| 3 | `Viewer/Terrain.cs:1627` | `.tmc` normal → `.ctt` normal (`csComputeNormalMap`) per vertex; engine samples a BC5 node page per pixel | stage only (block pattern on cliffs) |
| 4 | `Viewer/Terrain.cs:1632` | → `CoarseHeightMap` normal | faithful, coarser |
| 5 | `Viewer/Terrain.cs:1637` | → `.tmc` normal | faithful |
| 6 | `Core/Data/NuggetVertexCodec.cs:89` | normal Y sign → `abs(y)` | deviation, no effect on shipped data |
| 7 | `Viewer/PropModels.cs:643` (`AdaptInstancesToTerrainHeight`) | `Position.Y` → coarse height − lowest vertex; engine snaps per vertex (`functions_terrain.fxh:295-303`) | deviation, `RenderOmission` |
| 8 | `PropScene.Load` | container `<Position>` + part local | faithful |
| 9 | `Dx12Viewer.cs` `PSMain` | per-pixel splat port of `psBakeSplat` (`terrain_baking.fx`, `RTT_TERRAIN_BAKE`) | no CPU albedo atlas |
| 10 | `SampleMaterialTextures` | height normal per vertex, material/cliff normals per pixel | stage split, `RenderOmission` |
| 11 | `Viewer/TintAtlas.cs` | one tint atlas at the finest level fitting 16384 (level-0 edge `32 × world WS`: 2048 at 64 WS … 12288 at 384 WS; 768 WS uses level 1) vs engine `cbTerrainNode.TintPage` | printed |
| 12 | `Viewer/Water.cs` | sea quad extent | viewer geometry |

Not overwritten: grid, node/page/cluster size, unit scale, levels, material map/set, prop grid, placements, water colours,
camera, quality (`Program.CrossCheckReader` checks the eight `rd3d` header values). `Sequence/IslandCatalog.cs` derives the
container as the sibling `.a7m` of each `.a7minfo` (`MapSource/SourceMap` names the `.a7me`), verified in the index.
Since superseded in part by `ANNO1800-25-VIEWER-LITERALS-AUDIT.md`.

## 11. Placement gates — condition mask and running sequence (2026-11-26)

Source: `audit/ANNO1800-PLACEMENT-GATES-2026-11-26.md`. Three defects fixed: waterfall path drew only paths containing
`waterfall`; the props walk ignored a `PROPCONTAINER`'s own transform (fire bowls' firewood on `colony02_3rdparty10_01`
drawn 6.2× too large); neither path knew which entries an object shows.

| fact | evidence |
|---|---|
| per-placement condition mask | `Mesh/Conditions`: Mesh component serializer `0x141067810`, `FUN_1400997c0(ar, "Conditions" 0x1450f6878, comp+0x14, 0)` — **default 0**; same function `Flags`, `DyeColorDetail`, `Damage` (+0x2d, 0), `Scale` (+0x40, 1.0), `Orientation` (+0x30) |
| mask reaches the render object | `0x141064f09 CALL 0x141c58f00` (opcode **0x50 `OBJECT_SET_CONDITIONS`**, R8 object id `[comp+0x10]`, R9 `[comp+0x14]`, mask `0xffffffff`); handler `0x141c5fce0`: `object+0xac = (~mask & old) \| (value & mask)`; names `0x1451f0d10`; case table `0x141c53648` (0x50 → `0x141c48ee2`) |
| VISIBILITY test | `0x141cca420`: Conditions 0 → visible, else `(ctx+0x34 & Conditions) != 0` (`TEST dword ptr [RDX+0x34],R8D` at `0x141cca43a`); apply `0x141ccb080` fades by `AnimationTime`, mode 1 alpha / 2 scale |
| COLOR apply | `0x141c952b0`: unapplied when `ApplyAlways` (bit 0 of +0x20) is 0 and `ctx+0x30 < 0`; first state with `Condition & mask != 0` is the target, else white |
| transformer readers | VISIBILITY `0x141ccb370` (+0x18 Conditions, +0x20 AnimationTime, +0x24 AnimationMode); COLOR `0x141c95780` (states +0x28 stride 0x1c, Condition +0x14); DAMAGE `0x14f918080`; DAYNIGHT `0x14f91acf0`; type ids `0x145f047c0` (31 names, VISIBILITY = 25) |
| running sequence per placement | `Mesh/SequenceData/CurrentSequenceID` (9,686 placements, 39 ids); default `0xffffffff` (`0x141067810`, `uStack_f8 = 0x3f800000ffffffff`) |
| SEQUENCE plays PARTICLE by index | `residence_tier01_normal_m_01.cfg`: SEQUENCE 1053, TrackElement `Type 1`, `ParticleID 0` (`riot_torch.rdp`), 1319–4318 ms |
| `OBJECTLINK_TRANSFORM ModelID` indexes the MODEL list | `residence_tier04_07.cfg`: 3 MODELs, 5 containers → ModelID 0–2 |
| `PROPCONTAINER` has its own ORIENTATION_TRANSFORM | `3rd_party_10_firebowl_fire_daynight.cfg`: pos (-0.0498, 0.01, 0.1056), `Scale 0.160295`; 7,917 placed containers non-identity on 45 islands (2,154 scaled) |

Data: `SequenceCore --placement-fields` 93,195 placements, 303 field paths; `Mesh/Conditions` on 29,124 placements (117
islands), always `134217728`. INFERRED: `ctx+0x30` = running sequence; `ctx+0x34` = `object+0xac` (`0x141c7493d`;
2026-11-28: `141c7493d MOV EAX,[RBX+0xac]` → `141c74951 MOV dword ptr [RSP+0x30],EAX` → `141c7495f CALL [0x146294468]`
proves the object mask is passed as an argument into the per-object job, so only the `ctx+0x34` store inside that job
is still to locate).
NOT FOUND: later gameplay condition-bit producers (`0x140ad76c0`/`0x140ad7b60`, four call sites), `BONELINK_TRANSFORM`
pose, one-shot `.rdp` trigger, `DAYNIGHT_TRANSFORM` effect.

Rule (`ParticleGate`, `src/IslandEditor.Sequence/ParticleGate.cs`), `state = (Mesh/Conditions ?? 0, CurrentSequenceID ??
-1)`: hold back when a SEQUENCE plays the particle and the placement does not run it; VISIBILITY misses the mask; COLOR
settles at alpha 0 (`ParticleGate.ColorAlpha`); `DAMAGE_TRANSFORM`; `BONELINK_TRANSFORM`; ORIENTATION conditions miss;
particles only: `OBJECTLINK_TRANSFORM`, one-shot `.rdp`, unknown transformer. Meshes: OBJECTLINK composes
`Models[ModelID]` (`ObjectConfig.LinkFrame`); a gated container holds back its PROPs; ANIMATION/DISTANCESCALE drawn.

Population: `--particle-population` 20,463 PARTICLE entries, **drawn 14,616 on 171 islands** (name filter: 8,749 on 100);
held back VISIBILITY 2,195, OBJECTLINK 1,281, SEQUENCE 870, DAMAGE 510, BONELINK 478, COLOR 412, one-shot 59, ANIMATION 39,
ORIENTATION 3. `--placed-models` 277,706 entries, **8,581 held back on 45 islands** (PROP BONELINK 7,397, MODEL VISIBILITY
493, MODEL BONELINK 220, PROP VISIBILITY 198, CLOTH VISIBILITY 109, FILE VISIBILITY 59, COLOR 92, others 13). Renders
(`docs/evidence/1800/screens-2026-11-26/thirdparty/*`, debug layer, 0 messages): `moderate_3rdparty02_01` ambassador ship
(`ambassador_ship.cfg`, mask 134217728, sequence 1000) not drawn — hull asks bit 64; `moderate_3rdparty06_01` chimney
smoke plays; `moderate_3rdparty03_01` identical. Open: DAYNIGHT not applied; `AdaptTerrainHeight`/`UNEVENTERRAIN_TRANSFORM`
not applied on particles; particle pass is hand-ported `Waterfall.hlsl`, not `particle.fxo`; ORIENTATION composition
order not re-confirmed in the exe.

## 12. Island element audit — `rd3d.data` + island `gamedata.data`, every path (2026-11-07, condensed)

Source: `island/ISLAND-DATA-AUDIT.md` — **301 islands**, both FileDB members, editor FileDB reader. Format: `path` islands ×occurrences STATUS — definition [first value-domain samples]. Totals `rd3d` 111 paths, island `gamedata` 297. PROVEN = shipped doc or exe; MEASURED = counted; INFERRED = from name/position.

### 0. Findings

- 301 islands; world sizes 64/128/192/256/320/384/768 WS.
- `MinMeshLevel` values: 2; LOD levels per island 7..11.
- PropGrid totals: **2,181,668 instances** over **15,927 file slots**.
- 7 distinct material sets; the most common is `data/config/engine/material_sets/south_america_01.xml` (126 islands).
- `Terrain/CoarseHeightMap` is always `2·worldSize + 1` per edge.
- `rd3d` root is `Terrain` + `PropGrid` + `WaterInfos`/`WaterFlow`; the island `gamedata` root is
  `GameSessionManager` itself (no `Content` wrapper, unlike the session-map gamedata).
- `Terrain/MaterialSetFileName` is declared by 203/301 islands; the rest fall back to the profile's material set.
- `Terrain/MinMeshLevel` is declared by 300/301 (the benchmark fixture is the one without it).
- Island `gamedata` carries 44 managers.

### 1. Island index — generated listing summarised, see §N
### 2. `rd3d.data` — the island render/terrain document

- `PropGrid` 301/301 ×301 PROVEN — the island's pre-placed props
- `PropGrid/FileNames` 301/301 ×301 PROVEN — the prop descriptor list
- `PropGrid/FileNames/None` 287/301 ×15,927 PROVEN — one .prp path, UTF-16 [`data/dlc01/graphics/props/terrain_props/`, `data/graphics/props/fences/chain_fence_0`, `data/graphics/props/furniture/chair_01.p`]
- `PropGrid/Instances` 301/301 ×301 PROVEN — the prop instance arrays
- `PropGrid/Instances/None` 287/301 ×2,181,668 PROVEN — one prop instance
- `PropGrid/Instances/None/AdaptTerrainHeight` 258/301 ×384,173 PROVEN — written only when true [`1`]
- `PropGrid/Instances/None/Color` 287/301 ×2,181,668 PROVEN — per-instance colour multiplier [`0.508929, 0.508929, 0.508929, 1`, `0.513313, 0.513313, 0.513313, 1`, `0.578075, 0.578075, 0.578075, 1`]
- `PropGrid/Instances/None/Index` 287/301 ×2,181,668 PROVEN — index into FileNames [`0`, `1`, `2`]
- `PropGrid/Instances/None/Position` 287/301 ×2,181,668 PROVEN — instance x/y/z [`38.85308, 3.019913, 15.23811`, `39.26959, 2.768903, 14.63349`, `39.89249, 3.169451, 15.26145`]
- `PropGrid/Instances/None/Rotation` 287/301 ×2,181,668 PROVEN — instance quaternion [`0, -0.023584, -0, -0.999722`, `0, -0.160851, -0, 0.986979`, `0, -0.164256, -0, -0.986418`]
- `PropGrid/Instances/None/Scale` 287/301 ×2,181,668 PROVEN — instance scale [`0.826602, 0.826602, 0.826602`, `0.838541, 0.838541, 0.838541`, `0.841848, 0.841848, 0.841848`]
- `Terrain` 301/301 ×301 PROVEN — the island terrain document
- `Terrain/ActiveMap` 301/301 ×301 PROVEN — active-area bit grid
- `Terrain/ActiveMap/bits` 301/301 ×301 PROVEN — one bit per active cell [`0, 0, 0, 0, 0, 0, 0, 0`, `0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0`, `1152 B`]
- `Terrain/ActiveMap/x` 301/301 ×301 PROVEN — active grid width [`16`, `24`, `32`]
- `Terrain/ActiveMap/y` 301/301 ×301 PROVEN — active grid height [`16`, `24`, `32`]
- `Terrain/AllNormalMapLevels` 301/301 ×301 PROVEN — the normal-page level table
- `Terrain/AllNormalMapLevels/BaseTextureData` 301/301 ×301 PROVEN — base normal texture data
- `Terrain/AllNormalMapLevels/BaseTextureData/height` 301/301 ×301 MEASURED — grid or texture edge [`128`, `192`, `256`]
- `Terrain/AllNormalMapLevels/BaseTextureData/map` 301/301 ×301 MEASURED — payload of the grid above
- `Terrain/AllNormalMapLevels/BaseTextureData/width` 301/301 ×301 MEASURED — grid or texture edge [`128`, `192`, `256`]
- `Terrain/AllNormalMapLevels/Levels` 301/301 ×301 PROVEN — normal-page levels
- `Terrain/AllNormalMapLevels/Levels/None` 301/301 ×1,461 PROVEN — one normal-page level
- `Terrain/AllNormalMapLevels/Levels/None/Flags` 301/301 ×1,461 PROVEN — page-present flags of this level
- `Terrain/AllNormalMapLevels/Levels/None/Flags/height` 301/301 ×1,461 MEASURED — grid or texture edge [`1`, `10`, `12`]
- `Terrain/AllNormalMapLevels/Levels/None/Flags/map` 301/301 ×1,461 MEASURED — payload of the grid above [`0`, `0, 0, 0, 0`, `0, 0, 0, 0, 0, 0, 0, 0, 0`]
- `Terrain/AllNormalMapLevels/Levels/None/Flags/width` 301/301 ×1,461 MEASURED — grid or texture edge [`1`, `10`, `12`]
- `Terrain/CoarseHeightMap` 301/301 ×301 PROVEN — the island's only CPU height sampler
- `Terrain/CoarseHeightMap/height` 301/301 ×301 PROVEN — height-map edge, 2 samples per world unit + 1 [`129`, `1537`, `257`]
- `Terrain/CoarseHeightMap/map` 301/301 ×301 PROVEN — int16 height samples, 1/256 world units
- `Terrain/CoarseHeightMap/width` 301/301 ×301 PROVEN — height-map edge, 2 samples per world unit + 1 [`129`, `1537`, `257`]
- `Terrain/Flags` 3/301 ×3 PROVEN — header flags [`10`, `5`, `9`]
- `Terrain/GridHeight` 301/301 ×301 PROVEN — island grid height in nuggets [`10240`, `12288`, `2048`]
- `Terrain/GridWidth` 301/301 ×301 PROVEN — island grid width in nuggets [`10240`, `12288`, `2048`]
- `Terrain/GritMap2` 301/301 ×301 PROVEN — grit/dirt block map
- `Terrain/GritMap2/height` 301/301 ×301 MEASURED — grid or texture edge [`128`, `160`, `192`]
- `Terrain/GritMap2/map` 301/301 ×301 MEASURED — payload of the grid above
- `Terrain/GritMap2/width` 301/301 ×301 MEASURED — grid or texture edge [`128`, `160`, `192`]
- `Terrain/GritMapHeight` 301/301 ×301 PROVEN — grit map height [`128`, `1536`, `256`]
- `Terrain/GritMapWidth` 301/301 ×301 PROVEN — grit map width [`128`, `1536`, `256`]
- `Terrain/HeightPageBorderTexels` 301/301 ×301 PROVEN — stored border texels per height page (8) [`8`]
- `Terrain/Levels` 301/301 ×301 PROVEN — the LOD ladder
- `Terrain/Levels/None` 301/301 ×2,665 PROVEN — one LOD level
- `Terrain/Levels/None/HasMeshArray` 300/301 ×2,655 PROVEN — per-node has-mesh bit
- `Terrain/Levels/None/HasMeshArray/bits` 300/301 ×2,655 MEASURED — bit grid, 1 bit per cell
- `Terrain/Levels/None/HasMeshArray/x` 300/301 ×2,655 INFERRED — rd3d field; name is the document's own [`1`, `128`, `16`]
- `Terrain/Levels/None/HasMeshArray/y` 300/301 ×2,655 INFERRED — rd3d field; name is the document's own [`1`, `128`, `16`]
- `Terrain/Levels/None/LevelSizeX` 301/301 ×2,665 PROVEN — nodes along X at this level [`1`, `128`, `16`]
- `Terrain/Levels/None/LevelSizeZ` 301/301 ×2,665 PROVEN — nodes along Z at this level [`1`, `128`, `16`]
- `Terrain/Levels/None/MaxYArray` 300/301 ×2,655 PROVEN — per-node maximum height
- `Terrain/Levels/None/MaxYArray/height` 300/301 ×2,655 MEASURED — grid or texture edge [`1`, `128`, `16`]
- `Terrain/Levels/None/MaxYArray/map` 300/301 ×2,655 MEASURED — payload of the grid above
- `Terrain/Levels/None/MaxYArray/width` 300/301 ×2,655 MEASURED — grid or texture edge [`1`, `128`, `16`]
- `Terrain/Levels/None/MinYArray` 300/301 ×2,655 PROVEN — per-node minimum height
- `Terrain/Levels/None/MinYArray/height` 300/301 ×2,655 MEASURED — grid or texture edge [`1`, `128`, `16`]
- `Terrain/Levels/None/MinYArray/map` 300/301 ×2,655 MEASURED — payload of the grid above
- `Terrain/Levels/None/MinYArray/width` 300/301 ×2,655 MEASURED — grid or texture edge [`1`, `128`, `16`]
- `Terrain/Levels/None/NodeSizeWS` 301/301 ×2,665 PROVEN — node edge at this level, in world units [`1`, `1024`, `128`]
- `Terrain/Levels/None/Nodes` 1/301 ×10 INFERRED — rd3d field; name is the document's own
- `Terrain/Levels/None/Nodes/None` 1/301 ×136,539 INFERRED — rd3d field; name is the document's own
- `Terrain/Levels/None/Nodes/None/HasMesh` 1/301 ×107,712 INFERRED — rd3d field; name is the document's own [`1`]
- `Terrain/Levels/None/Nodes/None/MaxY` 1/301 ×136,539 INFERRED — rd3d field; name is the document's own [`-1`, `-2`, `-3`]
- `Terrain/Levels/None/Nodes/None/MinY` 1/301 ×136,539 INFERRED — rd3d field; name is the document's own [`-1`, `-2`, `-3`]
- `Terrain/Levels/None/Nodes/None/l` 1/301 ×34,139 INFERRED — rd3d field; name is the document's own [`1`, `2`, `3`]
- `Terrain/Levels/None/Nodes/None/x` 1/301 ×135,898 INFERRED — rd3d field; name is the document's own [`1`, `10`, `11`]
- `Terrain/Levels/None/Nodes/None/z` 1/301 ×135,898 INFERRED — rd3d field; name is the document's own [`1`, `10`, `11`]
- `Terrain/Levels/None/Version` 300/301 ×2,655 PROVEN — level record version [`1`]
- `Terrain/MaterialAlphas2` 301/301 ×301 PROVEN — per-material alpha weights, 6 x 5 bits per texel
- `Terrain/MaterialIDBlockSize` 301/301 ×301 PROVEN — texels per material-id block (2 or 4) [`2`]
- `Terrain/MaterialIDs2` 301/301 ×301 PROVEN — packed material ids, 6 x 5 bits per texel
- `Terrain/MaterialMapHeight` 301/301 ×301 PROVEN — material map height in texels [`128`, `1536`, `256`]
- `Terrain/MaterialMapWidth` 301/301 ×301 PROVEN — material map width in texels [`128`, `1536`, `256`]
- `Terrain/MaterialSetFileName` 203/301 ×203 PROVEN — the material set XML this island uses [`data/config/engine/material_sets/colony0`, `data/config/engine/material_sets/colony_`, `data/config/engine/material_sets/south_a`]
- `Terrain/MinMeshLevel` 300/301 ×300 PROVEN — finest mesh LOD the island ships; the engine's near floor [`2`]
- `Terrain/NodeSize` 301/301 ×301 PROVEN — node edge in nuggets (32) [`32`]
- `Terrain/NodeSizeWS` 301/301 ×301 PROVEN — node edge in world units [`1`]
- `Terrain/NodesPerMeshCluster` 301/301 ×301 PROVEN — nodes per mesh cluster (32) [`32`]
- `Terrain/PageSize` 301/301 ×301 PROVEN — page edge in nuggets (512) [`512`]
- `Terrain/SlushMap` 301/301 ×301 PROVEN — slush/snow block map
- `Terrain/SlushMap/height` 301/301 ×301 MEASURED — grid or texture edge [`128`, `160`, `192`]
- `Terrain/SlushMap/map` 301/301 ×301 MEASURED — payload of the grid above
- `Terrain/SlushMap/width` 301/301 ×301 MEASURED — grid or texture edge [`128`, `160`, `192`]
- `Terrain/TintMapHeight` 301/301 ×301 PROVEN — tint map height [`1024`, `1280`, `1536`]
- `Terrain/TintMapLevels` 301/301 ×301 PROVEN — the tint-page level table
- `Terrain/TintMapLevels/BaseTextureData` 301/301 ×301 PROVEN — base tint texture data
- `Terrain/TintMapLevels/BaseTextureData/height` 301/301 ×301 MEASURED — grid or texture edge [`128`, `192`, `256`]
- `Terrain/TintMapLevels/BaseTextureData/map` 301/301 ×301 MEASURED — payload of the grid above
- `Terrain/TintMapLevels/BaseTextureData/width` 301/301 ×301 MEASURED — grid or texture edge [`128`, `192`, `256`]
- `Terrain/TintMapLevels/Levels` 301/301 ×301 PROVEN — tint-page levels
- `Terrain/TintMapLevels/Levels/None` 301/301 ×1,461 PROVEN — one tint-page level
- `Terrain/TintMapLevels/Levels/None/Flags` 301/301 ×1,461 PROVEN — page-present flags of this level
- `Terrain/TintMapLevels/Levels/None/Flags/height` 301/301 ×1,461 MEASURED — grid or texture edge [`1`, `10`, `12`]
- `Terrain/TintMapLevels/Levels/None/Flags/map` 301/301 ×1,461 MEASURED — payload of the grid above [`0, 0, 0, 0`, `0, 0, 0, 0, 0, 0, 0, 0, 0`, `0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0`]
- `Terrain/TintMapLevels/Levels/None/Flags/width` 301/301 ×1,461 MEASURED — grid or texture edge [`1`, `10`, `12`]
- `Terrain/TintMapWidth` 301/301 ×301 PROVEN — tint map width [`1024`, `1280`, `1536`]
- `Terrain/TintPageSize` 301/301 ×301 PROVEN — tint page edge in nuggets (512) [`512`]
- `Terrain/TintsMap` 301/301 ×301 PROVEN — packed tint colour grid
- `Terrain/TintsMap/height` 301/301 ×301 PROVEN — tint grid height [`128`, `192`, `256`]
- `Terrain/TintsMap/map` 301/301 ×301 PROVEN — packed tint payload
- `Terrain/TintsMap/width` 301/301 ×301 PROVEN — tint grid width [`128`, `192`, `256`]
- `Terrain/UnitScale` 301/301 ×301 PROVEN — world units per nugget (0.03125) [`1023410176 (f 0.03125)`]
- `Terrain/UsingSplitImageHeightMaps` 301/301 ×301 PROVEN — height pages are split image maps (shader flag) [`1`]
- `Terrain/Version` 301/301 ×301 PROVEN — rd3d terrain version (2) [`2`]
- `WaterFlow` 301/301 ×301 PROVEN — the island water flow grid
- `WaterFlow/height` 301/301 ×301 PROVEN — flow grid height [`128`, `160`, `192`]
- `WaterFlow/map` 301/301 ×301 PROVEN — 4 bytes per cell
- `WaterFlow/width` 301/301 ×301 PROVEN — flow grid width [`128`, `160`, `192`]
- `WaterInfos` 301/301 ×301 PROVEN — the island water information grid (depth/waves/foam)
- `WaterInfos/height` 301/301 ×301 PROVEN — water-info grid height [`128`, `160`, `192`]
- `WaterInfos/map` 301/301 ×301 PROVEN — 4 bytes per cell
- `WaterInfos/width` 301/301 ×301 PROVEN — water-info grid width [`128`, `160`, `192`]

### 3. island `gamedata.data`

#### `AIConstructionManager` — AI planned settlements; empty on every island (MEASURED)

- `AIConstructionManager` 301/301 ×301 MEASURED — AI planned settlements; empty on every island
- `AIConstructionManager/PlannedSettlements` 301/301 ×301 INFERRED

#### `AIUnitManager` — AI units; empty on every island (MEASURED)

- `AIUnitManager` 301/301 ×301 MEASURED — AI units; empty on every island

#### `ActiveTradeManager` — active trade routes; empty on every island (MEASURED)

- `ActiveTradeManager` 301/301 ×301 MEASURED — active trade routes; empty on every island

#### `AnimalManager` — wildlife herds (herd areas + occupancy grid) (MEASURED)

- `AnimalManager` 301/301 ×301 MEASURED — wildlife herds
- `AnimalManager/HerdAreas` 301/301 ×301 MEASURED — herd areas of this island
- `AnimalManager/HerdAreas/None` 166/301 ×2,254 MEASURED — one herd area
- `AnimalManager/HerdAreas/None/BBox` 166/301 ×2,254 INFERRED — herd-area bounding box [`0, 0, 0, 0`]
- `AnimalManager/HerdAreas/None/CellsCount` 166/301 ×2,254 MEASURED — cells in the herd area [`1943`, `195`, `2095`]
- `AnimalManager/HerdAreas/None/ConstructionArea` 119/301 ×672 INFERRED — construction area inside the herd area [`0`]
- `AnimalManager/HerdAreas/None/DangerPoints` 166/301 ×2,254 INFERRED — danger points of the herd area
- `AnimalManager/HerdAreas/None/DangerPoints/None` 157/301 ×14,159 MEASURED — one danger point, packed as two int32 [`1288490189220`, `1288490189236`, `1288490189244`]
- `AnimalManager/HerdAreas/None/DangerPoints/size` 157/301 ×1,582 MEASURED — number of danger points [`10`, `11`, `12`]
- `AnimalManager/HerdAreas/None/RandomPoint` 166/301 ×2,254 MEASURED — random herd spawn point, packed as two int32 [`1352914698587`, `1357209665948`, `1382979469737`]
- `AnimalManager/HerdGrid` 301/301 ×301 MEASURED — herd-occupancy bit grid
- `AnimalManager/HerdGrid/bits` 301/301 ×301 INFERRED
- `AnimalManager/HerdGrid/x` 301/301 ×301 INFERRED [`128`, `192`, `256`]
- `AnimalManager/HerdGrid/y` 301/301 ×301 INFERRED [`128`, `192`, `256`]

#### `AreaIDs` — area-id grid (MEASURED)

- `AreaIDs` 301/301 ×301 MEASURED — area-id grid
- `AreaIDs/SparseEnabled` 84/301 ×84 INFERRED [`1`]
- `AreaIDs/block` 84/301 ×22,552 INFERRED
- `AreaIDs/block/default` 84/301 ×11,108 INFERRED [`0`, `1`, `16385`]
- `AreaIDs/block/mode` 84/301 ×11,192 INFERRED [`0`, `1`, `2`]
- `AreaIDs/block/values` 65/301 ×11,360 INFERRED [`0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0`, `0, 0, 0, 0, 0, 0, 2.015625, 2.019531, 0,`, `0, 0, 0, 0, 0, 0, 2.019531, 2.019531, 0,`]
- `AreaIDs/block/x` 84/301 ×21,224 INFERRED [`112`, `128`, `144`]
- `AreaIDs/block/y` 84/301 ×21,224 INFERRED [`112`, `128`, `144`]
- `AreaIDs/val` 217/301 ×217 MEASURED — two ints per cell
- `AreaIDs/x` 301/301 ×301 INFERRED [`128`, `192`, `256`]
- `AreaIDs/y` 301/301 ×301 INFERRED [`128`, `192`, `256`]

#### `AreaLinks` — area links; empty on every island (MEASURED)

- `AreaLinks` 301/301 ×301 MEASURED — area links; empty on every island

#### `AreaManager` — area bookkeeping; objects are in AreaManagerData (MEASURED)

- `AreaManager` 301/301 ×301 MEASURED — area bookkeeping; objects are in AreaManagerData

#### `AreaManagerData` — the embedded area-object document (MEASURED)

- `AreaManagerData` 301/301 ×301 MEASURED — the embedded area-object document
- `AreaManagerData/None` 602/301 ×960 INFERRED [`1`, `16385`, `3`]
- `AreaManagerData/None/ByteCount` 301/301 ×480 MEASURED — byte length of the embedded document [`112851 (f 0)`, `11956`, `1206281 (f 0)`]
- `AreaManagerData/None/Data` 301/301 ×480 MEASURED — the embedded document

#### `BlueprintManager` — blueprints; empty on every island (MEASURED)

- `BlueprintManager` 301/301 ×301 MEASURED — blueprints; empty on every island

#### `CSelectionCursorManager` — selection cursor state (MEASURED)

- `CSelectionCursorManager` 84/301 ×84 MEASURED — selection cursor state

#### `CSlotManager` — construction slots (MEASURED)

- `CSlotManager` 301/301 ×301 MEASURED — construction-slot bookkeeping
- `CSlotManager/SnapPartner` 301/301 ×301 INFERRED — snap partners of construction slots
- `CSlotManager/SnapPartner/None` 2/301 ×56 INFERRED [`-9210951949212450371`, `-9210951949212450374`, `-9210951949212450413`]

#### `CameraSequenceManager` — camera sequences (MEASURED)

- `CameraSequenceManager` 301/301 ×301 MEASURED — camera sequences
- `CameraSequenceManager/Sequence` 50/301 ×54 INFERRED
- `CameraSequenceManager/Sequence/ActionCount` 2/301 ×3 INFERRED [`1`, `3`, `6`]
- `CameraSequenceManager/Sequence/Asset` 1/301 ×18 INFERRED
- `CameraSequenceManager/Sequence/Asset/AllKeyframes` 1/301 ×18 INFERRED
- `CameraSequenceManager/Sequence/Asset/AllKeyframes/None` 1/301 ×126 INFERRED
- `CameraSequenceManager/Sequence/Asset/AllKeyframes/None/None` 1/301 ×232 INFERRED
- `CameraSequenceManager/Sequence/Asset/AllKeyframes/None/None/Interpolation` 1/301 ×232 INFERRED [`2`]
- `CameraSequenceManager/Sequence/Asset/AllKeyframes/None/None/ManualTangentMode` 1/301 ×223 INFERRED [`0`]
- `CameraSequenceManager/Sequence/Asset/AllKeyframes/None/None/TangentIn` 1/301 ×232 INFERRED [`-4610300974181815264`, `3190094416`, `3191958560`]
- `CameraSequenceManager/Sequence/Asset/AllKeyframes/None/None/TangentOut` 1/301 ×232 INFERRED [`-4499333864807633888`, `-4500519722449912904`, `-4513242858697692128`]
- `CameraSequenceManager/Sequence/Asset/AllKeyframes/None/None/Time` 1/301 ×106 INFERRED [`100`, `110`, `29`]
- `CameraSequenceManager/Sequence/Asset/AllKeyframes/None/None/Value` 1/301 ×191 INFERRED [`-1069785728 (f -2.943207)`, `-1074307560 (f -1.932559)`, `1071036016 (f 1.677443)`]
- `CameraSequenceManager/Sequence/Asset/Begin` 1/301 ×18 INFERRED [`139`, `163`, `173`]
- `CameraSequenceManager/Sequence/Asset/BreakableFirstLastTangents` 1/301 ×18 INFERRED [`7 B`]
- `CameraSequenceManager/Sequence/Asset/ID` 1/301 ×18 INFERRED [`10`, `11`, `12`]
- `CameraSequenceManager/Sequence/Asset/KeyframeTypeVisibility` 1/301 ×18 INFERRED
- `CameraSequenceManager/Sequence/Asset/KeyframeTypeVisibility/None` 1/301 ×126 INFERRED [`0`, `1`]
- `CameraSequenceManager/Sequence/Asset/Length` 1/301 ×18 INFERRED [`300`, `807`]
- `CameraSequenceManager/Sequence/Asset/Owner` 1/301 ×18 INFERRED
- `CameraSequenceManager/Sequence/Asset/SameWeightFirstLastTangents` 1/301 ×18 INFERRED [`7 B`]
- `CameraSequenceManager/Sequence/Asset/animationStarts` 1/301 ×18 INFERRED
- `CameraSequenceManager/Sequence/Asset/animationStarts/None` 1/301 ×60 INFERRED [`0`, `1090`, `16`]
- `CameraSequenceManager/Sequence/Asset/id` 1/301 ×18 INFERRED [`10`, `11`, `12`]
- `CameraSequenceManager/Sequence/Asset/objectlink` 1/301 ×18 INFERRED [`-9215455823717728238`, `-9215490728916942658`, `-9215490733211910032`]
- `CameraSequenceManager/Sequence/AssetCount` 1/301 ×1 INFERRED [`18`]
- `CameraSequenceManager/Sequence/Cam` 46/301 ×120 INFERRED
- `CameraSequenceManager/Sequence/Cam/AllKeyframes` 46/301 ×120 INFERRED
- `CameraSequenceManager/Sequence/Cam/AllKeyframes/None` 46/301 ×840 INFERRED
- `CameraSequenceManager/Sequence/Cam/AllKeyframes/None/None` 45/301 ×1,127 INFERRED
- `CameraSequenceManager/Sequence/Cam/AllKeyframes/None/None/Interpolation` 45/301 ×1,078 INFERRED [`2`]
- `CameraSequenceManager/Sequence/Cam/AllKeyframes/None/None/ManualTangentMode` 45/301 ×1,024 INFERRED [`0`]
- `CameraSequenceManager/Sequence/Cam/AllKeyframes/None/None/TangentIn` 45/301 ×1,127 INFERRED [`-4521191878916378880`, `-4542880089373368512`, `-4562106836894875648`]
- `CameraSequenceManager/Sequence/Cam/AllKeyframes/None/None/TangentOut` 45/301 ×1,127 INFERRED [`-4529689868997900512`, `-4544804236870578632`, `-4544855913915266576`]
- `CameraSequenceManager/Sequence/Cam/AllKeyframes/None/None/Time` 5/301 ×301 INFERRED [`1131`, `1381`, `1650`]
- `CameraSequenceManager/Sequence/Cam/AllKeyframes/None/None/Value` 45/301 ×978 INFERRED [`1061752795 (f 0.785398)`, `1101807959 (f 21.5319)`, `1107871705 (f 34.19516)`]
- `CameraSequenceManager/Sequence/Cam/Begin` 1/301 ×2 INFERRED [`2567`, `3510`]
- `CameraSequenceManager/Sequence/Cam/BreakableFirstLastTangents` 46/301 ×120 INFERRED [`7 B`]
- `CameraSequenceManager/Sequence/Cam/ID` 36/301 ×84 INFERRED [`1`, `2`, `24`]
- `CameraSequenceManager/Sequence/Cam/KeyframeTypeVisibility` 46/301 ×120 INFERRED
- `CameraSequenceManager/Sequence/Cam/KeyframeTypeVisibility/None` 46/301 ×840 INFERRED [`0`, `1`]
- `CameraSequenceManager/Sequence/Cam/Length` 46/301 ×120 INFERRED [`1725`, `2699`, `2712`]
- `CameraSequenceManager/Sequence/Cam/SameWeightFirstLastTangents` 46/301 ×120 INFERRED [`7 B`]
- `CameraSequenceManager/Sequence/CamCount` 46/301 ×50 INFERRED [`1`, `2`, `3`]
- `CameraSequenceManager/Sequence/CamerasAtTime` 50/301 ×54 INFERRED
- `CameraSequenceManager/Sequence/CamerasAtTime/None` 3/301 ×12 INFERRED [`-1`, `0`, `1`]
- `CameraSequenceManager/Sequence/Length` 46/301 ×50 INFERRED [`300`, `365`, `5235`]
- `CameraSequenceManager/Sequence/Name` 50/301 ×54 INFERRED [`Blasting_01`, `Screenshot positions`, `Sequence 0`]
- `CameraSequenceManager/Sequence/PreviewAudio` 1/301 ×16 INFERRED
- `CameraSequenceManager/Sequence/PreviewAudio/AllKeyframes` 1/301 ×16 INFERRED
- `CameraSequenceManager/Sequence/PreviewAudio/Begin` 1/301 ×16 INFERRED [`1553`, `1669`, `2138`]
- `CameraSequenceManager/Sequence/PreviewAudio/BreakableFirstLastTangents` 1/301 ×16 INFERRED
- `CameraSequenceManager/Sequence/PreviewAudio/FilePath` 1/301 ×16 INFERRED [`E:\Anno7\production\postlaunch\ggj\seque`]
- `CameraSequenceManager/Sequence/PreviewAudio/ID` 1/301 ×16 INFERRED [`50`, `51`, `52`]
- `CameraSequenceManager/Sequence/PreviewAudio/KeyframeTypeVisibility` 1/301 ×16 INFERRED
- `CameraSequenceManager/Sequence/PreviewAudio/KeyframeTypeVisibility/None` 1/301 ×112 INFERRED [`0`]
- `CameraSequenceManager/Sequence/PreviewAudio/Length` 1/301 ×16 INFERRED [`146`, `227`, `302`]
- `CameraSequenceManager/Sequence/PreviewAudio/SameWeightFirstLastTangents` 1/301 ×16 INFERRED
- `CameraSequenceManager/Sequence/PreviewAudioCount` 1/301 ×2 INFERRED [`7`, `9`]
- `CameraSequenceManager/Sequence/SequenceAction` 2/301 ×10 INFERRED
- `CameraSequenceManager/Sequence/SequenceAction/Action` 2/301 ×10 INFERRED
- `CameraSequenceManager/Sequence/SequenceAction/Action/AllKeyframes` 2/301 ×4 INFERRED
- `CameraSequenceManager/Sequence/SequenceAction/Action/AllKeyframes/None` 2/301 ×13 INFERRED
- `CameraSequenceManager/Sequence/SequenceAction/Action/AllKeyframes/None/None` 2/301 ×129 INFERRED
- `CameraSequenceManager/Sequence/SequenceAction/Action/AllKeyframes/None/None/Interpolation` 2/301 ×126 INFERRED [`2`]
- `CameraSequenceManager/Sequence/SequenceAction/Action/AllKeyframes/None/None/ManualTangentMode` 2/301 ×40 INFERRED [`0`]
- `CameraSequenceManager/Sequence/SequenceAction/Action/AllKeyframes/None/None/TangentIn` 1/301 ×123 INFERRED [`-4662126330182107136`, `3207710494`, `3209947456`]
- `CameraSequenceManager/Sequence/SequenceAction/Action/AllKeyframes/None/None/TangentOut` 1/301 ×125 INFERRED [`-4599675940179145887`, `-4672859923758856416`, `1060226845`]
- `CameraSequenceManager/Sequence/SequenceAction/Action/AllKeyframes/None/None/Time` 2/301 ×119 INFERRED [`1241`, `125`, `1531`]
- `CameraSequenceManager/Sequence/SequenceAction/Action/AllKeyframes/None/None/Value` 2/301 ×116 INFERRED [`-1065353216 (f -4)`, `1065353216 (f 1)`, `1082130432 (f 4)`]
- `CameraSequenceManager/Sequence/SequenceAction/Action/BreakableFirstLastTangents` 2/301 ×4 INFERRED [`16843009 (f 0)`, `3 B`]
- `CameraSequenceManager/Sequence/SequenceAction/Action/ExecuteOnScriptCancel` 1/301 ×2 INFERRED [`1`]
- `CameraSequenceManager/Sequence/SequenceAction/Action/ID` 2/301 ×10 INFERRED [`1`, `10`, `26`]
- `CameraSequenceManager/Sequence/SequenceAction/Action/KeyframeTypeVisibility` 2/301 ×4 INFERRED
- `CameraSequenceManager/Sequence/SequenceAction/Action/KeyframeTypeVisibility/None` 2/301 ×28 INFERRED [`0`, `1`]
- `CameraSequenceManager/Sequence/SequenceAction/Action/Length` 2/301 ×4 INFERRED [`300`, `440`, `5335`]
- `CameraSequenceManager/Sequence/SequenceAction/Action/SameWeightFirstLastTangents` 2/301 ×4 INFERRED [`0`, `3 B`]
- `CameraSequenceManager/Sequence/SequenceAction/Action/ScriptPath` 1/301 ×6 INFERRED [`data\eoy21\sessions\maps\green_game_jam\`]
- `CameraSequenceManager/Sequence/SequenceAction/Action/SequenceActionName` 1/301 ×1 INFERRED [`Scene Overlay`]
- `CameraSequenceManager/Sequence/SequenceAction/Action/TimeTick` 2/301 ×10 INFERRED [`0`, `2785`, `4030`]
- `CameraSequenceManager/Sequence/SequenceAction/ActionType` 2/301 ×4 INFERRED [`1`, `2`]
- `CameraSequenceManager/Sequence/SequenceID` 5/301 ×6 INFERRED [`1`, `2`]
- `CameraSequenceManager/SequenceCount` 50/301 ×50 INFERRED [`1`, `2`, `3`]

#### `CoopPingManager` — co-op ping markers (MEASURED)

- `CoopPingManager` 191/301 ×191 MEASURED — co-op ping markers

#### `DiscoveryManager` — discovery state; empty on every island (MEASURED)

- `DiscoveryManager` 301/301 ×301 MEASURED — discovery state; empty on every island

#### `GameObjectManager` — object bookkeeping (MEASURED)

- `GameObjectManager` 301/301 ×301 MEASURED — object bookkeeping
- `GameObjectManager/DynamicObjectGroupCollection` 54/301 ×54 INFERRED — dynamic object groups
- `GameObjectManager/DynamicObjectGroupCollection/ObjectGroups` 54/301 ×54 INFERRED
- `GameObjectManager/GameObjectLabelMap` 301/301 ×301 MEASURED — id -> label map
- `GameObjectManager/GameObjectLabelMap/None` 34/301 ×296 INFERRED [`-9212113033491382180`, `-9212113033491382248`, `-9216616633118752179`]

#### `IncidentManager` — incidents; empty on every island (MEASURED)

- `IncidentManager` 301/301 ×301 MEASURED — incidents; empty on every island

#### `IrrigationManager` — irrigation tiles (Enbesa) (MEASURED)

- `IrrigationManager` 156/301 ×156 MEASURED — irrigation state
- `IrrigationManager/IsInitialized` 52/301 ×52 MEASURED — irrigation grid initialised [`1`]
- `IrrigationManager/m_StaticTileGrid` 155/301 ×155 MEASURED — irrigation tile grid (sparse)
- `IrrigationManager/m_StaticTileGrid/SparseEnabled` 155/301 ×155 INFERRED [`1`]
- `IrrigationManager/m_StaticTileGrid/block` 155/301 ×442 INFERRED
- `IrrigationManager/m_StaticTileGrid/block/default` 155/301 ×155 INFERRED [`0`]
- `IrrigationManager/m_StaticTileGrid/block/mode` 155/301 ×310 INFERRED [`0`, `1`]
- `IrrigationManager/m_StaticTileGrid/block/values` 15/301 ×132 INFERRED [`0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0`]
- `IrrigationManager/m_StaticTileGrid/block/x` 155/301 ×287 INFERRED [`128`, `160`, `192`]
- `IrrigationManager/m_StaticTileGrid/block/y` 155/301 ×287 INFERRED [`128`, `160`, `192`]
- `IrrigationManager/m_StaticTileGrid/x` 52/301 ×52 INFERRED [`128`, `192`, `256`]
- `IrrigationManager/m_StaticTileGrid/y` 52/301 ×52 INFERRED [`128`, `192`, `256`]

#### `IslandManager` — runtime island bookkeeping; empty on every island (MEASURED)

- `IslandManager` 301/301 ×301 MEASURED — runtime island bookkeeping; empty on every island

#### `ItemSessionManager` — items, buffs and item-driven effects (MEASURED)

- `ItemSessionManager` 301/301 ×301 MEASURED — items and buffs
- `ItemSessionManager/AdditionalAreaEffects` 155/301 ×155 INFERRED — area effects added by items
- `ItemSessionManager/AdditionalSessionEffects` 155/301 ×155 INFERRED — session effects added by items
- `ItemSessionManager/AreaBuffs` 301/301 ×301 INFERRED — area buffs
- `ItemSessionManager/AreaBuffs/None` 2/301 ×2 INFERRED [`8193`]
- `ItemSessionManager/DynamicRangeSources` 150/301 ×150 INFERRED — dynamic range sources of items
- `ItemSessionManager/ItemMap` 301/301 ×301 INFERRED — item map
- `ItemSessionManager/ProductItem` 301/301 ×301 INFERRED — product items
- `ItemSessionManager/SessionBuffs` 301/301 ×301 INFERRED — session buffs
- `ItemSessionManager/SessionBuffs/None` 2/301 ×6 INFERRED
- `ItemSessionManager/SessionBuffs/None/value` 2/301 ×3 INFERRED
- `ItemSessionManager/SessionBuffs/None/value/id` 2/301 ×3 INFERRED [`13`, `18`, `8`]
- `ItemSessionManager/SetBuffs` 301/301 ×301 INFERRED — set buffs
- `ItemSessionManager/SpecialItemRewardsEarned` 1/301 ×1 INFERRED
- `ItemSessionManager/TrackedPaths` 155/301 ×155 INFERRED — tracked item paths

#### `LoadingPierManager` — loading piers; empty on every island (MEASURED)

- `LoadingPierManager` 301/301 ×301 MEASURED — loading piers; empty on every island

#### `MemorizeManager` — remembered object state (MEASURED)

- `MemorizeManager` 140/301 ×140 MEASURED — remembered object state

#### `MessageManager` — queued messages; empty on every island (MEASURED)

- `MessageManager` 301/301 ×301 MEASURED — queued messages; empty on every island

#### `MilitaryManager` — military state; empty on every island (MEASURED)

- `MilitaryManager` 301/301 ×301 MEASURED — military state; empty on every island

#### `MinimapManager` — minimap bookkeeping (MEASURED)

- `MinimapManager` 209/301 ×209 MEASURED — minimap bookkeeping

#### `PathManager` — paths; empty on every island (MEASURED)

- `PathManager` 301/301 ×301 MEASURED — paths; empty on every island

#### `RegrowManager` — regrow state (tree map) (MEASURED)

- `RegrowManager` 301/301 ×301 MEASURED — regrow state (tree map)
- `RegrowManager/TreeMap` 301/301 ×301 MEASURED — tree-occupancy bit grid
- `RegrowManager/TreeMap/bits` 301/301 ×301 INFERRED
- `RegrowManager/TreeMap/x` 301/301 ×301 INFERRED [`128`, `192`, `256`]
- `RegrowManager/TreeMap/y` 301/301 ×301 INFERRED [`128`, `192`, `256`]

#### `SeasonManager` — seasons (DLC) (MEASURED)

- `SeasonManager` 94/301 ×94 MEASURED — seasons (DLC)
- `SeasonManager/CurrentSeason` 32/301 ×32 MEASURED — the running season
- `SeasonManager/CurrentSeason/AddedTime` 24/301 ×24 INFERRED [`9223372036854775807`]
- `SeasonManager/NextSeason` 32/301 ×32 MEASURED — the next season
- `SeasonManager/NextSeason/AddedTime` 24/301 ×24 INFERRED [`9223372036854775807`]
- `SeasonManager/OverwriteSeasons` 32/301 ×32 MEASURED — season overrides
- `SeasonManager/SeasonEndTime` 94/301 ×94 MEASURED — season end time [`0`]
- `SeasonManager/SeasonStartTime` 94/301 ×94 MEASURED — season start time [`0`]
- `SeasonManager/UsedSeasons` 32/301 ×32 MEASURED — seasons used on this island

#### `SelectionManager` — stored selections (MEASURED)

- `SelectionManager` 301/301 ×301 MEASURED — stored selections
- `SelectionManager/SelectionGroupController` 300/301 ×300 INFERRED
- `SelectionManager/SelectionGroupController/StoredSelections` 300/301 ×300 INFERRED
- `SelectionManager/SelectionGroupController/StoredSelections/None` 81/301 ×162 INFERRED
- `SelectionManager/SelectionGroupController/StoredSelections/None/value` 81/301 ×81 INFERRED
- `SelectionManager/SelectionGroupController/StoredSelections/None/value/id` 81/301 ×81 INFERRED [`0`]
- `SelectionManager/StoredSelections` 1/301 ×1 INFERRED

#### `SessionCameraManager` — saved cameras (MEASURED)

- `SessionCameraManager` 301/301 ×301 MEASURED — saved cameras
- `SessionCameraManager/EditorSavedCameraStates` 301/301 ×301 INFERRED
- `SessionCameraManager/EditorSavedCameraStates/None` 301/301 ×3,010 INFERRED
- `SessionCameraManager/EditorSavedCameraStates/None/Projection` 301/301 ×3,010 INFERRED
- `SessionCameraManager/EditorSavedCameraStates/None/Projection/AspectRatio` 13/301 ×39 INFERRED [`0`]
- `SessionCameraManager/EditorSavedCameraStates/None/Projection/FOV` 12/301 ×34 INFERRED [`1061876806 (f 0.79279)`, `1061949833 (f 0.797143)`, `1062723973 (f 0.843285)`]
- `SessionCameraManager/EditorSavedCameraStates/None/Projection/FarClip` 13/301 ×39 INFERRED [`1140850688 (f 512)`, `1149239296 (f 1024)`, `1157627904 (f 2048)`]
- `SessionCameraManager/EditorSavedCameraStates/None/Projection/Flags` 301/301 ×3,010 INFERRED [`1`]
- `SessionCameraManager/EditorSavedCameraStates/None/Projection/NearClip` 301/301 ×3,010 INFERRED [`1056964608 (f 0.5)`]
- `SessionCameraManager/EditorSavedCameraStates/None/View` 301/301 ×3,010 INFERRED
- `SessionCameraManager/EditorSavedCameraStates/None/View/At` 13/301 ×39 INFERRED [`128.1808, 2.632515, 77.39018`, `170.0647, 0.894559, 289.3138`, `170.9062, 2.632523, 228.4238`]
- `SessionCameraManager/EditorSavedCameraStates/None/View/Direction` 301/301 ×3,010 INFERRED [`-0.005303, -0.786727, 0.617279`, `-0.130325, -0.893769, -0.429176`, `-0.266093, -0.928069, -0.260544`]
- `SessionCameraManager/EditorSavedCameraStates/None/View/From` 301/301 ×3,010 INFERRED [`100, 100, 0`, `138.0974, 30.50188, 155.774`, `155.0579, 46.75595, 202.2391`]
- `SessionCameraManager/EditorSavedCameraStates/None/View/Up` 301/301 ×3,010 INFERRED [`0, 1, 0`]

#### `SessionCoastManager` — coastline bookkeeping; empty on every island (MEASURED)

- `SessionCoastManager` 301/301 ×301 MEASURED — coastline bookkeeping; empty on every island

#### `SessionCooldownManager` — monument-event cooldown (MEASURED)

- `SessionCooldownManager` 32/301 ×32 MEASURED — monument-event cooldown
- `SessionCooldownManager/MonumentEventArea` 32/301 ×32 MEASURED — monument event area
- `SessionCooldownManager/MonumentEventCooldown` 32/301 ×32 MEASURED — monument event cooldown

#### `SessionEconomyManager` — economy state (MEASURED)

- `SessionEconomyManager` 180/301 ×180 MEASURED — economy state

#### `SessionFreeAreaProductivityManager` — free-area productivity; empty on every island (MEASURED)

- `SessionFreeAreaProductivityManager` 301/301 ×301 MEASURED — free-area productivity; empty on every island

#### `SessionParticipantManager` — participants; empty on every island (MEASURED)

- `SessionParticipantManager` 301/301 ×301 MEASURED — participants; empty on every island

#### `SessionRandomManager` — random/seed state; empty on every island (MEASURED)

- `SessionRandomManager` 301/301 ×301 MEASURED — random/seed state; empty on every island

#### `SessionSettings` — session settings (ambient, time of day, vegetation set) (MEASURED)

- `SessionSettings` 301/301 ×301 MEASURED — session settings
- `SessionSettings/GlobalAmbientName` 301/301 ×301 PROVEN — ambient document stem [`Colony_02`, `Colony_02_new_sb_horizon_bright`, `Colony_02_scenario02`]
- `SessionSettings/HasAirGrid` 27/301 ×27 MEASURED — the island has an air grid [`1`]
- `SessionSettings/PlayableArea` 301/301 ×301 MEASURED — playable rectangle (0,0,0,0 on island documents) [`0, 0, 0, 0`]
- `SessionSettings/TimeOfDay` 28/301 ×28 MEASURED — time of day, float [`1052770305 (f 0.375)`, `1053273621 (f 0.39)`, `1054783568 (f 0.435)`]
- `SessionSettings/VegetationPropSetName` 240/301 ×240 MEASURED — vegetation prop set name [`1701736270`, `3616524016001249091`, `6 B`]

#### `SessionSoundManager` — sound handlers (MEASURED)

- `SessionSoundManager` 301/301 ×301 MEASURED — sound handlers
- `SessionSoundManager/AmbientMoodSoundHandler` 301/301 ×301 INFERRED
- `SessionSoundManager/AmbientMoodSoundHandler/AmbientMoodGrid` 301/301 ×301 INFERRED
- `SessionSoundManager/AmbientMoodSoundHandler/AmbientMoodGrid/DatasetCountGrid` 301/301 ×301 INFERRED
- `SessionSoundManager/AmbientMoodSoundHandler/AmbientMoodGrid/DatasetCountGrid/val` 301/301 ×301 INFERRED
- `SessionSoundManager/AmbientMoodSoundHandler/AmbientMoodGrid/DatasetCountGrid/val/None` 301/301 ×291,264 INFERRED
- `SessionSoundManager/AmbientMoodSoundHandler/AmbientMoodGrid/DatasetCountGrid/val/None/counts` 301/301 ×291,264 INFERRED
- `SessionSoundManager/AmbientMoodSoundHandler/AmbientMoodGrid/DatasetCountGrid/val/None/counts/None` 301/301 ×333,323 INFERRED
- `SessionSoundManager/AmbientMoodSoundHandler/AmbientMoodGrid/DatasetCountGrid/val/None/counts/None/None` 301/301 ×666,646 INFERRED [`0`, `1`, `10`]
- `SessionSoundManager/AmbientMoodSoundHandler/AmbientMoodGrid/DatasetCountGrid/val/None/counts/size` 301/301 ×291,264 INFERRED [`1`, `2`, `3`]
- `SessionSoundManager/AmbientMoodSoundHandler/AmbientMoodGrid/DatasetCountGrid/x` 301/301 ×301 INFERRED [`16`, `24`, `32`]
- `SessionSoundManager/AmbientMoodSoundHandler/AmbientMoodGrid/DatasetCountGrid/y` 301/301 ×301 INFERRED [`16`, `24`, `32`]
- `SessionSoundManager/EnvironmentHandler` 301/301 ×301 INFERRED

#### `SpawnAreaPoints` — spawn areas (MEASURED)

- `SpawnAreaPoints` 301/301 ×301 MEASURED — spawn areas
- `SpawnAreaPoints/None` 602/301 ×9,912 INFERRED [`0`, `1`, `10`]
- `SpawnAreaPoints/None/m_AreaPointGrid` 301/301 ×4,956 INFERRED
- `SpawnAreaPoints/None/m_AreaPointGrid/None` 260/301 ×21,086 INFERRED
- `SpawnAreaPoints/None/m_AreaRect` 301/301 ×4,956 INFERRED
- `SpawnAreaPoints/None/m_AreaRect/None` 262/301 ×21,566 INFERRED [`0, 0, 0, 0`, `1`, `10`]
- `SpawnAreaPoints/None/m_XSize` 301/301 ×4,956 INFERRED [`128`, `192`, `256`]
- `SpawnAreaPoints/None/m_YSize` 301/301 ×4,956 INFERRED [`128`, `192`, `256`]

#### `StreetOverlayManager` — street overlay; empty on every island (MEASURED)

- `StreetOverlayManager` 301/301 ×301 MEASURED — street overlay; empty on every island

#### `TerrainManager` — the island's session terrain (MEASURED)

- `TerrainManager` 301/301 ×301 MEASURED — session terrain of the island
- `TerrainManager/HeightMap` 301/301 ×301 INFERRED
- `TerrainManager/HeightMap/Height` 301/301 ×301 INFERRED [`129`, `1537`, `257`]
- `TerrainManager/HeightMap/HeightMap` 301/301 ×301 INFERRED
- `TerrainManager/HeightMap/Width` 301/301 ×301 INFERRED [`129`, `1537`, `257`]
- `TerrainManager/WorldSize` 301/301 ×301 INFERRED [`1099511628032`, `1374389535040`, `1649267442048`]

#### `VisitorManager` — visitors; empty on every island (MEASURED)

- `VisitorManager` 301/301 ×301 MEASURED — visitors; empty on every island

#### `WaterManager` — water manager state (MEASURED)

- `WaterManager` 39/301 ×39 MEASURED — water manager state

#### `WorkforceTransferManager` — workforce transfer (MEASURED)

- `WorkforceTransferManager` 301/301 ×301 MEASURED — workforce transfer
- `WorkforceTransferManager/ParticipantData` 301/301 ×301 INFERRED

#### `WorldManager` — the island's per-cell world grids (MEASURED)

- `WorldManager` 301/301 ×301 MEASURED — world grids
- `WorldManager/AirBlockerGrid` 27/301 ×27 INFERRED — cells where air units are blocked (1 bit per cell)
- `WorldManager/AirBlockerGrid/bits` 27/301 ×27 INFERRED
- `WorldManager/AirBlockerGrid/x` 27/301 ×27 INFERRED [`128`, `192`, `256`]
- `WorldManager/AirBlockerGrid/y` 27/301 ×27 INFERRED [`128`, `192`, `256`]
- `WorldManager/EnvironmentGrid` 301/301 ×301 MEASURED — environment value grid (1 value per 4x4 cells)
- `WorldManager/EnvironmentGrid/EnvironmentGRid` 301/301 ×301 INFERRED
- `WorldManager/EnvironmentGrid/EnvironmentGRid/val` 301/301 ×301 INFERRED
- `WorldManager/EnvironmentGrid/EnvironmentGRid/x` 301/301 ×301 INFERRED [`16`, `192`, `32`]
- `WorldManager/EnvironmentGrid/EnvironmentGRid/y` 301/301 ×301 INFERRED [`16`, `192`, `32`]
- `WorldManager/RiverGrid` 301/301 ×301 PROVEN — river bit grid (1 bit per cell)
- `WorldManager/RiverGrid/bits` 301/301 ×301 INFERRED
- `WorldManager/RiverGrid/x` 301/301 ×301 INFERRED [`128`, `192`, `256`]
- `WorldManager/RiverGrid/y` 301/301 ×301 INFERRED [`128`, `192`, `256`]
- `WorldManager/StreetMap` 301/301 ×301 MEASURED — street assignment grid + sparse variant maps
- `WorldManager/StreetMap/StreetID` 301/301 ×301 MEASURED — one street id per cell
- `WorldManager/StreetMap/StreetID/val` 301/301 ×301 INFERRED
- `WorldManager/StreetMap/StreetID/x` 301/301 ×301 INFERRED [`128`, `192`, `256`]
- `WorldManager/StreetMap/StreetID/y` 301/301 ×301 INFERRED [`128`, `192`, `256`]
- `WorldManager/StreetMap/V2_VarMapData` 121/301 ×121 MEASURED — sparse per-cell variant map, v2 layout
- `WorldManager/StreetMap/V2_VarMapData/SparseEnabled` 121/301 ×121 INFERRED [`1`]
- `WorldManager/StreetMap/V2_VarMapData/block` 121/301 ×393 INFERRED
- `WorldManager/StreetMap/V2_VarMapData/block/default` 121/301 ×121 INFERRED
- `WorldManager/StreetMap/V2_VarMapData/block/default/None` 121/301 ×121 INFERRED
- `WorldManager/StreetMap/V2_VarMapData/block/mode` 121/301 ×242 INFERRED [`0`, `1`]
- `WorldManager/StreetMap/V2_VarMapData/block/values` 23/301 ×151 INFERRED
- `WorldManager/StreetMap/V2_VarMapData/block/values/None` 23/301 ×38,656 INFERRED
- `WorldManager/StreetMap/V2_VarMapData/block/values/None/data` 23/301 ×4,743 INFERRED [`259`, `260`, `274`]
- `WorldManager/StreetMap/V2_VarMapData/block/x` 121/301 ×272 INFERRED [`112`, `128`, `144`]
- `WorldManager/StreetMap/V2_VarMapData/block/y` 121/301 ×271 INFERRED [`112`, `128`, `144`]
- `WorldManager/StreetMap/V2_VarMapData/x` 121/301 ×121 INFERRED [`128`, `192`, `256`]
- `WorldManager/StreetMap/V2_VarMapData/y` 121/301 ×121 INFERRED [`128`, `192`, `256`]
- `WorldManager/StreetMap/VarMapData` 179/301 ×179 MEASURED — sparse per-cell variant map (blocks + default)
- `WorldManager/StreetMap/VarMapData/SparseEnabled` 179/301 ×179 INFERRED [`1`]
- `WorldManager/StreetMap/VarMapData/block` 179/301 ×526 INFERRED
- `WorldManager/StreetMap/VarMapData/block/default` 179/301 ×179 INFERRED
- `WorldManager/StreetMap/VarMapData/block/default/None` 179/301 ×179 INFERRED
- `WorldManager/StreetMap/VarMapData/block/mode` 179/301 ×358 INFERRED [`0`, `1`]
- `WorldManager/StreetMap/VarMapData/block/values` 13/301 ×168 INFERRED
- `WorldManager/StreetMap/VarMapData/block/values/None` 13/301 ×43,008 INFERRED
- `WorldManager/StreetMap/VarMapData/block/values/None/data` 13/301 ×7,556 INFERRED [`131`, `133`, `146`]
- `WorldManager/StreetMap/VarMapData/block/x` 179/301 ×347 INFERRED [`112`, `128`, `144`]
- `WorldManager/StreetMap/VarMapData/block/y` 179/301 ×347 INFERRED [`112`, `128`, `144`]
- `WorldManager/StreetMap/VarMapData/x` 179/301 ×179 INFERRED [`128`, `192`, `256`]
- `WorldManager/StreetMap/VarMapData/y` 179/301 ×179 INFERRED [`128`, `192`, `256`]
- `WorldManager/StreetMap/m_QuayReplacementExecuted` 121/301 ×121 MEASURED — quay-replacement flag [`1`]
- `WorldManager/Water` 301/301 ×301 PROVEN — water bit grid (1 bit per cell)
- `WorldManager/Water/bits` 301/301 ×301 INFERRED
- `WorldManager/Water/x` 301/301 ×301 INFERRED [`128`, `192`, `256`]
- `WorldManager/Water/y` 301/301 ×301 INFERRED [`128`, `192`, `256`]

### 4. Optional paths — generated listing summarised, see §N
#### rd3d: 32 of 111 paths are not on every island

- `PropGrid/FileNames/None` 287/301 [`data/dlc01/graphics/props/terrain_props/`, `data/graphics/props/fences/chain_fence_0`, `data/graphics/props/furniture/chair_01.p`]
- `PropGrid/Instances/None` 287/301
- `PropGrid/Instances/None/AdaptTerrainHeight` 258/301 [`1`]
- `PropGrid/Instances/None/Color` 287/301 [`0.508929, 0.508929, 0.508929, 1`, `0.513313, 0.513313, 0.513313, 1`, `0.578075, 0.578075, 0.578075, 1`]
- `PropGrid/Instances/None/Index` 287/301 [`0`, `1`, `2`]
- `PropGrid/Instances/None/Position` 287/301 [`38.85308, 3.019913, 15.23811`, `39.26959, 2.768903, 14.63349`, `39.89249, 3.169451, 15.26145`]
- `PropGrid/Instances/None/Rotation` 287/301 [`0, -0.023584, -0, -0.999722`, `0, -0.160851, -0, 0.986979`, `0, -0.164256, -0, -0.986418`]
- `PropGrid/Instances/None/Scale` 287/301 [`0.826602, 0.826602, 0.826602`, `0.838541, 0.838541, 0.838541`, `0.841848, 0.841848, 0.841848`]
- `Terrain/Flags` 3/301 [`10`, `5`, `9`]
- `Terrain/Levels/None/HasMeshArray` 300/301
- `Terrain/Levels/None/HasMeshArray/bits` 300/301
- `Terrain/Levels/None/HasMeshArray/x` 300/301 [`1`, `128`, `16`]
- `Terrain/Levels/None/HasMeshArray/y` 300/301 [`1`, `128`, `16`]
- `Terrain/Levels/None/MaxYArray` 300/301
- `Terrain/Levels/None/MaxYArray/height` 300/301 [`1`, `128`, `16`]
- `Terrain/Levels/None/MaxYArray/map` 300/301
- `Terrain/Levels/None/MaxYArray/width` 300/301 [`1`, `128`, `16`]
- `Terrain/Levels/None/MinYArray` 300/301
- `Terrain/Levels/None/MinYArray/height` 300/301 [`1`, `128`, `16`]
- `Terrain/Levels/None/MinYArray/map` 300/301
- `Terrain/Levels/None/MinYArray/width` 300/301 [`1`, `128`, `16`]
- `Terrain/Levels/None/Nodes` 1/301
- `Terrain/Levels/None/Nodes/None` 1/301
- `Terrain/Levels/None/Nodes/None/HasMesh` 1/301 [`1`]
- `Terrain/Levels/None/Nodes/None/MaxY` 1/301 [`-1`, `-2`, `-3`]
- `Terrain/Levels/None/Nodes/None/MinY` 1/301 [`-1`, `-2`, `-3`]
- `Terrain/Levels/None/Nodes/None/l` 1/301 [`1`, `2`, `3`]
- `Terrain/Levels/None/Nodes/None/x` 1/301 [`1`, `10`, `11`]
- `Terrain/Levels/None/Nodes/None/z` 1/301 [`1`, `10`, `11`]
- `Terrain/Levels/None/Version` 300/301 [`1`]
- `Terrain/MaterialSetFileName` 203/301 [`data/config/engine/material_sets/colony0`, `data/config/engine/material_sets/colony_`, `data/config/engine/material_sets/south_a`]
- `Terrain/MinMeshLevel` 300/301 [`2`]

#### gamedata: 187 of 297 paths are not on every island

- `GameSessionManager/AnimalManager/HerdAreas/None` 166/301
- `GameSessionManager/AnimalManager/HerdAreas/None/BBox` 166/301 [`0, 0, 0, 0`]
- `GameSessionManager/AnimalManager/HerdAreas/None/CellsCount` 166/301 [`1943`, `195`, `2095`]
- `GameSessionManager/AnimalManager/HerdAreas/None/ConstructionArea` 119/301 [`0`]
- `GameSessionManager/AnimalManager/HerdAreas/None/DangerPoints` 166/301
- `GameSessionManager/AnimalManager/HerdAreas/None/DangerPoints/None` 157/301 [`1288490189220`, `1288490189236`, `1288490189244`]
- `GameSessionManager/AnimalManager/HerdAreas/None/DangerPoints/size` 157/301 [`10`, `11`, `12`]
- `GameSessionManager/AnimalManager/HerdAreas/None/RandomPoint` 166/301 [`1352914698587`, `1357209665948`, `1382979469737`]
- `GameSessionManager/AreaIDs/SparseEnabled` 84/301 [`1`]
- `GameSessionManager/AreaIDs/block` 84/301
- `GameSessionManager/AreaIDs/block/default` 84/301 [`0`, `1`, `16385`]
- `GameSessionManager/AreaIDs/block/mode` 84/301 [`0`, `1`, `2`]
- `GameSessionManager/AreaIDs/block/values` 65/301 [`0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0`, `0, 0, 0, 0, 0, 0, 2.015625, 2.019531, 0,`, `0, 0, 0, 0, 0, 0, 2.019531, 2.019531, 0,`]
- `GameSessionManager/AreaIDs/block/x` 84/301 [`112`, `128`, `144`]
- `GameSessionManager/AreaIDs/block/y` 84/301 [`112`, `128`, `144`]
- `GameSessionManager/AreaIDs/val` 217/301
- `GameSessionManager/CSelectionCursorManager` 84/301
- `GameSessionManager/CSlotManager/SnapPartner/None` 2/301 [`-9210951949212450371`, `-9210951949212450374`, `-9210951949212450413`]
- `GameSessionManager/CameraSequenceManager/Sequence` 50/301
- `GameSessionManager/CameraSequenceManager/Sequence/ActionCount` 2/301 [`1`, `3`, `6`]
- `GameSessionManager/CameraSequenceManager/Sequence/Asset` 1/301
- `GameSessionManager/CameraSequenceManager/Sequence/Asset/AllKeyframes` 1/301
- `GameSessionManager/CameraSequenceManager/Sequence/Asset/AllKeyframes/None` 1/301
- `GameSessionManager/CameraSequenceManager/Sequence/Asset/AllKeyframes/None/None` 1/301
- `GameSessionManager/CameraSequenceManager/Sequence/Asset/AllKeyframes/None/None/Interpolation` 1/301 [`2`]
- `GameSessionManager/CameraSequenceManager/Sequence/Asset/AllKeyframes/None/None/ManualTangentMode` 1/301 [`0`]
- `GameSessionManager/CameraSequenceManager/Sequence/Asset/AllKeyframes/None/None/TangentIn` 1/301 [`-4610300974181815264`, `3190094416`, `3191958560`]
- `GameSessionManager/CameraSequenceManager/Sequence/Asset/AllKeyframes/None/None/TangentOut` 1/301 [`-4499333864807633888`, `-4500519722449912904`, `-4513242858697692128`]
- `GameSessionManager/CameraSequenceManager/Sequence/Asset/AllKeyframes/None/None/Time` 1/301 [`100`, `110`, `29`]
- `GameSessionManager/CameraSequenceManager/Sequence/Asset/AllKeyframes/None/None/Value` 1/301 [`-1069785728 (f -2.943207)`, `-1074307560 (f -1.932559)`, `1071036016 (f 1.677443)`]
- `GameSessionManager/CameraSequenceManager/Sequence/Asset/Begin` 1/301 [`139`, `163`, `173`]
- `GameSessionManager/CameraSequenceManager/Sequence/Asset/BreakableFirstLastTangents` 1/301 [`7 B`]
- `GameSessionManager/CameraSequenceManager/Sequence/Asset/ID` 1/301 [`10`, `11`, `12`]
- `GameSessionManager/CameraSequenceManager/Sequence/Asset/KeyframeTypeVisibility` 1/301
- `GameSessionManager/CameraSequenceManager/Sequence/Asset/KeyframeTypeVisibility/None` 1/301 [`0`, `1`]
- `GameSessionManager/CameraSequenceManager/Sequence/Asset/Length` 1/301 [`300`, `807`]
- `GameSessionManager/CameraSequenceManager/Sequence/Asset/Owner` 1/301
- `GameSessionManager/CameraSequenceManager/Sequence/Asset/SameWeightFirstLastTangents` 1/301 [`7 B`]
- `GameSessionManager/CameraSequenceManager/Sequence/Asset/animationStarts` 1/301
- `GameSessionManager/CameraSequenceManager/Sequence/Asset/animationStarts/None` 1/301 [`0`, `1090`, `16`]
- `GameSessionManager/CameraSequenceManager/Sequence/Asset/id` 1/301 [`10`, `11`, `12`]
- `GameSessionManager/CameraSequenceManager/Sequence/Asset/objectlink` 1/301 [`-9215455823717728238`, `-9215490728916942658`, `-9215490733211910032`]
- `GameSessionManager/CameraSequenceManager/Sequence/AssetCount` 1/301 [`18`]
- `GameSessionManager/CameraSequenceManager/Sequence/Cam` 46/301
- `GameSessionManager/CameraSequenceManager/Sequence/Cam/AllKeyframes` 46/301
- `GameSessionManager/CameraSequenceManager/Sequence/Cam/AllKeyframes/None` 46/301
- `GameSessionManager/CameraSequenceManager/Sequence/Cam/AllKeyframes/None/None` 45/301
- `GameSessionManager/CameraSequenceManager/Sequence/Cam/AllKeyframes/None/None/Interpolation` 45/301 [`2`]
- `GameSessionManager/CameraSequenceManager/Sequence/Cam/AllKeyframes/None/None/ManualTangentMode` 45/301 [`0`]
- `GameSessionManager/CameraSequenceManager/Sequence/Cam/AllKeyframes/None/None/TangentIn` 45/301 [`-4521191878916378880`, `-4542880089373368512`, `-4562106836894875648`]
- `GameSessionManager/CameraSequenceManager/Sequence/Cam/AllKeyframes/None/None/TangentOut` 45/301 [`-4529689868997900512`, `-4544804236870578632`, `-4544855913915266576`]
- `GameSessionManager/CameraSequenceManager/Sequence/Cam/AllKeyframes/None/None/Time` 5/301 [`1131`, `1381`, `1650`]
- `GameSessionManager/CameraSequenceManager/Sequence/Cam/AllKeyframes/None/None/Value` 45/301 [`1061752795 (f 0.785398)`, `1101807959 (f 21.5319)`, `1107871705 (f 34.19516)`]
- `GameSessionManager/CameraSequenceManager/Sequence/Cam/Begin` 1/301 [`2567`, `3510`]
- `GameSessionManager/CameraSequenceManager/Sequence/Cam/BreakableFirstLastTangents` 46/301 [`7 B`]
- `GameSessionManager/CameraSequenceManager/Sequence/Cam/ID` 36/301 [`1`, `2`, `24`]
- `GameSessionManager/CameraSequenceManager/Sequence/Cam/KeyframeTypeVisibility` 46/301
- `GameSessionManager/CameraSequenceManager/Sequence/Cam/KeyframeTypeVisibility/None` 46/301 [`0`, `1`]
- `GameSessionManager/CameraSequenceManager/Sequence/Cam/Length` 46/301 [`1725`, `2699`, `2712`]
- `GameSessionManager/CameraSequenceManager/Sequence/Cam/SameWeightFirstLastTangents` 46/301 [`7 B`]
- `GameSessionManager/CameraSequenceManager/Sequence/CamCount` 46/301 [`1`, `2`, `3`]
- `GameSessionManager/CameraSequenceManager/Sequence/CamerasAtTime` 50/301
- `GameSessionManager/CameraSequenceManager/Sequence/CamerasAtTime/None` 3/301 [`-1`, `0`, `1`]
- `GameSessionManager/CameraSequenceManager/Sequence/Length` 46/301 [`300`, `365`, `5235`]
- `GameSessionManager/CameraSequenceManager/Sequence/Name` 50/301 [`Blasting_01`, `Screenshot positions`, `Sequence 0`]
- `GameSessionManager/CameraSequenceManager/Sequence/PreviewAudio` 1/301
- `GameSessionManager/CameraSequenceManager/Sequence/PreviewAudio/AllKeyframes` 1/301
- `GameSessionManager/CameraSequenceManager/Sequence/PreviewAudio/Begin` 1/301 [`1553`, `1669`, `2138`]
- `GameSessionManager/CameraSequenceManager/Sequence/PreviewAudio/BreakableFirstLastTangents` 1/301
- `GameSessionManager/CameraSequenceManager/Sequence/PreviewAudio/FilePath` 1/301 [`E:\Anno7\production\postlaunch\ggj\seque`]
- `GameSessionManager/CameraSequenceManager/Sequence/PreviewAudio/ID` 1/301 [`50`, `51`, `52`]
- `GameSessionManager/CameraSequenceManager/Sequence/PreviewAudio/KeyframeTypeVisibility` 1/301
- `GameSessionManager/CameraSequenceManager/Sequence/PreviewAudio/KeyframeTypeVisibility/None` 1/301 [`0`]
- `GameSessionManager/CameraSequenceManager/Sequence/PreviewAudio/Length` 1/301 [`146`, `227`, `302`]
- `GameSessionManager/CameraSequenceManager/Sequence/PreviewAudio/SameWeightFirstLastTangents` 1/301
- `GameSessionManager/CameraSequenceManager/Sequence/PreviewAudioCount` 1/301 [`7`, `9`]
- `GameSessionManager/CameraSequenceManager/Sequence/SequenceAction` 2/301
- `GameSessionManager/CameraSequenceManager/Sequence/SequenceAction/Action` 2/301
- `GameSessionManager/CameraSequenceManager/Sequence/SequenceAction/Action/AllKeyframes` 2/301
- `GameSessionManager/CameraSequenceManager/Sequence/SequenceAction/Action/AllKeyframes/None` 2/301
- `GameSessionManager/CameraSequenceManager/Sequence/SequenceAction/Action/AllKeyframes/None/None` 2/301
- `GameSessionManager/CameraSequenceManager/Sequence/SequenceAction/Action/AllKeyframes/None/None/Interpolation` 2/301 [`2`]
- `GameSessionManager/CameraSequenceManager/Sequence/SequenceAction/Action/AllKeyframes/None/None/ManualTangentMode` 2/301 [`0`]
- `GameSessionManager/CameraSequenceManager/Sequence/SequenceAction/Action/AllKeyframes/None/None/TangentIn` 1/301 [`-4662126330182107136`, `3207710494`, `3209947456`]
- `GameSessionManager/CameraSequenceManager/Sequence/SequenceAction/Action/AllKeyframes/None/None/TangentOut` 1/301 [`-4599675940179145887`, `-4672859923758856416`, `1060226845`]
- `GameSessionManager/CameraSequenceManager/Sequence/SequenceAction/Action/AllKeyframes/None/None/Time` 2/301 [`1241`, `125`, `1531`]
- `GameSessionManager/CameraSequenceManager/Sequence/SequenceAction/Action/AllKeyframes/None/None/Value` 2/301 [`-1065353216 (f -4)`, `1065353216 (f 1)`, `1082130432 (f 4)`]
- `GameSessionManager/CameraSequenceManager/Sequence/SequenceAction/Action/BreakableFirstLastTangents` 2/301 [`16843009 (f 0)`, `3 B`]
- `GameSessionManager/CameraSequenceManager/Sequence/SequenceAction/Action/ExecuteOnScriptCancel` 1/301 [`1`]
- `GameSessionManager/CameraSequenceManager/Sequence/SequenceAction/Action/ID` 2/301 [`1`, `10`, `26`]
- `GameSessionManager/CameraSequenceManager/Sequence/SequenceAction/Action/KeyframeTypeVisibility` 2/301
- `GameSessionManager/CameraSequenceManager/Sequence/SequenceAction/Action/KeyframeTypeVisibility/None` 2/301 [`0`, `1`]
- `GameSessionManager/CameraSequenceManager/Sequence/SequenceAction/Action/Length` 2/301 [`300`, `440`, `5335`]
- `GameSessionManager/CameraSequenceManager/Sequence/SequenceAction/Action/SameWeightFirstLastTangents` 2/301 [`0`, `3 B`]
- `GameSessionManager/CameraSequenceManager/Sequence/SequenceAction/Action/ScriptPath` 1/301 [`data\eoy21\sessions\maps\green_game_jam\`]
- `GameSessionManager/CameraSequenceManager/Sequence/SequenceAction/Action/SequenceActionName` 1/301 [`Scene Overlay`]
- `GameSessionManager/CameraSequenceManager/Sequence/SequenceAction/Action/TimeTick` 2/301 [`0`, `2785`, `4030`]
- `GameSessionManager/CameraSequenceManager/Sequence/SequenceAction/ActionType` 2/301 [`1`, `2`]
- `GameSessionManager/CameraSequenceManager/Sequence/SequenceID` 5/301 [`1`, `2`]
- `GameSessionManager/CameraSequenceManager/SequenceCount` 50/301 [`1`, `2`, `3`]
- `GameSessionManager/CoopPingManager` 191/301
- `GameSessionManager/GameObjectManager/DynamicObjectGroupCollection` 54/301
- `GameSessionManager/GameObjectManager/DynamicObjectGroupCollection/ObjectGroups` 54/301
- `GameSessionManager/GameObjectManager/GameObjectLabelMap/None` 34/301 [`-9212113033491382180`, `-9212113033491382248`, `-9216616633118752179`]
- `GameSessionManager/IrrigationManager` 156/301
- `GameSessionManager/IrrigationManager/IsInitialized` 52/301 [`1`]
- `GameSessionManager/IrrigationManager/m_StaticTileGrid` 155/301
- `GameSessionManager/IrrigationManager/m_StaticTileGrid/SparseEnabled` 155/301 [`1`]
- `GameSessionManager/IrrigationManager/m_StaticTileGrid/block` 155/301
- `GameSessionManager/IrrigationManager/m_StaticTileGrid/block/default` 155/301 [`0`]
- `GameSessionManager/IrrigationManager/m_StaticTileGrid/block/mode` 155/301 [`0`, `1`]
- `GameSessionManager/IrrigationManager/m_StaticTileGrid/block/values` 15/301 [`0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0`]
- `GameSessionManager/IrrigationManager/m_StaticTileGrid/block/x` 155/301 [`128`, `160`, `192`]
- `GameSessionManager/IrrigationManager/m_StaticTileGrid/block/y` 155/301 [`128`, `160`, `192`]
- `GameSessionManager/IrrigationManager/m_StaticTileGrid/x` 52/301 [`128`, `192`, `256`]
- `GameSessionManager/IrrigationManager/m_StaticTileGrid/y` 52/301 [`128`, `192`, `256`]
- `GameSessionManager/ItemSessionManager/AdditionalAreaEffects` 155/301
- `GameSessionManager/ItemSessionManager/AdditionalSessionEffects` 155/301
- `GameSessionManager/ItemSessionManager/AreaBuffs/None` 2/301 [`8193`]
- `GameSessionManager/ItemSessionManager/DynamicRangeSources` 150/301
- `GameSessionManager/ItemSessionManager/SessionBuffs/None` 2/301
- `GameSessionManager/ItemSessionManager/SessionBuffs/None/value` 2/301
- `GameSessionManager/ItemSessionManager/SessionBuffs/None/value/id` 2/301 [`13`, `18`, `8`]
- `GameSessionManager/ItemSessionManager/SpecialItemRewardsEarned` 1/301
- `GameSessionManager/ItemSessionManager/TrackedPaths` 155/301
- `GameSessionManager/MemorizeManager` 140/301
- `GameSessionManager/MinimapManager` 209/301
- `GameSessionManager/SeasonManager` 94/301
- `GameSessionManager/SeasonManager/CurrentSeason` 32/301
- `GameSessionManager/SeasonManager/CurrentSeason/AddedTime` 24/301 [`9223372036854775807`]
- `GameSessionManager/SeasonManager/NextSeason` 32/301
- `GameSessionManager/SeasonManager/NextSeason/AddedTime` 24/301 [`9223372036854775807`]
- `GameSessionManager/SeasonManager/OverwriteSeasons` 32/301
- `GameSessionManager/SeasonManager/SeasonEndTime` 94/301 [`0`]
- `GameSessionManager/SeasonManager/SeasonStartTime` 94/301 [`0`]
- `GameSessionManager/SeasonManager/UsedSeasons` 32/301
- `GameSessionManager/SelectionManager/SelectionGroupController` 300/301
- `GameSessionManager/SelectionManager/SelectionGroupController/StoredSelections` 300/301
- `GameSessionManager/SelectionManager/SelectionGroupController/StoredSelections/None` 81/301
- `GameSessionManager/SelectionManager/SelectionGroupController/StoredSelections/None/value` 81/301
- `GameSessionManager/SelectionManager/SelectionGroupController/StoredSelections/None/value/id` 81/301 [`0`]
- `GameSessionManager/SelectionManager/StoredSelections` 1/301
- `GameSessionManager/SessionCameraManager/EditorSavedCameraStates/None/Projection/AspectRatio` 13/301 [`0`]
- `GameSessionManager/SessionCameraManager/EditorSavedCameraStates/None/Projection/FOV` 12/301 [`1061876806 (f 0.79279)`, `1061949833 (f 0.797143)`, `1062723973 (f 0.843285)`]
- `GameSessionManager/SessionCameraManager/EditorSavedCameraStates/None/Projection/FarClip` 13/301 [`1140850688 (f 512)`, `1149239296 (f 1024)`, `1157627904 (f 2048)`]
- `GameSessionManager/SessionCameraManager/EditorSavedCameraStates/None/View/At` 13/301 [`128.1808, 2.632515, 77.39018`, `170.0647, 0.894559, 289.3138`, `170.9062, 2.632523, 228.4238`]
- `GameSessionManager/SessionCooldownManager` 32/301
- `GameSessionManager/SessionCooldownManager/MonumentEventArea` 32/301
- `GameSessionManager/SessionCooldownManager/MonumentEventCooldown` 32/301
- `GameSessionManager/SessionEconomyManager` 180/301
- `GameSessionManager/SessionSettings/HasAirGrid` 27/301 [`1`]
- `GameSessionManager/SessionSettings/TimeOfDay` 28/301 [`1052770305 (f 0.375)`, `1053273621 (f 0.39)`, `1054783568 (f 0.435)`]
- `GameSessionManager/SessionSettings/VegetationPropSetName` 240/301 [`1701736270`, `3616524016001249091`, `6 B`]
- `GameSessionManager/SpawnAreaPoints/None/m_AreaPointGrid/None` 260/301
- `GameSessionManager/SpawnAreaPoints/None/m_AreaRect/None` 262/301 [`0, 0, 0, 0`, `1`, `10`]
- `GameSessionManager/WaterManager` 39/301
- `GameSessionManager/WorldManager/AirBlockerGrid` 27/301
- `GameSessionManager/WorldManager/AirBlockerGrid/bits` 27/301
- `GameSessionManager/WorldManager/AirBlockerGrid/x` 27/301 [`128`, `192`, `256`]
- `GameSessionManager/WorldManager/AirBlockerGrid/y` 27/301 [`128`, `192`, `256`]
- `GameSessionManager/WorldManager/StreetMap/V2_VarMapData` 121/301
- `GameSessionManager/WorldManager/StreetMap/V2_VarMapData/SparseEnabled` 121/301 [`1`]
- `GameSessionManager/WorldManager/StreetMap/V2_VarMapData/block` 121/301
- `GameSessionManager/WorldManager/StreetMap/V2_VarMapData/block/default` 121/301
- `GameSessionManager/WorldManager/StreetMap/V2_VarMapData/block/default/None` 121/301
- `GameSessionManager/WorldManager/StreetMap/V2_VarMapData/block/mode` 121/301 [`0`, `1`]
- `GameSessionManager/WorldManager/StreetMap/V2_VarMapData/block/values` 23/301
- `GameSessionManager/WorldManager/StreetMap/V2_VarMapData/block/values/None` 23/301
- `GameSessionManager/WorldManager/StreetMap/V2_VarMapData/block/values/None/data` 23/301 [`259`, `260`, `274`]
- `GameSessionManager/WorldManager/StreetMap/V2_VarMapData/block/x` 121/301 [`112`, `128`, `144`]
- `GameSessionManager/WorldManager/StreetMap/V2_VarMapData/block/y` 121/301 [`112`, `128`, `144`]
- `GameSessionManager/WorldManager/StreetMap/V2_VarMapData/x` 121/301 [`128`, `192`, `256`]
- `GameSessionManager/WorldManager/StreetMap/V2_VarMapData/y` 121/301 [`128`, `192`, `256`]
- `GameSessionManager/WorldManager/StreetMap/VarMapData` 179/301
- `GameSessionManager/WorldManager/StreetMap/VarMapData/SparseEnabled` 179/301 [`1`]
- `GameSessionManager/WorldManager/StreetMap/VarMapData/block` 179/301
- `GameSessionManager/WorldManager/StreetMap/VarMapData/block/default` 179/301
- `GameSessionManager/WorldManager/StreetMap/VarMapData/block/default/None` 179/301
- `GameSessionManager/WorldManager/StreetMap/VarMapData/block/mode` 179/301 [`0`, `1`]
- `GameSessionManager/WorldManager/StreetMap/VarMapData/block/values` 13/301
- `GameSessionManager/WorldManager/StreetMap/VarMapData/block/values/None` 13/301
- `GameSessionManager/WorldManager/StreetMap/VarMapData/block/values/None/data` 13/301 [`131`, `133`, `146`]
- `GameSessionManager/WorldManager/StreetMap/VarMapData/block/x` 179/301 [`112`, `128`, `144`]
- `GameSessionManager/WorldManager/StreetMap/VarMapData/block/y` 179/301 [`112`, `128`, `144`]
- `GameSessionManager/WorldManager/StreetMap/VarMapData/x` 179/301 [`128`, `192`, `256`]
- `GameSessionManager/WorldManager/StreetMap/VarMapData/y` 179/301 [`128`, `192`, `256`]
- `GameSessionManager/WorldManager/StreetMap/m_QuayReplacementExecuted` 121/301 [`1`]

## 13. Session map audit — `.a7te`, `.a7tinfo`, session `gamedata.data` (2026-11-07, condensed)

Source: `island/SESSION-AUDIT-maps.md` — 71 maps under `data\sessions-fdb-xml\maps\{campaign,pool}`, FileDBReader 3.0.3 + interpreters (`map_Gamedata.xml`, `a7tinfo.xml`); `.a7te` plain XML. Same row format as §12 (maps instead of islands). Float fields typed `Int32` show the bit pattern, e.g. `1116471296` (f32 70). Totals `a7te` 11, `a7tinfo` 29, `gamedata` 325 paths.

### 0. Findings

- **71 maps**, one session document each; the map sizes are 1408, 1536, 1600, 1664, 1856, 2048, 2560 cells.
- **1,400 island/ship slots** in total (`ElementType` 1 = random island, 2 = ship).
- **4 maps name their islands** (`MapFilePath`); the other 67 are pool templates that pick by `Config/Type/id`.
- Every map carries the same 36 `GameSessionManager` managers. 22 of them have no child element in any map: `AIUnitManager`, `ActiveTradeManager`, `AnimalManager`, `AreaLinks`, `AreaManager`, `BlueprintManager`, `CSlotManager`, `DiscoveryManager`, `IncidentManager`, `IslandManager`, `LoadingPierManager`, `MessageManager`, `MilitaryManager`, `PathManager`, `RegrowManager`, `SessionCoastManager`, `SessionEconomyManager`, `SessionFreeAreaProductivityManager`, `SessionParticipantManager`, `SessionRandomManager`, `StreetOverlayManager`, `VisitorManager`.
- The session height field is always `2·Size + 1` per edge (`Width` and `Height` domains are exactly the doubled size set + 1).
- `Water` and `RiverGrid` are bit grids of `Size²/8` bytes; `AreaIDs/val` is always two ints per cell;
  `EnvironmentGrid` is `(Size/4)²` values.
- 211 of the 325 `gamedata` paths are optional, and every one of them is a map-specific object or editor
  annotation under `AreaManagerData/.../AreaObjectManager`.

### 1. Map index — generated listing summarised, see §N
### 2. `a7te` — the editor level

- `AnnoEditorLevel` 71/71 ×71 PROVEN — editor level root
- `ChunkSize` 71/71 ×71 PROVEN — editor chunk edge, 64 cells
- `ChunkSize/X` 71/71 ×71 PROVEN — size x [`64`]
- `ChunkSize/Z` 71/71 ×71 PROVEN — size z [`64`]
- `Chunks` 71/71 ×71 PROVEN — present chunk list
- `Chunks/Column` 71/71 ×2,115 PROVEN — one chunk column
- `Chunks/Column/Chunk` 71/71 ×64,961 PROVEN — one 64x64 chunk, `XxZ` [`0x0`, `0x1`, `0x10`]
- `Dimensions` 71/71 ×71 PROVEN — editable map size in cells
- `Dimensions/X` 71/71 ×71 PROVEN — size x [`1408`, `1536`, `1600`]
- `Dimensions/Z` 71/71 ×71 PROVEN — size z [`1408`, `1536`, `1600`]
- `FileVersion` 71/71 ×71 PROVEN — editor-level file version 3 [`3`]

### 3. `a7tinfo` — the map template

- `Content` 71/71 ×71 PROVEN — document root
- `Content/MapTemplate` 71/71 ×71 PROVEN — a session map template
- `ElementCount` 71/71 ×71 PROVEN — number of TemplateElement records [`11`, `13`, `15`]
- `PlayableArea` 71/71 ×71 PROVEN — playable rectangle x0 y0 x1 y1, in cells [`1464`, `1520`, `1624`]
- `RandomlyPlacedThirdParties` 71/71 ×71 PROVEN — the fixed third-party list; empty in every map here
- `Size` 71/71 ×71 PROVEN — map size in cells; the interpreter says it cannot simply be changed [`1408`, `1536`, `1600`]
- `TemplateElement` 71/71 ×1,400 PROVEN — one island or ship slot
- `TemplateElement/Element` 71/71 ×1,400 PROVEN — a template slot body
- `TemplateElement/Element/Config` 70/71 ×1,215 PROVEN — the slot's type/difficulty selector
- `TemplateElement/Element/Config/Difficulty` 70/71 ×1,215 PROVEN — difficulty selector
- `TemplateElement/Element/Config/Type` 70/71 ×1,215 PROVEN — a type selector
- `TemplateElement/Element/Config/Type/id` 70/71 ×721 PROVEN — 0 Normal, 1 Starter, 2 Decoration, 3 ThirdParty, 4 Pirate [`Pirate`, `Starter`, `ThirdParty`]
- `TemplateElement/Element/Difficulty` 70/71 ×1,215 PROVEN — per-slot difficulty override
- `TemplateElement/Element/FertilityGuids` 4/71 ×27 PROVEN — fertility ids available on the slot [`1010574`, `120038`, `120039`]
- `TemplateElement/Element/IslandLabel` 3/71 ×11 PROVEN — authored island label (campaign templates only) [`BlakeIsland`, `BleakworthIsland`, `Campaign_SA_ColonialistIsland`]
- `TemplateElement/Element/MapFilePath` 4/71 ×27 PROVEN — the .a7m this slot loads (campaign templates only) [`data/sessions/islands/campaign/colony01/`, `data/sessions/islands/campaign/moderate/`, `data/sessions/islands/pool/colony01/colo`]
- `TemplateElement/Element/MineSlotMapping` 4/71 ×27 PROVEN — mine slot -> resource mapping (int64 id + int32 guid)
- `TemplateElement/Element/MineSlotMapping/None` 3/71 ×976 PROVEN — repeated unnamed element; FileDB list entries carry no name [`-9204196828944269293`, `-9204196828944269294`, `-9204196828944269295`]
- `TemplateElement/Element/Position` 71/71 ×1,400 PROVEN — lower-left corner of the island square, in cells [`104`, `1112`, `112`]
- `TemplateElement/Element/RandomIslandConfig` 4/71 ×27 PROVEN — random-island selector for a pool slot
- `TemplateElement/Element/RandomIslandConfig/value` 4/71 ×27 PROVEN — one selector value
- `TemplateElement/Element/RandomIslandConfig/value/Difficulty` 4/71 ×27 PROVEN — difficulty selector
- `TemplateElement/Element/RandomIslandConfig/value/Difficulty/id` 4/71 ×27 PROVEN — 0 Normal, 1 Hard [`Normal`]
- `TemplateElement/Element/RandomIslandConfig/value/Type` 4/71 ×27 PROVEN — island type selector
- `TemplateElement/Element/RandomIslandConfig/value/Type/id` 4/71 ×23 PROVEN — 0 Normal, 1 Starter, 2 Decoration, 3 ThirdParty, 4 Pirate [`Decoration`, `Starter`, `ThirdParty`]
- `TemplateElement/Element/RandomizeFertilities` 3/71 ×21 PROVEN — 0/1: let the game randomize the slot's fertilities [`0`]
- `TemplateElement/Element/Rotation90` 4/71 ×27 PROVEN — island rotation in quarter turns, 0..3 [`0`, `1`, `2`]
- `TemplateElement/Element/Size` 70/71 ×598 PROVEN — island size class: Large or Medium [`Large`, `Medium`]
- `TemplateElement/ElementType` 71/71 ×1,373 PROVEN — 0 = load the named island, 1 = randomize the island, 2 = ship position [`1`, `2`]

### 4. `gamedata.data` — the session document

Root `Content` carries `FileVersion` 8, then `GameSessionManager`.

#### 4.1 Manager profile

| `AIConstructionManager` | 2 | 71/71 | AI planned-settlement bookkeeping; empty in every map (MEASURED) |
| `AIUnitManager` | 1 | 71/71 | AI unit bookkeeping; empty in every map (MEASURED) |
| `ActiveTradeManager` | 1 | 71/71 | active trade routes; empty in every map (MEASURED) |
| `AnimalManager` | 1 | 71/71 | wildlife/animals; empty in every map (MEASURED) |
| `AreaIDs` | 4 | 71/71 | area-id grid (MEASURED) |
| `AreaLinks` | 1 | 71/71 | area adjacency links; empty here (MEASURED) |
| `AreaManager` | 1 | 71/71 | area bookkeeping; empty here (MEASURED) |
| `AreaManagerData` | 150 | 71/71 | the embedded area-object document (MEASURED) |
| `BlueprintManager` | 1 | 71/71 | blueprints; empty in every map (MEASURED) |
| `CSlotManager` | 1 | 71/71 | construction slots; empty in every map (MEASURED) |
| `CameraSequenceManager` | 70 | 71/71 | camera sequences (campaign maps) (MEASURED) |
| `DiscoveryManager` | 1 | 71/71 | discovery state; empty in every map (MEASURED) |
| `GameObjectManager` | 3 | 71/71 | game-object bookkeeping (MEASURED) |
| `IncidentManager` | 1 | 71/71 | incidents; empty in every map (MEASURED) |
| `IslandManager` | 1 | 71/71 | runtime island bookkeeping; empty in every map (MEASURED) |
| `ItemSessionManager` | 6 | 71/71 | items and buffs; empty in every map (MEASURED) |
| `LoadingPierManager` | 1 | 71/71 | loading piers; empty in every map (MEASURED) |
| `MessageManager` | 1 | 71/71 | queued UI messages; empty in every map (MEASURED) |
| `MilitaryManager` | 1 | 71/71 | military state; empty in every map (MEASURED) |
| `PathManager` | 1 | 71/71 | paths; empty in every map (MEASURED) |
| `RegrowManager` | 1 | 71/71 | regrow queues; empty in every map (MEASURED) |
| `SelectionManager` | 4 | 71/71 | selection state (MEASURED) |
| `SessionCameraManager` | 10 | 71/71 | saved session cameras (MEASURED) |
| `SessionCoastManager` | 1 | 71/71 | coastline bookkeeping; empty in every map (MEASURED) |
| `SessionEconomyManager` | 1 | 71/71 | economy; empty in every map (MEASURED) |
| `SessionFreeAreaProductivityManager` | 1 | 71/71 | free-area productivity; empty in every map (MEASURED) |
| `SessionParticipantManager` | 1 | 71/71 | participants; empty in every map (MEASURED) |
| `SessionRandomManager` | 1 | 71/71 | session random/seed state; empty in every map (MEASURED) |
| `SessionSettings` | 5 | 71/71 | session-level settings (MEASURED) |
| `SessionSoundManager` | 3 | 71/71 | sound handlers (MEASURED) |
| `SpawnAreaPoints` | 6 | 71/71 | spawn areas (MEASURED) |
| `StreetOverlayManager` | 1 | 71/71 | street overlay; empty in every map (MEASURED) |
| `TerrainManager` | 6 | 71/71 | the session terrain (PROVEN) |
| `VisitorManager` | 1 | 71/71 | visitors; empty in every map (MEASURED) |
| `WorkforceTransferManager` | 2 | 71/71 | workforce transfer (MEASURED) |
| `WorldManager` | 29 | 71/71 | the session's per-cell world grids (MEASURED) |

#### 4.2 Every path, grouped by manager

##### `AIConstructionManager`

- `AIConstructionManager` 71/71 ×71 MEASURED — AI planned-settlement bookkeeping; empty in every map
- `AIConstructionManager/PlannedSettlements` 71/71 ×71 MEASURED — the AI's planned settlements; empty in every map

##### `AIUnitManager`

- `AIUnitManager` 71/71 ×71 MEASURED — AI unit bookkeeping; empty in every map

##### `ActiveTradeManager`

- `ActiveTradeManager` 71/71 ×71 MEASURED — active trade routes; empty in every map

##### `AnimalManager`

- `AnimalManager` 71/71 ×71 MEASURED — wildlife/animals; empty in every map

##### `AreaIDs`

- `AreaIDs` 71/71 ×71 MEASURED — area-id grid
- `AreaIDs/val` 71/71 ×71 MEASURED — two ints per cell; every cell reads (2, 0)
- `AreaIDs/x` 71/71 ×71 MEASURED — grid width [`1408`, `1536`, `1600`]
- `AreaIDs/y` 71/71 ×71 MEASURED — grid height [`1408`, `1536`, `1600`]

##### `AreaLinks`

- `AreaLinks` 71/71 ×71 MEASURED — area adjacency links; empty here

##### `AreaManager`

- `AreaManager` 71/71 ×71 MEASURED — area bookkeeping; empty here

##### `AreaManagerData`

- `AreaManagerData` 71/71 ×71 MEASURED — the embedded area-object document
- `AreaManagerData/None` 71/71 ×142 PROVEN — repeated unnamed element; FileDB list entries carry no name [`1`, `11`, `12`]
- `AreaManagerData/None/ByteCount` 71/71 ×71 MEASURED — byte length of the embedded document [`351`, `4484`, `738`]
- `AreaManagerData/None/Data` 71/71 ×71 MEASURED — the embedded document
- `AreaManagerData/None/Data/Content` 71/71 ×71 MEASURED — root of the embedded document
- `AreaManagerData/None/Data/Content/AreaObjectManager` 71/71 ×71 MEASURED — the area's object lists
- `AreaManagerData/None/Data/Content/AreaObjectManager/EditorObject` 71/71 ×71 MEASURED — editor-only objects (annotations, ambient areas, comment boxes)
- `AreaManagerData/None/Data/Content/AreaObjectManager/EditorObject/objects` 71/71 ×71 MEASURED — the editor-object list
- `AreaManagerData/None/Data/Content/AreaObjectManager/EditorObject/objects/None` 3/71 ×10 PROVEN — repeated unnamed element; FileDB list entries carry no name
- `AreaManagerData/None/Data/Content/AreaObjectManager/EditorObject/objects/None/AmbientArea` 1/71 ×3 MEASURED — one editor ambient-area annotation; carries AmbientAreaName, InnerRadius, OuterRadius, IsEnabled
- `AreaManagerData/None/Data/Content/AreaObjectManager/EditorObject/objects/None/AmbientArea/AmbientAreaName` 1/71 ×3 PROVEN — ambient document name [`Moderate_0`]
- `AreaManagerData/None/Data/Content/AreaObjectManager/EditorObject/objects/None/AmbientArea/InnerRadius` 1/71 ×3 INFERRED — inner radius [`1116471296`, `1117782016`, `1123680256`]
- `AreaManagerData/None/Data/Content/AreaObjectManager/EditorObject/objects/None/AmbientArea/IsEnabled` 1/71 ×3 INFERRED — on/off flag [`00`]
- `AreaManagerData/None/Data/Content/AreaObjectManager/EditorObject/objects/None/AmbientArea/OuterRadius` 1/71 ×3 INFERRED — outer radius [`1121058816`, `1124204544`, `1126170624`]
- `AreaManagerData/None/Data/Content/AreaObjectManager/EditorObject/objects/None/CommentBox` 1/71 ×1 MEASURED — one editor comment annotation; carries Author, CommentText, Color
- `AreaManagerData/None/Data/Content/AreaObjectManager/EditorObject/objects/None/CommentBox/Author` 1/71 ×1 INFERRED — comment author [`jgihr`]
- `AreaManagerData/None/Data/Content/AreaObjectManager/EditorObject/objects/None/CommentBox/Color` 1/71 ×1 INFERRED — an RGBA colour [`0`]
- `AreaManagerData/None/Data/Content/AreaObjectManager/EditorObject/objects/None/CommentBox/CommentText` 1/71 ×1 INFERRED — comment text [`See https:`]
- `AreaManagerData/None/Data/Content/AreaObjectManager/EditorObject/objects/None/Direction` 2/71 ×3 INFERRED — forward vector [`0.7853982`, `0.78539824`, `0.7853985`]
- `AreaManagerData/None/Data/Content/AreaObjectManager/EditorObject/objects/None/ID` 3/71 ×10 INFERRED — an object id [`-8368813998971289598`, `-8405968704487030781`, `-8409346404207558652`]
- `AreaManagerData/None/Data/Content/AreaObjectManager/EditorObject/objects/None/Mesh` 3/71 ×10 INFERRED — the annotation's display mesh block
- `AreaManagerData/None/Data/Content/AreaObjectManager/EditorObject/objects/None/Mesh/DyeColorDetail` 1/71 ×1 MEASURED — dye colour detail index; -1 = none [`-1`]
- `AreaManagerData/None/Data/Content/AreaObjectManager/EditorObject/objects/None/Mesh/Flags` 3/71 ×10 INFERRED — a flags block
- `AreaManagerData/None/Data/Content/AreaObjectManager/EditorObject/objects/None/Mesh/Flags/flags` 3/71 ×10 INFERRED — flag value [`1`]
- `AreaManagerData/None/Data/Content/AreaObjectManager/EditorObject/objects/None/Mesh/Orientation` 3/71 ×10 INFERRED — a rotation quaternion [`0`, `-0.38268346`, `0`]
- `AreaManagerData/None/Data/Content/AreaObjectManager/EditorObject/objects/None/Mesh/Scale` 1/71 ×1 INFERRED — a scale [`1090739953`]
- `AreaManagerData/None/Data/Content/AreaObjectManager/EditorObject/objects/None/Mesh/SequenceData` 3/71 ×10 INFERRED — per-object sequence state
- `AreaManagerData/None/Data/Content/AreaObjectManager/EditorObject/objects/None/Mesh/SequenceData/CurrentSequenceStartTime` 3/71 ×10 INFERRED — when the running sequence started [`100`]
- `AreaManagerData/None/Data/Content/AreaObjectManager/EditorObject/objects/None/ObjectFolderID` 3/71 ×10 INFERRED — object folder id [`0`, `3`]
- `AreaManagerData/None/Data/Content/AreaObjectManager/EditorObject/objects/None/ParticipantID` 3/71 ×10 INFERRED — participant id
- `AreaManagerData/None/Data/Content/AreaObjectManager/EditorObject/objects/None/ParticipantID/id` 3/71 ×7 INFERRED — an enum/index id [`8`]
- `AreaManagerData/None/Data/Content/AreaObjectManager/EditorObject/objects/None/Position` 3/71 ×10 INFERRED — world position [`0`, `1013.5`, `1273.5`]
- `AreaManagerData/None/Data/Content/AreaObjectManager/EditorObject/objects/None/guid` 3/71 ×10 INFERRED — an object guid [`1000124`, `1000126`, `1000330`]
- `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject` 71/71 ×71 MEASURED — placed game objects
- `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects` 71/71 ×71 MEASURED — the object list
- `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None` 1/71 ×3 PROVEN — repeated unnamed element; FileDB list entries carry no name
- `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/Attackable` 1/71 ×2 INFERRED — can be attacked
- `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/Attacker` 1/71 ×2 INFERRED — current attacker
- `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/Collector` 1/71 ×2 INFERRED — collector state
- `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/Collector/Collected` 1/71 ×2 INFERRED — collected state
- `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/CommandQueue` 1/71 ×3 INFERRED — command queue
- `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/CommandQueue/BasePosition` 1/71 ×3 INFERRED — queue base position [`-1082130432`, `1156314723`, `1156442336`]
- `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/CommandQueue/BaseRotation` 1/71 ×3 INFERRED — queue base rotation [`0`]
- `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/CommandQueue/Commands` 1/71 ×3 INFERRED — command list
- `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/CommandQueue/SpecialAssignment` 1/71 ×3 INFERRED — special assignment
- `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/CommandQueue/Stance` 1/71 ×1 INFERRED — stance [`03`]
- `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/CommandQueue/StateMain` 1/71 ×2 INFERRED — main state [`05`]
- `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/CommandQueue/StateParams` 1/71 ×3 INFERRED — state parameters
- `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/CommandQueue/StateParams/AttachObject` 1/71 ×3 INFERRED — object to attach to
- `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/CommandQueue/StateParams/AttachObject/ObjectID` 1/71 ×3 INFERRED — object id [`0`]
- `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/CommandQueue/StateParams/AttachRadius` 1/71 ×3 INFERRED — attach radius [`0`]
- `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/CommandQueue/StateParams/Object` 1/71 ×3 INFERRED — the state object stored in the command queue (state parameters)
- `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/CommandQueue/StateParams/Object/ObjectID` 1/71 ×3 INFERRED — object id [`0`]
- `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/CommandQueue/StateParams/OptimalAttackMovementData` 1/71 ×3 INFERRED — optimal attack movement data
- `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/CommandQueue/StateParams/OptimalAttackMovementData/OptimalAngleWS` 1/71 ×3 INFERRED — optimal angle, world space [`-1082130432`]
- `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/CommandQueue/StateParams/OptimalAttackMovementData/OptimalDistanceWS` 1/71 ×3 INFERRED — optimal distance, world space [`-1082130432`]
- `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/CommandQueue/StateParams/Radius` 1/71 ×3 INFERRED — a radius [`0`]
- `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/CommandQueue/StateParams/StateOnQuitPassiveAttack` 1/71 ×3 INFERRED — state when a passive attack ends
- `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/CommandQueue/StateSub` 1/71 ×2 INFERRED — sub state [`01`]
- `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/Direction` 1/71 ×1 INFERRED — forward vector [`0.51064575`]
- `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/Draggable` 1/71 ×2 INFERRED — can be dragged
- `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/Draggable/Dragger` 1/71 ×2 INFERRED — who drags [`0`]
- `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/FeedbackController` 1/71 ×3 INFERRED — the object's feedback-controller state
- `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/FeedbackController/CurrentSequence` 1/71 ×3 INFERRED — the running sequence [`-1`, `1`]
- `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/FeedbackController/OverrideSequence` 1/71 ×3 INFERRED — override sequence
- `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/FeedbackController/SequenceStartTime` 1/71 ×3 INFERRED — when the sequence starts [`100`]
- `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/ID` 1/71 ×3 INFERRED — an object id [`-8373317602893627363`, `-8373317607188594662`, `-8405968691602128884`]
- `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/Infolayer` 1/71 ×3 INFERRED — infolayer block
- `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/Infolayer/Icons` 1/71 ×3 INFERRED — icons block
- `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/ItemContainer` 1/71 ×2 INFERRED — item container
- `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/ItemContainer/KamikazeDecal` 1/71 ×2 INFERRED — decal reference [`0`]
- `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/Mesh` 1/71 ×3 INFERRED — the object's mesh/render block
- `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/Mesh/Flags` 1/71 ×3 INFERRED — a flags block
- `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/Mesh/Flags/flags` 1/71 ×3 INFERRED — flag value [`1`]
- `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/Mesh/Orientation` 1/71 ×3 INFERRED — a rotation quaternion [`0`, `-1`, `0`]
- `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/Mesh/SequenceData` 1/71 ×3 INFERRED — per-object sequence state
- `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/Mesh/SequenceData/CurrentSequenceID` 1/71 ×3 INFERRED — running sequence id [`1000`, `2000`]
- `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/Mesh/SequenceData/CurrentSequenceStartTime` 1/71 ×3 INFERRED — when the running sequence started [`100`, `265200`]
- `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/Mesh/SequenceData/Dirty` 1/71 ×3 MEASURED — 1 = the object's sequence state needs an update [`01`]
- `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/Mesh/SequenceData/IdleSequenceID` 1/71 ×3 INFERRED — idle sequence id [`1000`, `2000`]
- `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/MetaPersistent` 1/71 ×2 INFERRED — persist flag
- `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/MetaPersistent/MetaID` 1/71 ×2 INFERRED — metadata id [`0`]
- `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/Nameable` 1/71 ×2 INFERRED — has a name
- `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/ObjectFolderID` 1/71 ×3 INFERRED — object folder id [`0`]
- `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/ParticipantID` 1/71 ×3 INFERRED — participant id
- `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/ParticipantID/id` 1/71 ×3 INFERRED — an enum/index id [`8`]
- `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/Position` 1/71 ×3 INFERRED — world position [`0`, `1437.6119`, `1451.6426`]
- `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/PropertyTradeRouteVehicle` 1/71 ×2 INFERRED — trade-route vehicle
- `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/PropertyTradeRouteVehicle/PlannedLoad` 1/71 ×2 INFERRED — planned cargo
- `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/PropertyTradeRouteVehicle/RouteStatus` 1/71 ×2 INFERRED — route status
- `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/PropertyTradeRouteVehicle/RouteStatus/RouteStatus` 1/71 ×1 INFERRED — route status [`0`]
- `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/PropertyTradeRouteVehicle/TargetBuildingID` 1/71 ×2 INFERRED — target building id [`0`]
- `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/PropertyTradeRouteVehicle/TargetLoadingHarbour` 1/71 ×2 INFERRED — target harbour [`0`]
- `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/QuestObject` 1/71 ×3 INFERRED — quest state
- `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/QuestObject/ObjectWasVisible` 1/71 ×3 INFERRED — visibility state
- `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/QuestObject/ObjectWasVisible/None` 1/71 ×6 PROVEN — repeated unnamed element; FileDB list entries carry no name [`False`]
- `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/QuestObject/OverwriteVisualParticipant` 1/71 ×3 INFERRED — visual participant override
- `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/QuestObject/QuestIDs` 1/71 ×3 INFERRED — quest ids
- `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/Rentable` 1/71 ×2 INFERRED — can be rented
- `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/Rentable/Tenant` 1/71 ×2 INFERRED — tenant
- `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/Selection` 1/71 ×3 INFERRED — the object's selection state
- `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/Sellable` 1/71 ×2 INFERRED — can be sold
- `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/Sellable/allowedBuyers` 1/71 ×2 INFERRED — allowed buyers [`12336`, `12593`]
- `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/ShipMaintenance` 1/71 ×2 INFERRED — ship maintenance state
- `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/SoundEmitter` 1/71 ×3 INFERRED — the object's sound emitter
- `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/SoundEmitter/TimeBudget` 1/71 ×3 INFERRED — time budget [`100`, `200`, `400`]
- `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/UpgradeList` 1/71 ×2 INFERRED — upgrade list
- `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/UpgradeList/ElectricityUpgrades` 1/71 ×2 INFERRED — electricity upgrades
- `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/UpgradeList/HasElectricity` 1/71 ×2 INFERRED — has electricity [`False`]
- `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/UpgradeList/UpgradeGUIDs` 1/71 ×2 INFERRED — upgrade guids
- `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/UpgradeList/UpgradeSets` 1/71 ×2 INFERRED — upgrade sets
- `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/Walking` 1/71 ×3 INFERRED — is walking
- `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/Walking/ArrivalTimer` 1/71 ×1 INFERRED — arrival timer [`1234567`]
- `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/Walking/CombatRange` 1/71 ×3 INFERRED — combat range
- `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/Walking/DriftingForce` 1/71 ×1 INFERRED — drifting force [`EB29D2B9AEA2463A`]
- `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/Walking/DriftingOffset` 1/71 ×1 INFERRED — drifting offset [`002852BF0080C13F`]
- `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/Walking/LastDeltaDirDelta` 1/71 ×3 INFERRED — last direction delta [`-1.0344465E-07`, `0`]
- `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/Walking/LastDirLogic` 1/71 ×1 INFERRED — last logic direction [`0.51064575`]
- `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/Walking/LastDirView` 1/71 ×1 INFERRED — last view direction [`0.51064575`]
- `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/Walking/LastPos` 1/71 ×3 INFERRED — last position [`0`, `1152620880`, `1152754928`]
- `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/Walking/LastTickPos` 1/71 ×3 INFERRED — last tick position [`0`, `1152620880`, `1152754928`]
- `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/Walking/LastWaystepPos` 1/71 ×3 INFERRED — last waypoint position [`0`, `1152627605`, `1152742544`]
- `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/Walking/Moving` 1/71 ×2 INFERRED — is moving [`01`]
- `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/Walking/OldUnitID` 1/71 ×3 INFERRED — previous unit id [`1`, `2`, `3`]
- `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/Walking/PreventDriftBack` 1/71 ×3 INFERRED — drift flag [`False`]
- `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/Walking/Reservation` 1/71 ×3 INFERRED — reservation state
- `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/Walking/Reservation/Direction` 1/71 ×1 INFERRED — forward vector [`0.51064575`]
- `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/Walking/Reservation/Position` 1/71 ×3 INFERRED — world position [`1261.798`, `1262.6545`, `1436.791`]
- `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/Walking/Reservation/RectSize` 1/71 ×3 MEASURED — reservation rectangle, packed as two int32 in one int64 (9x5, 16x6 in the sample) [`21474836489`, `25769803792`]
- `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/Walking/TargetPosition` 1/71 ×3 INFERRED — target position
- `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/Walking/Way` 1/71 ×3 INFERRED — path/waypoints
- `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/Walking/Way/None` 1/71 ×3 PROVEN — repeated unnamed element; FileDB list entries carry no name [`0`]
- `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/guid` 1/71 ×3 INFERRED — an object guid [`100433`, `100825`, `101432`]
- `AreaManagerData/None/Data/Content/AreaObjectManager/GameObjectIDCounter` 71/71 ×71 MEASURED — next game-object id; 0 = nothing placed [`0`]
- `AreaManagerData/None/Data/Content/AreaObjectManager/NaturePreset` 71/71 ×71 MEASURED — nature preset objects
- `AreaManagerData/None/Data/Content/AreaObjectManager/NaturePreset/objects` 71/71 ×71 MEASURED — the preset list
- `AreaManagerData/None/Data/Content/AreaObjectManager/NonGameObjectIDCounter` 71/71 ×71 MEASURED — next non-game-object id; 0 = nothing placed [`0`]
- `AreaManagerData/None/Data/Content/AreaObjectManager/ObjectGroupCollection` 71/71 ×71 MEASURED — object groups
- `AreaManagerData/None/Data/Content/AreaObjectManager/ObjectGroupCollection/ObjectGroups` 71/71 ×71 MEASURED — the group list; empty here
- `AreaManagerData/None/Data/Content/AreaObjectManager/ObjectGroupCollection/ObjectGroups/None` 1/71 ×2 PROVEN — repeated unnamed element; FileDB list entries carry no name [`416D6269656E745F6172656173`]
- `AreaManagerData/None/Data/Content/AreaObjectManager/ObjectGroupCollection/ObjectGroups/None/GameObjects` 1/71 ×1 INFERRED — the object ids that belong to this group
- `AreaManagerData/None/Data/Content/AreaObjectManager/ObjectGroupCollection/ObjectGroups/None/GameObjects/None` 1/71 ×2 PROVEN — repeated unnamed element; FileDB list entries carry no name [`0400000000004C8B`, `040000000000C88A`]
- `AreaManagerData/None/Data/Content/AreaObjectManager/ObjectGroupFilterCollection` 71/71 ×71 MEASURED — object-group filter tree
- `AreaManagerData/None/Data/Content/AreaObjectManager/ObjectGroupFilterCollection/Root` 71/71 ×71 MEASURED — filter root
- `AreaManagerData/None/Data/Content/AreaObjectManager/ObjectGroupFilterCollection/Root/Filter` 71/71 ×71 MEASURED — filter list
- `AreaManagerData/None/Data/Content/AreaObjectManager/ObjectGroupFilterCollection/Root/Filter/None` 71/71 ×72 MEASURED — one filter
- `AreaManagerData/None/Data/Content/AreaObjectManager/ObjectGroupFilterCollection/Root/Filter/None/Filter` 71/71 ×72 MEASURED — nested filter
- `AreaManagerData/None/Data/Content/AreaObjectManager/ObjectGroupFilterCollection/Root/Filter/None/FolderID` 71/71 ×72 MEASURED — folder the filter belongs to [`1`, `3`]
- `AreaManagerData/None/Data/Content/AreaObjectManager/QueuedChangeGUID` 71/71 ×71 MEASURED — pending change guids
- `AreaManagerData/None/Data/Content/AreaObjectManager/QueuedDeletes` 71/71 ×71 MEASURED — pending deletes

##### `BlueprintManager`

- `BlueprintManager` 71/71 ×71 MEASURED — blueprints; empty in every map

##### `CSlotManager`

- `CSlotManager` 71/71 ×71 MEASURED — construction slots; empty in every map

##### `CameraSequenceManager`

- `CameraSequenceManager` 71/71 ×71 MEASURED — camera sequences (campaign maps)
- `CameraSequenceManager/Sequence` 3/71 ×22 INFERRED — one camera sequence
- `CameraSequenceManager/Sequence/ActionCount` 1/71 ×9 MEASURED — number of actions in the sequence (1..4 measured) [`1`, `4`]
- `CameraSequenceManager/Sequence/Asset` 2/71 ×28 INFERRED — the sequence's asset block
- `CameraSequenceManager/Sequence/Asset/AllKeyframes` 2/71 ×28 INFERRED — keyframes of the sequence asset
- `CameraSequenceManager/Sequence/Asset/AllKeyframes/None` 2/71 ×196 PROVEN — repeated unnamed element; FileDB list entries carry no name
- `CameraSequenceManager/Sequence/Asset/AllKeyframes/None/None` 2/71 ×1,336 PROVEN — repeated unnamed element; FileDB list entries carry no name
- `CameraSequenceManager/Sequence/Asset/AllKeyframes/None/None/Interpolation` 2/71 ×1,278 INFERRED — interpolation mode [`02`]
- `CameraSequenceManager/Sequence/Asset/AllKeyframes/None/None/ManualTangentMode` 2/71 ×1,012 INFERRED — tangent mode [`00`]
- `CameraSequenceManager/Sequence/Asset/AllKeyframes/None/None/TangentIn` 2/71 ×1,336 INFERRED — in tangent [`000080BF00000000`, `56551DC100000000`, `7877CFC000000000`]
- `CameraSequenceManager/Sequence/Asset/AllKeyframes/None/None/TangentOut` 2/71 ×1,336 INFERRED — out tangent [`0000803F00000000`, `2022A64000000000`, `7877CF4000000000`]
- `CameraSequenceManager/Sequence/Asset/AllKeyframes/None/None/Time` 2/71 ×1,154 INFERRED — a time [`100`, `1167`, `1711`]
- `CameraSequenceManager/Sequence/Asset/AllKeyframes/None/None/Value` 2/71 ×764 INFERRED — a value [`1065353216`, `1133608571`, `1133608631`]
- `CameraSequenceManager/Sequence/Asset/AssetCreationGUIDOverride` 1/71 ×4 INFERRED — guid override when the asset is created [`101550`]
- `CameraSequenceManager/Sequence/Asset/BreakableFirstLastTangents` 2/71 ×28 MEASURED — per-keyframe first/last tangent break flags, one hex byte each (010101… measured) [`01010101010101`]
- `CameraSequenceManager/Sequence/Asset/GUID` 1/71 ×20 INFERRED — an object guid [`100433`, `100439`, `101121`]
- `CameraSequenceManager/Sequence/Asset/ID` 2/71 ×28 INFERRED — an object id [`03000000`, `07000000`, `0A000000`]
- `CameraSequenceManager/Sequence/Asset/KeyframeTypeVisibility` 2/71 ×28 INFERRED — per-keyframe visibility flags
- `CameraSequenceManager/Sequence/Asset/KeyframeTypeVisibility/None` 2/71 ×196 PROVEN — repeated unnamed element; FileDB list entries carry no name [`00`, `01`]
- `CameraSequenceManager/Sequence/Asset/Length` 2/71 ×28 INFERRED — a length [`1392`, `1432`, `2384`]
- `CameraSequenceManager/Sequence/Asset/Owner` 1/71 ×26 INFERRED — owner
- `CameraSequenceManager/Sequence/Asset/SameWeightFirstLastTangents` 2/71 ×28 MEASURED — per-keyframe first/last tangent weight flags, all 0 measured [`00000000000000`]
- `CameraSequenceManager/Sequence/Asset/animationStarts` 2/71 ×28 INFERRED — animation start times
- `CameraSequenceManager/Sequence/Asset/animationStarts/None` 2/71 ×138 PROVEN — repeated unnamed element; FileDB list entries carry no name [`0`, `100`, `1000`]
- `CameraSequenceManager/Sequence/Asset/id` 2/71 ×28 INFERRED — an enum/index id [`03000000`, `07000000`, `0A000000`]
- `CameraSequenceManager/Sequence/Asset/objectlink` 2/71 ×28 INFERRED — object link [`0000000000000000`, `060000000200488A`, `0900000001005883`]
- `CameraSequenceManager/Sequence/Asset/variation` 1/71 ×20 INFERRED — variation [`0`]
- `CameraSequenceManager/Sequence/AssetCount` 2/71 ×12 INFERRED — number of assets [`1`, `16`, `2`]
- `CameraSequenceManager/Sequence/Cam` 2/71 ×21 INFERRED — one camera in the sequence
- `CameraSequenceManager/Sequence/Cam/AllKeyframes` 2/71 ×21 INFERRED — the camera's keyframes
- `CameraSequenceManager/Sequence/Cam/AllKeyframes/None` 2/71 ×147 INFERRED — one keyframe
- `CameraSequenceManager/Sequence/Cam/AllKeyframes/None/None` 2/71 ×1,764 PROVEN — repeated unnamed element; FileDB list entries carry no name
- `CameraSequenceManager/Sequence/Cam/AllKeyframes/None/None/Interpolation` 2/71 ×1,764 INFERRED — interpolation mode [`02`]
- `CameraSequenceManager/Sequence/Cam/AllKeyframes/None/None/ManualTangentMode` 2/71 ×1,280 INFERRED — tangent mode [`00`]
- `CameraSequenceManager/Sequence/Cam/AllKeyframes/None/None/TangentIn` 2/71 ×1,764 INFERRED — in tangent [`000080BF00000000`, `207DB2BF00FC8EBF`, `30D8C2BF000C57BF`]
- `CameraSequenceManager/Sequence/Cam/AllKeyframes/None/None/TangentOut` 2/71 ×1,764 INFERRED — out tangent [`0000803F00000000`, `207DB23F0034393F`, `30D8C23F0076943F`]
- `CameraSequenceManager/Sequence/Cam/AllKeyframes/None/None/Time` 2/71 ×1,638 INFERRED — a time [`1001`, `1006`, `1270`]
- `CameraSequenceManager/Sequence/Cam/AllKeyframes/None/None/Value` 2/71 ×1,584 INFERRED — a value [`1088519268`, `1147308113`, `1147412070`]
- `CameraSequenceManager/Sequence/Cam/BreakableFirstLastTangents` 2/71 ×21 INFERRED — first/last tangent flags [`01010101010101`]
- `CameraSequenceManager/Sequence/Cam/ID` 2/71 ×20 INFERRED — camera id [`02000000`, `04000000`, `05000000`]
- `CameraSequenceManager/Sequence/Cam/KeyframeTypeVisibility` 2/71 ×21 INFERRED — per-keyframe visibility flags
- `CameraSequenceManager/Sequence/Cam/KeyframeTypeVisibility/None` 2/71 ×147 PROVEN — repeated unnamed element; FileDB list entries carry no name [`00`, `01`]
- `CameraSequenceManager/Sequence/Cam/Length` 2/71 ×21 INFERRED — sequence length [`2075`, `2549`, `2794`]
- `CameraSequenceManager/Sequence/Cam/SameWeightFirstLastTangents` 2/71 ×21 INFERRED — first/last tangent weight flags [`00000000000000`]
- `CameraSequenceManager/Sequence/CamCount` 2/71 ×21 INFERRED — number of cameras [`1`]
- `CameraSequenceManager/Sequence/CamerasAtTime` 3/71 ×22 INFERRED — camera timeline
- `CameraSequenceManager/Sequence/Length` 2/71 ×21 INFERRED — a length [`2075`, `2549`, `2794`]
- `CameraSequenceManager/Sequence/Name` 3/71 ×22 INFERRED — sequence name [`496E74726F2053657175656E6365`, `496E74726F2053657175656E6365207632`, `496E74726F2053657175656E6365207633`]
- `CameraSequenceManager/Sequence/SequenceAction` 1/71 ×24 INFERRED — a sequence action
- `CameraSequenceManager/Sequence/SequenceAction/Action` 1/71 ×24 INFERRED — the action
- `CameraSequenceManager/Sequence/SequenceAction/Action/AllKeyframes` 1/71 ×9 INFERRED — action keyframes
- `CameraSequenceManager/Sequence/SequenceAction/Action/AllKeyframes/None` 1/71 ×27 PROVEN — repeated unnamed element; FileDB list entries carry no name
- `CameraSequenceManager/Sequence/SequenceAction/Action/AllKeyframes/None/None` 1/71 ×522 PROVEN — repeated unnamed element; FileDB list entries carry no name
- `CameraSequenceManager/Sequence/SequenceAction/Action/AllKeyframes/None/None/Interpolation` 1/71 ×522 INFERRED — interpolation mode [`02`]
- `CameraSequenceManager/Sequence/SequenceAction/Action/AllKeyframes/None/None/ManualTangentMode` 1/71 ×307 INFERRED — tangent mode [`00`]
- `CameraSequenceManager/Sequence/SequenceAction/Action/AllKeyframes/None/None/TangentIn` 1/71 ×513 INFERRED — in tangent [`0044C4BE00000000`, `005B70BF00000000`, `00949EBF00000000`]
- `CameraSequenceManager/Sequence/SequenceAction/Action/AllKeyframes/None/None/TangentOut` 1/71 ×511 INFERRED — out tangent [`0044C43E00000000`, `005B703F00000000`, `207DB23F00000000`]
- `CameraSequenceManager/Sequence/SequenceAction/Action/AllKeyframes/None/None/Time` 1/71 ×495 INFERRED — a time [`1201`, `1297`, `142`]
- `CameraSequenceManager/Sequence/SequenceAction/Action/AllKeyframes/None/None/Value` 1/71 ×522 INFERRED — a value [`1082130432`, `1106247680`, `1109187901`]
- `CameraSequenceManager/Sequence/SequenceAction/Action/BreakableFirstLastTangents` 1/71 ×9 MEASURED — per-keyframe first/last tangent break flags, one hex byte each (010101 measured) [`010101`]
- `CameraSequenceManager/Sequence/SequenceAction/Action/ID` 1/71 ×24 INFERRED — action id [`0E000000`, `0F000000`, `10000000`]
- `CameraSequenceManager/Sequence/SequenceAction/Action/KeyframeTypeVisibility` 1/71 ×9 INFERRED — per-keyframe visibility flags
- `CameraSequenceManager/Sequence/SequenceAction/Action/KeyframeTypeVisibility/None` 1/71 ×63 PROVEN — repeated unnamed element; FileDB list entries carry no name [`00`, `01`]
- `CameraSequenceManager/Sequence/SequenceAction/Action/Length` 1/71 ×9 INFERRED — action length [`1388`, `1392`, `5870`]
- `CameraSequenceManager/Sequence/SequenceAction/Action/SameWeightFirstLastTangents` 1/71 ×9 MEASURED — per-keyframe first/last tangent weight flags, all 0 measured [`000000`]
- `CameraSequenceManager/Sequence/SequenceAction/Action/ScriptContent` 1/71 ×15 INFERRED — script payload [`54657874536F75726365732E54657874536F7572`]
- `CameraSequenceManager/Sequence/SequenceAction/Action/TimeTick` 1/71 ×24 INFERRED — tick the action starts at [`0`, `5956`, `657`]
- `CameraSequenceManager/Sequence/SequenceAction/ActionType` 1/71 ×9 INFERRED — action type id [`1`]
- `CameraSequenceManager/Sequence/SequenceID` 3/71 ×21 INFERRED — sequence id [`1`, `10`, `11`]
- `CameraSequenceManager/SequenceCount` 3/71 ×3 MEASURED — number of sequences in the file (1, 9, 12 measured) [`1`, `12`, `9`]

##### `DiscoveryManager`

- `DiscoveryManager` 71/71 ×71 MEASURED — discovery state; empty in every map

##### `GameObjectManager`

- `GameObjectManager` 71/71 ×71 MEASURED — game-object bookkeeping
- `GameObjectManager/GameObjectLabelMap` 71/71 ×71 MEASURED — id -> label map
- `GameObjectManager/GameObjectLabelMap/None` 2/71 ×8 MEASURED — one id/label pair [`-8373317607188594662`, `-8405968704487030781`, `-8779767469263814653`]

##### `IncidentManager`

- `IncidentManager` 71/71 ×71 MEASURED — incidents; empty in every map

##### `IslandManager`

- `IslandManager` 71/71 ×71 MEASURED — runtime island bookkeeping; empty in every map

##### `ItemSessionManager`

- `ItemSessionManager` 71/71 ×71 MEASURED — items and buffs; empty in every map
- `ItemSessionManager/AreaBuffs` 71/71 ×71 INFERRED — area buffs
- `ItemSessionManager/ItemMap` 71/71 ×71 INFERRED — item map
- `ItemSessionManager/ProductItem` 71/71 ×71 INFERRED — product item
- `ItemSessionManager/SessionBuffs` 71/71 ×71 INFERRED — session buffs
- `ItemSessionManager/SetBuffs` 71/71 ×71 INFERRED — set buffs

##### `LoadingPierManager`

- `LoadingPierManager` 71/71 ×71 MEASURED — loading piers; empty in every map

##### `MessageManager`

- `MessageManager` 71/71 ×71 MEASURED — queued UI messages; empty in every map

##### `MilitaryManager`

- `MilitaryManager` 71/71 ×71 MEASURED — military state; empty in every map

##### `PathManager`

- `PathManager` 71/71 ×71 MEASURED — paths; empty in every map

##### `RegrowManager`

- `RegrowManager` 71/71 ×71 MEASURED — regrow queues; empty in every map

##### `SelectionManager`

- `SelectionManager` 71/71 ×71 MEASURED — selection state
- `SelectionManager/SelectionGroupController` 63/71 ×63 MEASURED — selection groups
- `SelectionManager/SelectionGroupController/StoredSelections` 63/71 ×63 MEASURED — group selections
- `SelectionManager/StoredSelections` 8/71 ×8 MEASURED — stored selections

##### `SessionCameraManager`

- `SessionCameraManager` 71/71 ×71 MEASURED — saved session cameras
- `SessionCameraManager/EditorSavedCameraStates` 71/71 ×71 MEASURED — the editor's saved cameras
- `SessionCameraManager/EditorSavedCameraStates/None` 71/71 ×710 MEASURED — one saved camera
- `SessionCameraManager/EditorSavedCameraStates/None/Projection` 71/71 ×710 MEASURED — projection block
- `SessionCameraManager/EditorSavedCameraStates/None/Projection/Flags` 71/71 ×710 MEASURED — projection flags [`1`]
- `SessionCameraManager/EditorSavedCameraStates/None/Projection/NearClip` 71/71 ×710 MEASURED — near clip distance [`0.5`]
- `SessionCameraManager/EditorSavedCameraStates/None/View` 71/71 ×710 MEASURED — eye / up / direction
- `SessionCameraManager/EditorSavedCameraStates/None/View/Direction` 71/71 ×710 MEASURED — view direction [`-0.70710677`, `0`]
- `SessionCameraManager/EditorSavedCameraStates/None/View/From` 71/71 ×710 MEASURED — eye position [`0`, `100`]
- `SessionCameraManager/EditorSavedCameraStates/None/View/Up` 71/71 ×710 MEASURED — up vector [`0`, `1`]

##### `SessionCoastManager`

- `SessionCoastManager` 71/71 ×71 MEASURED — coastline bookkeeping; empty in every map

##### `SessionEconomyManager`

- `SessionEconomyManager` 71/71 ×71 MEASURED — economy; empty in every map

##### `SessionFreeAreaProductivityManager`

- `SessionFreeAreaProductivityManager` 71/71 ×71 MEASURED — free-area productivity; empty in every map

##### `SessionParticipantManager`

- `SessionParticipantManager` 71/71 ×71 MEASURED — participants; empty in every map

##### `SessionRandomManager`

- `SessionRandomManager` 71/71 ×71 MEASURED — session random/seed state; empty in every map

##### `SessionSettings`

- `SessionSettings` 71/71 ×71 MEASURED — session-level settings
- `SessionSettings/GlobalAmbientName` 71/71 ×71 PROVEN — the ambient document stem (e.g. south_america_caribic_01) [`Moderate_01`, `south_america_caribic_01`]
- `SessionSettings/NorthAmbientName` 1/71 ×1 INFERRED — ambient document for the north part, when present [`4D006F006400650072006100740065005F003000`]
- `SessionSettings/PlayableArea` 71/71 ×71 MEASURED — same playable rectangle as the template [`1464`, `1520`, `1624`]
- `SessionSettings/SouthAmbientName` 1/71 ×1 INFERRED — ambient document for the south part, when present [`4D006F006400650072006100740065005F003000`]

##### `SessionSoundManager`

- `SessionSoundManager` 71/71 ×71 MEASURED — sound handlers
- `SessionSoundManager/AmbientMoodSoundHandler` 71/71 ×71 MEASURED — ambient-mood sound handler; empty in every map
- `SessionSoundManager/EnvironmentHandler` 71/71 ×71 MEASURED — environment sound handler; empty in every map

##### `SpawnAreaPoints`

- `SpawnAreaPoints` 71/71 ×71 MEASURED — spawn areas
- `SpawnAreaPoints/None` 71/71 ×2,272 PROVEN — repeated unnamed element; FileDB list entries carry no name [`10`, `11`, `12`]
- `SpawnAreaPoints/None/m_AreaPointGrid` 71/71 ×1,136 MEASURED — spawn points grid; empty here
- `SpawnAreaPoints/None/m_AreaRect` 71/71 ×1,136 MEASURED — spawn rectangle; empty here
- `SpawnAreaPoints/None/m_XSize` 71/71 ×1,136 MEASURED — spawn-area grid width [`1408`, `1536`, `1600`]
- `SpawnAreaPoints/None/m_YSize` 71/71 ×1,136 MEASURED — spawn-area grid height [`1408`, `1536`, `1600`]

##### `StreetOverlayManager`

- `StreetOverlayManager` 71/71 ×71 MEASURED — street overlay; empty in every map

##### `TerrainManager`

- `TerrainManager` 71/71 ×71 PROVEN — the session terrain
- `TerrainManager/HeightMap` 71/71 ×71 MEASURED — the session height field
- `TerrainManager/HeightMap/Height` 71/71 ×71 MEASURED — height-field edge, 2 samples per cell + 1 [`2817`, `3073`, `3201`]
- `TerrainManager/HeightMap/HeightMap` 71/71 ×71 MEASURED — height samples, one per texel
- `TerrainManager/HeightMap/Width` 71/71 ×71 MEASURED — height-field edge, 2 samples per cell + 1 [`2817`, `3073`, `3201`]
- `TerrainManager/WorldSize` 71/71 ×71 MEASURED — session map size in cells [`1408`, `1536`, `1600`]

##### `VisitorManager`

- `VisitorManager` 71/71 ×71 MEASURED — visitors; empty in every map

##### `WorkforceTransferManager`

- `WorkforceTransferManager` 71/71 ×71 MEASURED — workforce transfer
- `WorkforceTransferManager/ParticipantData` 71/71 ×71 MEASURED — per-participant transfer data; empty in every map

##### `WorldManager`

- `WorldManager` 71/71 ×71 MEASURED — the session's per-cell world grids
- `WorldManager/EnvironmentGrid` 71/71 ×71 MEASURED — environment value grid
- `WorldManager/EnvironmentGrid/EnvironmentGRid` 71/71 ×71 MEASURED — environment grid (spelling is the game's)
- `WorldManager/EnvironmentGrid/EnvironmentGRid/val` 71/71 ×71 MEASURED — one environment value per 4x4 cells [`0`]
- `WorldManager/EnvironmentGrid/EnvironmentGRid/x` 71/71 ×71 MEASURED — grid width [`352`, `384`, `400`]
- `WorldManager/EnvironmentGrid/EnvironmentGRid/y` 71/71 ×71 MEASURED — grid height [`352`, `384`, `400`]
- `WorldManager/RiverGrid` 71/71 ×71 PROVEN — session river mask
- `WorldManager/RiverGrid/bits` 71/71 ×71 PROVEN — bit grid, 1 bit per cell
- `WorldManager/RiverGrid/x` 71/71 ×71 MEASURED — grid width [`1408`, `1536`, `1600`]
- `WorldManager/RiverGrid/y` 71/71 ×71 MEASURED — grid height [`1408`, `1536`, `1600`]
- `WorldManager/StreetMap` 71/71 ×71 MEASURED — street assignment grid
- `WorldManager/StreetMap/StreetID` 71/71 ×71 MEASURED — street id per cell
- `WorldManager/StreetMap/StreetID/val` 71/71 ×71 MEASURED — one street id per cell; 0 = none
- `WorldManager/StreetMap/StreetID/x` 71/71 ×71 MEASURED — grid width [`1408`, `1536`, `1600`]
- `WorldManager/StreetMap/StreetID/y` 71/71 ×71 MEASURED — grid height [`1408`, `1536`, `1600`]
- `WorldManager/StreetMap/VarMapData` 14/71 ×14 MEASURED — sparse per-cell variant map (blocks + default)
- `WorldManager/StreetMap/VarMapData/SparseEnabled` 14/71 ×14 MEASURED — sparse storage flag [`True`]
- `WorldManager/StreetMap/VarMapData/block` 14/71 ×28 MEASURED — one explicit block of the sparse map
- `WorldManager/StreetMap/VarMapData/block/default` 14/71 ×14 MEASURED — the block's default fill
- `WorldManager/StreetMap/VarMapData/block/default/None` 14/71 ×14 MEASURED — default fill value
- `WorldManager/StreetMap/VarMapData/block/mode` 14/71 ×28 MEASURED — block mode flag [`False`, `True`]
- `WorldManager/StreetMap/VarMapData/block/x` 14/71 ×14 MEASURED — grid width [`16`]
- `WorldManager/StreetMap/VarMapData/block/y` 14/71 ×14 MEASURED — grid height [`16`]
- `WorldManager/StreetMap/VarMapData/x` 14/71 ×14 MEASURED — grid width [`1536`, `1600`, `1664`]
- `WorldManager/StreetMap/VarMapData/y` 14/71 ×14 MEASURED — grid height [`1536`, `1600`, `1664`]
- `WorldManager/Water` 71/71 ×71 PROVEN — session water mask
- `WorldManager/Water/bits` 71/71 ×71 PROVEN — bit grid, 1 bit per cell, 1856^2/8 bytes
- `WorldManager/Water/x` 71/71 ×71 MEASURED — grid width [`1408`, `1536`, `1600`]
- `WorldManager/Water/y` 71/71 ×71 MEASURED — grid height [`1408`, `1536`, `1600`]

### 5. Optional paths — generated listing summarised, see §N
### 6. Present but empty in every map

No child element in any map: `AIUnitManager`, `ActiveTradeManager`, `AnimalManager`, `AreaLinks`, `AreaManager`, `BlueprintManager`, `CSlotManager`, `DiscoveryManager`, `IncidentManager`, `IslandManager`, `LoadingPierManager`, `MessageManager`, `MilitaryManager`, `PathManager`, `RegrowManager`, `SessionCoastManager`, `SessionEconomyManager`, `SessionFreeAreaProductivityManager`, `SessionParticipantManager`, `SessionRandomManager`, `StreetOverlayManager`, `VisitorManager`.

## 14. One session map in full (`colony01_l_01`) and the decoded-islands study

### 14.1 `colony01_l_01` — the three session files (`island/SESSION-STUDY-colony01_l_01.md`, 2026-11-07)

Decoded with FileDBReader 3.0.3 (`data/sessions/FileDBReader`): `colony01_l_01.a7te` 24,031 B → 29,282 B (plain XML);
`colony01_l_01.a7tinfo` 924 B → 13,626 B (`a7tinfo.xml`); `colony01_l_01.a7t` 172,515 B → 123,041,432 B (RDA v2.2, one member
`gamedata.data`, `map_Gamedata.xml`).

- `a7te` (11 paths, MEASURED): `AnnoEditorLevel`, `…/FileVersion` 3, `…/Dimensions/X`/`/Z` 1856, `…/ChunkSize/X`/`/Z` 64,
  `…/Chunks/Column` 29 (= 1856/64), `…/Chunks/Column/Chunk` 841 (`0x0 … 28x28`, all 29×29). No terrain, objects or camera.
- `a7tinfo` (16 paths): `MapTemplate/Size` `1856 1856` ("can't just be changed", largest 2560), `MapTemplate/PlayableArea`
  `200 200 1656 1656`, `MapTemplate/RandomlyPlacedThirdParties` empty, `MapTemplate/ElementCount` 15, `…/ElementType` `1`
  ×14, `2` ×1 (0 load named island, 1 randomize, 2 ship position), `…/Element/Position`, `…/Element/Size` `Large` ×5 /
  `Medium` ×5, `…/Element/Difficulty` 14 empty, `…/Element/Config`, `…/Element/Config/Type/id` `Starter` ×4, `ThirdParty`
  ×3, `Pirate` ×1 (0 Normal, 1 Starter, 2 Decoration, 3 ThirdParty, 4 Pirate), `…/Element/Config/Difficulty`. Slots (type,
  position, size, type id): 1 `416 576` Large Starter; 2 `1200 1232` Large; 3 `808 232` Large; 4 `1224 536` Large; 5
  `272 1024` Large Starter; 6 `1000 648` ThirdParty; 7 `216 760` ThirdParty; 8 `240 1432` ThirdParty; 9 `920 1424` Pirate;
  10 `1272 240` Medium Starter; 11 `288 264` Medium Starter; 12 `696 1096` Medium; 13 `1000 944` Medium; 14 `1344 944`
  Medium; 15 (type 2) `1616 1608`. No `MapFilePath`, `IslandLabel`, `Rotation90`, `FertilityGuids`, `MineSlotMapping`,
  `RandomIslandConfig` — those appear only in campaign templates (`campaign_chapter03_colony01` names
  `data/sessions/islands/pool/colony01/colony01_3rdparty04_01/colony01_3rdparty04_01.a7m`, `IslandLabel LaFortuneIsland`,
  `id ThirdParty`, `Difficulty Normal`). Pool templates place islands by type selector (port validator rule 12 falls back
  to `RandomIsland` records).
- `gamedata.data` (126 paths): `Content/FileVersion` **8**, `Content/GameSessionManager`;
  `SessionSettings/GlobalAmbientName` `south_america_caribic_01`; `SessionSettings/PlayableArea` = template rect;
  `TerrainManager/WorldSize` `1856 1856`; `TerrainManager/HeightMap/Width`/`/Height` 3713 (`2·1856+1`);
  `TerrainManager/HeightMap/HeightMap` **13,786,369** zeros (flat). Grids: `WorldManager/StreetMap/StreetID` `val`
  **3,444,736** zeros; `WorldManager/StreetMap/VarMapData` (`SparseEnabled True`, blocks `mode True`, `x/y 16`,
  `default/None`); `WorldManager/Water` and `WorldManager/RiverGrid` `bits` **430,592** zeros (`1856²/8`);
  `WorldManager/EnvironmentGrid/EnvironmentGRid` `x 464` → **215,296** zeros; `AreaIDs` `val` **6,889,472** = every cell
  `(2, 0)` (second int UNKNOWN); `SpawnAreaPoints` 32 `None` (16 with `m_XSize/m_YSize 1856`, empty `m_AreaPointGrid`,
  `m_AreaRect`); `AreaManagerData` (`ByteCount 351` + `Data`). Object document
  `AreaManagerData/None[1]/Data/Content/AreaObjectManager`: `GameObjectIDCounter`, `NonGameObjectIDCounter` 0,
  `QueuedChangeGUID`, `QueuedDeletes` empty, `ObjectGroupFilterCollection/Root/Filter/None/FolderID` 1,
  `ObjectGroupCollection/ObjectGroups`, `GameObject/objects`, `NaturePreset/objects`, `EditorObject/objects` empty. Empty
  managers: `SessionRandomManager`, `MessageManager`, `GameObjectManager/GameObjectLabelMap`, `SessionParticipantManager`,
  `IslandManager`, `SessionCoastManager`, `SessionEconomyManager`, `DiscoveryManager`, `RegrowManager`,
  `SessionSoundManager/{AmbientMoodSoundHandler,EnvironmentHandler}`, `PathManager`, `ActiveTradeManager`,
  `StreetOverlayManager`, `SelectionManager/SelectionGroupController/StoredSelections`, `IncidentManager`,
  `CameraSequenceManager`, `AIUnitManager`, `AIConstructionManager/PlannedSettlements`, `AnimalManager`, `CSlotManager`,
  `VisitorManager`, `ItemSessionManager/{ItemMap,ProductItem,SetBuffs,SessionBuffs,AreaBuffs}`, `MilitaryManager`,
  `BlueprintManager`, `LoadingPierManager`, `SessionFreeAreaProductivityManager`, `WorkforceTransferManager/ParticipantData`,
  `AreaManager`, `AreaLinks`. `SessionCameraManager/EditorSavedCameraStates` = 10 identical defaults (`From 100 100 0`,
  `Up 0 1 0`, `Direction -0.70710677 -0.70710677 0`, `Flags 1`, `NearClip 0.5`).

Verdict: an **empty New World pool map** — only 15 slots and 16 empty spawn areas; islands are separate `.a7m` bundles
chosen at session start. Exact relations: Dimensions = Size = WorldSize = 1856; chunks 841; `3713² = 13,786,369`; `1856²
= 3,444,736`; `2 × 3,444,736`; `1856²/8 = 430,592`; `464² = 215,296`. PROVEN sources: FileDBReader wiki "Anno Fileformats:
Map Templates" + `a7tinfo.xml` comments; `IslandWater.cs`; `IslandSceneLoader.ReadAmbient`; `SerializeBinary` formula.

### 14.2 Decoded native islands (`archive/DECODED-ISLANDS-STUDY.md`, 2026-11-07, historical)

All 2,395 zip entries of seven zips under `reference/decoded/native-islands/` + 301 `data/` files, analyser
`tools/study_islands.py` (DDS `DDS_PIXELFORMAT` at file offset 76 — an earlier run used 80 and mislabelled formats).

| island | zip | entries | meshes | height pages | tint maps | gamedata | rd3d |
|---|---:|---:|---:|---:|---:|---:|---:|
| colony02_3rdparty10_01 | 73.48 MB | 896 | 144 / 47.6 MB | 281 / 320.9 MB | 460 / 60.4 MB | 17.8 MB | 13.9 MB |
| colony03_3rdparty09_01 | 32.12 MB | 403 | 55 / 22.6 MB | 187 / 213.5 MB | 150 / 19.7 MB | 1.9 MB | 4.5 MB |
| moderate_3rdparty02_01 | 15.17 MB | 191 | 26 / 10.1 MB | 72 / 82.2 MB | 82 / 10.8 MB | 2.5 MB | 2.6 MB |
| moderate_3rdparty03_01 | 36.14 MB | 400 | 55 / 20.6 MB | 140 / 159.9 MB | 194 / 25.5 MB | 2.8 MB | 5.9 MB |
| moderate_3rdparty06_01 | 16.84 MB | 180 | 26 / 9.4 MB | 63 / 71.9 MB | 80 / 10.5 MB | 2.1 MB | 2.6 MB |
| moderate_3rdparty07_01 | 10.82 MB | 151 | 26 / 8.3 MB | 46 / 52.5 MB | 68 / 8.9 MB | 1.6 MB | 2.1 MB |
| moderate_3rdparty08_01 | 24.46 MB | 184 | 26 / 11.5 MB | 65 / 74.2 MB | 82 / 10.8 MB | 2.0 MB | 2.5 MB |

Each carries `.a7me`, `gamedata.xml`, height pages, three map images PNG + DDS, mesh pages, `rd3d.xml`, tint maps,
`native-source.json`. Header common to all seven: `NodeSize=32`, `UnitScale=0.03125`, `PageSize=512`,
`NodesPerMeshCluster=32`, `HeightPageBorderTexels=8`, `MinMeshLevel=2`, `TintPageSize=512`, `MaterialIDBlockSize=2`;
`GridWidth` 10240 / 6144 / 4096 (320 / 192 / 128 WS; material map 640² / 384² / 256²). Levels L0 1 WS … L7 128 WS; at
`TERRAIN_BAKED_TEX_SIZE = 512` per node the density is 512/256/**128 (L2, finest meshed level)**/64/32/16/8/4 texel/WS
(the "4 texel/WS" figure is L7 — corrected). `.ctt`: every page `66x66` downsampled + **3** `Deltas` bands, 370,273 tokens,
`QuantBits` 6/7, `ScaleFactor` 2048/1024/512; per-level page counts e.g. colony02 281 = 178/65/24/9/4/1. Tint maps: all
`DXT1` 512×512, 1 mip, `pf_flags 0x4` (colony02 460 = `0:330 1:91 2:25 3:9 4:4 5:1`; 128-WS island level 0 = 8×8 pages =
4096×4096, all 80 files). Map images `mapimage`/`activemapimage`/`gamemapimage` (PNG + DDS; mapimage DDS e.g. 1024×996, 10
mips, `DX10`; 940×896; 960×896; 1024×960 — cropped to island aspect; silhouette oracle). `.tmc` (`moderate_3rdparty06_01`,
26 files × 1,024 `<Vertices>`): `meshes/2/0x0.xml` 1,901,699 B, **852** filled, 392,615 numbers; L3 1,062,259 / 213 /
193,684; L4 782,079 / 59 / 125,421; L5 671,245 / 16 / 99,179; L6 492,857 / 4 / 61,429; L7 337,879 / 1 / 29,331; L0/L1 0
filled (placeholders, `MinMeshLevel = 2`). The viewer independently reports "852 touched by level 2 chunk bounds, 172 by
coarser". Mesh numbers: 4,550,655 / 2,616,363 / 1,111,810 / 2,247,741 / 927,681 / 763,202 / 1,391,828.
`UsedMaterialBits` is `uint32` (e.g. `-1062174717` as signed). gamedata bytes / `PropGrid` / `<None>`: colony02
17,752,745 / 10,010 / 62,740; 1,855,206 / 0 / 4,405; 2,478,288 / 34 / 5,574; 2,760,961 / 0 / 6,162; 2,128,467 / 8 / 4,993;
1,575,477 / 0 / 3,354; 2,009,038 / 0 / 4,506.

`data/` = 301 `.a7minfo` (0.625 MB), decoded with the shipped tools (`FileDBReader-3.0.3` + schemas `ctt`, `tmc`,
`Island_RD3D`, `Island_Gamedata`, `Island_Gamedata_V2`, `Island_Gamedata_Colony02`, `a7tinfo`, `map_Gamedata`;
`IslandFormats-46.182` `a7minfo`, `Island_Gamedata_v3`; `RdaConsole-1.2`): `FileDBReader.exe decompress -f <all 301> -c 2 -i
IslandFormats-46.182\a7minfo.xml -y`, 301 in 0.7 s. Record: `<MapSize>128 128</MapSize>`, `ActiveMapGrid` (`bits 508 4094
8190 …`), `<ActiveMapRect>0 0 128 128</ActiveMapRect>`, `VersionList` (`EditorFile` v3, `SessionSettings` v2,
`CameraSequences` v2, `ObjectLabels` v2, `TerrainSettings` v2, `ObjectGroups` v3, `NuggetsMasks` v2, `Regions` v2,
`Nuggets` v8), `MapSource/SourceMap` UTF-16 `.a7me`. So `ObjectLabels`, `TerrainSettings`, `NuggetsMasks`, `Regions`,
`Nuggets` are **document type names in the `.a7minfo` version list**, not tags of `gamedata.data` (consistent with §2.7).
Pool: sessions 137, dlc11 37, dlc03 33, dlc06 27, dlc12 23, dlc01 18, dlc10 14, eoy21 12 = 301. MapSize (= `GridWidth /
NodeSize`, = WS): 64 ×28 (2048), 128 ×105 (4096), 192 ×41 (6144), 256 ×13 (8192), 320 ×82 (10240), 384 ×29 (12288),
768 ×3 (24576); a 768 WS island has `768/4 = 192` L2 nodes per axis = **36,864**. `ActiveMapRect`: `0 0 320 320` ×22,
`24 24 296 296` ×20, `0 0 128 128` ×10, `48 40 96 88` ×7, `0 0 64 64` ×6, `24 32 104 112` ×6, `0 0 192 192` ×6, `32 24 96 96`
×5 — the populated sub-rect (MapSize alone over-estimates bounds by up to 15 %). Versions: `EditorFile` v3 ×212 / v4 ×89;
`Nuggets` v8 ×295 / v9 ×6; schemas `Island_Gamedata.xml`, `Island_Gamedata_V2.xml`, `Island_Gamedata_v3.xml`,
`Island_Gamedata_Colony02.xml`, `island_gamedata_scenario.xml`. The `MapSize` contradiction with §9.3 is in §C.

`.ctt` wrapper: 2,800 pages "failed to decode" — not command-line length, not MAX_PATH, but the `_CTT` wrapper: file
35,946 B, header `"_CTT"` + u32(375,128) + `78 01`, zlib → 375,128 B, stored raw (ratio 1.00). Pipeline: strip 8 bytes →
zlib → FileDB → `FileDBReader decompress -c 2 -i ctt.xml` (1,142,089-byte XML). Engine: `_CTT` at `0x141dcf963`, u32 at
`0x141dcf96b`, inflate at `0x141dcf99e` (→ `ANNO1800-09-TERRAIN-PAGES-MESH.md`).

## 15. Shared-asset reference coverage (`audit/ISLAND-REFS-2026-11-07.md`, 2026-11-07; viewer line numbers of that date; 2026-11-11 totals in §10.1, field-level reference rules in §7.1)

- islands in the index: 301
- audited: 301
- failed: 0
- run: `dotnet src/IslandEditor.Sequence/bin/Debug/net10.0/SequenceCore.dll --island-refs "<game>" <out.csv>`

#### 1. References a viewer code path resolves

Counted per island as distinct declared paths. `unresolved` is what the viewer's own
resolver would not find; the failure column says whether that prints a classified line.

- *kind · document · field · resolver · failure · references · resolved · unresolved*
- `ambient.cube` · ambient.xml · `<DiffuseCubePath0/1/2> <SpecularCubePath0/1/2>` · Dx12Viewer.cs:7785-7817 (LoadIrradianceCube) · NOT FOUND <element> (Dx12Viewer.cs:7800) · 1,806 · 1,806 · 0
- `ambient.global` · ambient.xml · `<GlobalName>` · AmbientSettings.cs:129-154 (TryFind :137-145) · NOT FOUND global ambient (AmbientSettings.cs:153) · 301 · 301 · 0
- `ambient.lut` · ambient.xml · `<LUTTexturePath>` · ColorGradingLut.cs:26-39 (TryFind :35) · error string returned, printed by Program.cs:150 / ShippedPost.cs:131-139 · 177 · 177 · 0
- `ambient.skycube` · ambient.xml · `<SkyBoxPath> <CloudBoxDensePath> <SkyBoxPathNight>` · SkyPass.cs:493-569 (UploadCube :933-957) · NOT FOUND <register> (SkyPass.cs:955) · 602 · 602 · 0
- `engine.bluenoise` · engine config · `data/graphics/effects/noise/blue_noise_32_0.dds` · ShippedPost.cs:153-179; IslandRenderDependencies.cs:20,70 · error string returned by TryReadBlueNoise · 301 · 301 · 0
- `engine.brdf` · engine config · `data/graphics/effects/brdf/prefiltered_environment_brdf.dds` · Dx12Viewer.cs:7919-7930 · NOT FOUND <path> (Dx12Viewer.cs:7927) · 301 · 301 · 0
- `engine.camera` · engine config · `profile.Paths.CameraFile` · EngineCameraPreset.cs:58-63 · NOT FOUND camera preset (Program.cs:233) · 301 · 301 · 0
- `engine.propsets` · engine config · `profile.Paths.PropSetsFile` · IslandSceneLoader.cs:603-604 · no NOT FOUND: PropSetsFile=null is returned silently · 301 · 301 · 0
- `engine.settings` · engine config · `profile.Paths.EngineSettingsFile` · EngineQualitySettings.cs:215-222 · NOT FOUND <path> (LOD distances) (EngineQualitySettings.cs:220) · 301 · 301 · 0
- `gamedata.ambientname` · gamedata.data · `GameSessionManager/SessionSettings/GlobalAmbientName` · IslandSceneLoader.cs:589-596; AmbientSettings.cs:114-127 · NOT FOUND ambient (AmbientSettings.cs:125, Water.cs:66) · 301 · 301 · 0
- `gamedata.placementconfig` · gamedata.data · `DynamicVariation/ConfigFilename` · IslandPlacementAssets.cs:93-98,812-816 · counted as Missing/Unresolved by IslandPlacementAssets · 2 · 0 · 2
- `gamedata.vegetationset` · gamedata.data · `GameSessionManager/SessionSettings/VegetationPropSetName -> prop_sets.xml` · IslandSceneLoader.cs:599-614 (TryFind :604) · no NOT FOUND: PropSetsFile=null and Listed=false are returned silently · 240 · 240 · 0
- `materialset.layer` · material set · `GritDiffuseTexture / CliffDiffuseTexture / CliffNormalTexture` · TerrainMaterialColors.cs:220-222,711-755,807-845 · NOT FOUND <layer> texture (TerrainMaterialColors.cs:723,821) · 903 · 903 · 0
- `materialset.objectfile` · material set · `<Material>/<ObjectFileName>` · TerrainMaterialColors.cs:764-801 (TryFind :772) · RenderOmission (read, resolved, deliberately not rendered) · 1,950 · 1,950 · 0
- `materialset.terrainfile` · material set · `<Material>/<FileName>` · IslandSceneLoader.cs:539,556-562 · only indirect: 'no DiffuseFileName level 0' (TerrainMaterialColors.cs:297) · 8,284 · 8,284 · 0
- `materialset.texture` · material document · `DiffuseFileName / HeightFileName / SpecFileName / NormalFileName` · IslandSceneLoader.cs:568-583; TerrainMaterialColors.cs:294-383 · NOT FOUND material N: no DiffuseFileName level 0 (diffuse only) · 33,037 · 33,037 · 0
- `placement.config` · .cfg / .prp · `<FileName> / PROP / FILE chain` · PlacementGraphic.cs:140-195; IslandPlacementAssets.cs:615-690 · unresolved/missing (PropModels.cs:311-327) · 20,072 · 20,072 · 0
- `placement.mesh` · .cfg · `MODEL/FileName (.rdm)` · PlacementGraphic.cs:140-159; PropModels.cs:367-394 · unresolved reference (PropModels.cs:386-390) · 22,414 · 22,414 · 0
- `placement.missing` · .cfg / .prp · `(chain file the install does not hold)` · IslandPlacementAssets.cs:630-663 · reported as a named-file not shipped (PropModels.cs:613) · 21 · 0 · 21
- `placement.texture` · .cfg / .prp · `cModelDiffTex / cModelNormalTex / cModelMetallicTex` · PropModels.cs:446-447,555 (ResolveTexture :823-850) · diffuse miss counted (PropModels.cs:456-460); normal/metallic miss silent · 18,159 · 18,159 · 0
- `prop.mesh` · .prp · `MeshFileName (.rdm)` · PropModels.cs:96-101 · unresolved reference (PropModels.cs:98) · 12,646 · 12,646 · 0
- `prop.resource` · .prp · `every data/ value the descriptor names (.rdm / .dds / .psd)` · IslandSceneLoader.cs:266-397 (ResolvePath :442-465, AddMipChain :467-514) · unresolved list (PropModels.cs:685) · 65,795 · 65,516 · 279
- `rd3d.mapimage` · rd3d.data · `(implicit) activemapimage.png / gamemapimage_0.dds / mapimage_0.dds / mapimage*.png` · IslandSceneLoader.cs:88-119 · printed as NOT FOUND inside the mapimages line (IslandSceneLoader.cs:59), not classified · 1,204 · 1,204 · 0
- `rd3d.materialset` · rd3d.data · `Terrain/MaterialSetFileName` · IslandSceneLoader.cs:516-528 (TryFind :525) · NOT FOUND material set (TerrainMaterialColors.cs:212-216) · 203 · 203 · 0
- `rd3d.propfile` · rd3d.data · `PropGrid/FileNames/None` · IslandSceneLoader.cs:213,326-336 + PropModels.cs:68,772-794 · unresolved prop descriptor (PropModels.cs:71, :685) · 15,927 · 15,927 · 0
- `tmc.groundobject` · .tmc · `Meshes/map/None/GroundObjects/None/FileName (.prp)` · Terrain.cs:705-719; Program.cs:267-283; PropModels.cs:68,772-794 · unresolved prop descriptor (PropModels.cs:71, :685) · 725 · 725 · 0

##### Unresolved samples

- `gamedata.placementconfig` (2): `test_data\graphics\dummy_bjoern\cutout_sphere.cfg` · `test_data\graphics\dummy\david\market\props\Basket.cfg`
- `placement.missing` (21): `1000101: test_data/graphics/dummy_bjoern/cutout_sphere.cfg is named by the shipped documents and is not present in this data source` · `1000101: test_data/graphics/dummy/david/market/props/Basket.cfg is named by the shipped documents and is not present in this data source` · `1000101: data/dev/graphics/placeholder/placeholder.cfg is named by the shipped documents and is not present in this data source` · `120243: data/dlc06/graphics/buildings/storytelling/fortress/fortress_square_01_02.cfg names data/dlc06/graphics/buildings/storytelling/fortress/rdm/fortress_square_01_02_lod0.rdm (named by data/dlc06/graphics/buildings/storytelling/fortress/fortress_square_01_02.cfg), which this data source does not hold` · `120243: data/dlc06/graphics/buildings/storytelling/fortress/fortress_square_01_02.cfg names data/dlc06/graphics/buildings/storytelling/fortress/rdm/fortress_square_01_02_lod0.rdm (named by data/dlc06/graphics/buildings/storytelling/fortress/fortress_square_01_02.cfg), which this data source does not hold`
- `prop.resource` (279): `data/graphics/props/earth/flowers_earth/maps/flower_earth_diff.psd` · `data/graphics/props/earth/flowers_earth/maps/flower_earth_diff.psd` · `data/graphics/props/earth/flowers_earth/maps/flower_earth_diff.psd` · `data/graphics/props/earth/flowers_earth/maps/flower_earth_diff.psd` · `data/graphics/props/earth/flowers_earth/maps/flower_earth_diff.psd`

#### 2. Every field that names a file

`followed` is decided from the code, not from a path match: a field is followed only when a
reader names it. An unfollowed field is a gap even when the file exists.

- *family · field · ext · occurrences · followed · evidence / reason*
- cfg · `Config/PropContainers/Config/Props/Config/FileName` · .prp · 28,568 · yes · yes: PlacementGraphic.cs:140-195; IslandPlacementAssets.cs:615-690
- prp · `Prop/MeshFileName` · .rdm · 25,383 · yes · yes: PropModels.cs:96-101
- cfg · `Config/Models/Config/Animations/Config/FileName` · .rdm · 21,448 · no · **no**: animation clip: named in UndeclaredMeshPaths, never drawn (ObjectConfig.cs:74-81)
- prp · `Prop/Materials/Material/cPropDiffuseTex` · .psd · 19,533 · yes · yes: IslandSceneLoader.cs:266-397 (ResolvePath :442-465, AddMipChain :467-514)
- cfg · `Config/Models/Config/Materials/Config/cModelDiffTex` · .psd · 17,537 · yes · yes: PropModels.cs:446-447,555 (ResolveTexture :823-850)
- cfg · `Config/Models/Config/Materials/Config/cSeparateAOTex` · .png · 17,373 · no · **no**: separate AO mask (PROP-MODELS.md:417; the shipped model shader gates it with DISABLE_SEPARATE_AO_TEXTURE, ENGINE-PROP-SHADING.md:401); the viewer's model shader has no separate-AO input
- cfg · `Config/Models/Config/FileName` · .rdm · 17,096 · yes · yes: PlacementGraphic.cs:140-159; PropModels.cs:367-394
- rd3d.data · `PropGrid/FileNames/None` · .prp · 15,849 · yes · yes: IslandSceneLoader.cs:213,326-336 + PropModels.cs:68,772-794
- cfg · `Config/Models/Config/Materials/Config/cModelNormalTex` · .psd · 14,849 · yes · yes: PropModels.cs:446-447,555 (ResolveTexture :823-850)
- prp · `Prop/Materials/Material/cPropNormalTex` · .psd · 13,438 · no · **no**: resolved only for Type=Terrain or Plant with NORMAL_MAP_ENABLED (PropModels.cs); never bound through the model decode
- cfg · `Config/Files/Config/FileName` · .cfg · 13,433 · yes · yes: PlacementGraphic.cs:140-195; IslandPlacementAssets.cs:615-690
- cfg · `Config/Models/Config/Materials/Config/cModelMetallicTex` · .psd · 13,417 · yes · yes: PropModels.cs:446-447,555 (ResolveTexture :823-850)
- materialset.xml · `FileName` · .xml · 8,284 · yes · yes: IslandSceneLoader.cs:539,556-562
- materialset.xml · `DiffuseFileName` · .psd · 8,218 · yes · yes: IslandSceneLoader.cs:568-583; TerrainMaterialColors.cs:294-383
- materialset.xml · `HeightFileName` · .psd · 8,053 · yes · yes: IslandSceneLoader.cs:568-583; TerrainMaterialColors.cs:294-383
- materialset.xml · `NormalFileName` · .psd · 8,053 · yes · yes: IslandSceneLoader.cs:568-583; TerrainMaterialColors.cs:294-383
- materialset.xml · `SpecFileName` · .psd · 7,840 · yes · yes: IslandSceneLoader.cs:568-583; TerrainMaterialColors.cs:294-383
- cfg · `Config/Models/Config/Materials/Config/cHeightMap` · .png · 7,701 · no · **no**: parallax height map (SHADER-DEFINE-TABLE.md:355, include/model_materials.fxh:17); the viewer's model shader has no parallax path
- cfg · `Config/Models/Config/Materials/Config/cWindRippleTex` · .psd · 7,661 · no · **no**: wind-ripple mask; the shipped model shader gates it with ENABLE_MODEL_WIND_RIPPLES (ENGINE-PROP-SHADING.md:400); the viewer has no wind pass
- prp · `Prop/Materials/Material/cPropTerrainDiffuseTex` · .psd · 6,469 · yes · yes: IslandSceneLoader.cs:266-397 (ResolvePath :442-465, AddMipChain :467-514)
- prp · `Prop/Materials/Material/cPropTerrainNormalTex` · .psd · 6,469 · yes · yes: IslandSceneLoader.cs:266-397 (ResolvePath :442-465, AddMipChain :467-514)
- prp · `Prop/Materials/Material/cModelDiffTex` · .psd · 5,583 · yes · yes: IslandSceneLoader.cs:266-397 (ResolvePath :442-465, AddMipChain :467-514)
- prp · `Prop/Materials/Material/cModelNormalTex` · .psd · 5,301 · yes · yes: IslandSceneLoader.cs:266-397 (ResolvePath :442-465, AddMipChain :467-514)
- prp · `Prop/Materials/Material/cModelMetallicTex` · .psd · 4,954 · yes · yes: IslandSceneLoader.cs:266-397 (ResolvePath :442-465, AddMipChain :467-514)
- cfg · `Config/Models/Config/Materials/Config/cModelMetallicTex` · .png · 4,300 · yes · yes: PropModels.cs:446-447,555 (ResolveTexture :823-850)
- cfg · `Config/Decals/Config/Materials/Config/cModelDiffTex` · .psd · 3,982 · no · **no**: decal config: a DECAL node declares no MODEL, so the placement walk classifies it non-drawable and returns before its materials (PlacementGraphic.cs:122-139)
- cfg · `Config/Decals/Config/Materials/Config/cModelNormalTex` · .psd · 3,913 · no · **no**: decal config: a DECAL node declares no MODEL, so the placement walk classifies it non-drawable and returns before its materials (PlacementGraphic.cs:122-139)
- cfg · `Config/Decals/Config/DetailTemplateFileName` · .prp · 3,467 · no · **no**: decal config: a DECAL node declares no MODEL, so the placement walk classifies it non-drawable and returns before its materials (PlacementGraphic.cs:122-139)
- prp · `Prop/Materials/Material/cPropNormalTex` · .png · 2,975 · no · **no**: resolved only for Type=Terrain or Plant with NORMAL_MAP_ENABLED (PropModels.cs); never bound through the model decode
- cfg · `Config/Models/Config/Materials/Config/cModelNormalTex` · .png · 2,931 · yes · yes: PropModels.cs:446-447,555 (ResolveTexture :823-850)
- materialset.xml · `ObjectFileName` · .prp · 1,950 · yes · yes: TerrainMaterialColors.cs:764-801 (TryFind :772)
- prp · `Prop/Materials/Material/cSeparateAOTex` · .png · 1,942 · no · **no**: separate AO mask (PROP-MODELS.md:417); same gap as the .cfg key
- cfg · `Config/Decals/Config/Materials/Config/cModelMetallicTex` · .psd · 1,664 · no · **no**: decal config: a DECAL node declares no MODEL, so the placement walk classifies it non-drawable and returns before its materials (PlacementGraphic.cs:122-139)
- cfg · `Config/Decals/Config/Materials/Config/cHeightMap` · .png · 1,609 · no · **no**: decal config: a DECAL node declares no MODEL, so the placement walk classifies it non-drawable and returns before its materials (PlacementGraphic.cs:122-139)
- cfg · `Config/Decals/Config/Materials/Config/cModelMetallicTex` · .png · 1,246 · no · **no**: decal config: a DECAL node declares no MODEL, so the placement walk classifies it non-drawable and returns before its materials (PlacementGraphic.cs:122-139)
- cfg · `Config/Clothes/Config/FileName` · .rdm · 959 · no · **no**: cloth mesh: counted and reported as a RenderOmission, never drawn (PlacementGraphic.cs:116-121)
- cfg · `Config/Clothes/Config/Materials/Config/cClothDiffuseTex` · .psd · 959 · no · **no**: cloth mesh: counted and reported as a RenderOmission, never drawn (PlacementGraphic.cs:116-121)
- cfg · `Config/Clothes/Config/Materials/Config/cClothNormalTex` · .psd · 945 · no · **no**: cloth mesh: counted and reported as a RenderOmission, never drawn (PlacementGraphic.cs:116-121)
- cfg · `Config/Decals/Config/Materials/Config/cHeightMap` · .psd · 942 · no · **no**: decal config: a DECAL node declares no MODEL, so the placement walk classifies it non-drawable and returns before its materials (PlacementGraphic.cs:122-139)
- cfg · `Config/Decals/Config/Materials/Config/cSeparateAOTex` · .png · 873 · no · **no**: decal config: a DECAL node declares no MODEL, so the placement walk classifies it non-drawable and returns before its materials (PlacementGraphic.cs:122-139)
- cfg · `Config/Models/Config/Materials/Config/cNightGlowMap` · .psd · 815 · no · **no**: night-glow mask; the shipped model shader gates it with DISABLE_NIGHT_GLOW (ENGINE-PROP-SHADING.md:403); the viewer has no night-glow pass
- .tmc · `GroundObjects/FileName` · .prp · 725 · yes · yes: Terrain.cs:705-719; Program.cs:267-283; PropModels.cs:68,772-794
- prp · `Prop/Materials/Material/cModelMetallicTex` · .png · 631 · yes · yes: IslandSceneLoader.cs:266-397 (ResolvePath :442-465, AddMipChain :467-514)
- prp · `Prop/Materials/Material/cModelSpecOcclusionTex` · .png · 619 · no · **no**: dead key: no shipped shader reads it (ENGINE-PROP-SHADING.md §12), so not resolving it loses nothing
- prp · `Prop/Materials/Material/cWindRippleTex` · .psd · 593 · no · **no**: wind-ripple mask; the viewer has no wind pass
- cfg · `Config/Models/Config/Materials/Config/cModelDiffTex` · .png · 543 · yes · yes: PropModels.cs:446-447,555 (ResolveTexture :823-850)
- materialset.xml · `SpecFileName` · .png · 411 · yes · yes: IslandSceneLoader.cs:568-583; TerrainMaterialColors.cs:294-383
- cfg · `Config/Models/Config/Materials/Config/cModelSpecOcclusionTex` · .png · 405 · no · **no**: dead key: no shipped shader reads it (ENGINE-PROP-SHADING.md §12), so not resolving it loses nothing
- prp · `Prop/Materials/Material/cPropTintTex` · .psd · 364 · no · **no**: prop tint mask, Plant effect only (ENGINE-PROP-SHADING.md:617); the viewer's plant path applies the island tint atlas and has no prop-tint input
- ambient.xml · `DiffuseCubePath0` · .dds · 301 · yes · yes: Dx12Viewer.cs:7785-7817 (LoadIrradianceCube)
- ambient.xml · `DiffuseCubePath1` · .dds · 301 · yes · yes: Dx12Viewer.cs:7785-7817 (LoadIrradianceCube)
- ambient.xml · `DiffuseCubePath2` · .dds · 301 · yes · yes: Dx12Viewer.cs:7785-7817 (LoadIrradianceCube)
- ambient.xml · `SkyBoxPath` · .dds · 301 · yes · yes: SkyPass.cs:493-569 (UploadCube :933-957)
- ambient.xml · `SkyBoxPathNight` · .dds · 301 · yes · yes: SkyPass.cs:493-569 (UploadCube :933-957)
- ambient.xml · `SpecularCubePath0` · .dds · 301 · yes · yes: Dx12Viewer.cs:7785-7817 (LoadIrradianceCube)
- ambient.xml · `SpecularCubePath1` · .dds · 301 · yes · yes: Dx12Viewer.cs:7785-7817 (LoadIrradianceCube)
- ambient.xml · `SpecularCubePath2` · .dds · 301 · yes · yes: Dx12Viewer.cs:7785-7817 (LoadIrradianceCube)
- materialset.xml · `GritDiffuseTexture` · .psd · 301 · yes · yes: TerrainMaterialColors.cs:220-222,711-755,807-845
- cfg · `Config/Clothes/Config/Materials/Config/cClothRippleTex` · .psd · 288 · no · **no**: cloth mesh: counted and reported as a RenderOmission, never drawn (PlacementGraphic.cs:116-121)
- prp · `Prop/Materials/Material/cModelNormalTex` · .png · 284 · yes · yes: IslandSceneLoader.cs:266-397 (ResolvePath :442-465, AddMipChain :467-514)
- materialset.xml · `CliffNormalTexture` · .png · 268 · yes · yes: TerrainMaterialColors.cs:220-222,711-755,807-845
- prp · `Prop/Materials/Material/cPropArcticSpecTex` · .psd · 249 · no · **no**: no viewer code path names this field
- prp · `Prop/Materials/Material/cPropDiffuseTex` · .png · 240 · yes · yes: IslandSceneLoader.cs:266-397 (ResolvePath :442-465, AddMipChain :467-514)
- rd3d.data · `Terrain/MaterialSetFileName` · .xml · 203 · yes · yes: IslandSceneLoader.cs:516-528 (TryFind :525)
- materialset.xml · `HeightFileName` · .png · 198 · yes · yes: IslandSceneLoader.cs:568-583; TerrainMaterialColors.cs:294-383
- materialset.xml · `NormalFileName` · .png · 198 · yes · yes: IslandSceneLoader.cs:568-583; TerrainMaterialColors.cs:294-383
- prp · `Prop/Materials/Material/cPropTerrainArcticSpecTex` · .png · 181 · no · **no**: no viewer code path names this field
- prp · `Prop/Materials/Material/cSeparateAOTex` · .psd · 179 · no · **no**: separate AO mask (PROP-MODELS.md:417); same gap as the .cfg key
- ambient.xml · `LUTTexturePath` · .png · 177 · yes · yes: ColorGradingLut.cs:26-39 (TryFind :35)
- prp · `Prop/Materials/Material/cPropTerrainDiffuseTex` · .png · 172 · yes · yes: IslandSceneLoader.cs:266-397 (ResolvePath :442-465, AddMipChain :467-514)
- prp · `Prop/Materials/Material/cPropTerrainNormalTex` · .png · 172 · yes · yes: IslandSceneLoader.cs:266-397 (ResolvePath :442-465, AddMipChain :467-514)
- materialset.xml · `CliffDiffuseTexture` · .png · 159 · yes · yes: TerrainMaterialColors.cs:220-222,711-755,807-845
- materialset.xml · `CliffDiffuseTexture` · .psd · 142 · yes · yes: TerrainMaterialColors.cs:220-222,711-755,807-845
- prp · `Prop/Materials/Material/cPropTerrainArcticSpecTex` · .psd · 132 · no · **no**: no viewer code path names this field
- materialset.xml · `SlushDiffuseTexture` · .png · 101 · no · **no**: no consumer: IslandRenderDependencies copies it for packaging, TerrainMaterialColors loads only Grit/Cliff/CliffNormal
- materialset.xml · `SlushHeightTexture` · .png · 101 · no · **no**: no consumer: same as SlushDiffuseTexture
- materialset.xml · `SlushNormalTexture` · .png · 101 · no · **no**: no consumer: same as SlushDiffuseTexture
- cfg · `Config/Clothes/Config/Materials/Config/cClothDyeMask` · .psd · 96 · no · **no**: cloth mesh: counted and reported as a RenderOmission, never drawn (PlacementGraphic.cs:116-121)
- cfg · `Config/Models/Config/Materials/Config/cDyeMask` · .psd · 84 · no · **no**: dye mask; the shipped model shader gates it with DISABLE_DYE_MASK (ENGINE-PROP-SHADING.md:401) and the viewer applies the placement colour only
- rd3d.data · `PropGrid/FileNames/None` · .brp · 78 · yes · yes: IslandSceneLoader.cs:213,326-336 + PropModels.cs:68,772-794
- cfg · `Config/Decals/Config/Materials/Config/cModelNormalTex` · .png · 74 · no · **no**: decal config: a DECAL node declares no MODEL, so the placement walk classifies it non-drawable and returns before its materials (PlacementGraphic.cs:122-139)
- materialset.xml · `DiffuseFileName` · .png · 66 · yes · yes: IslandSceneLoader.cs:568-583; TerrainMaterialColors.cs:294-383
- cfg · `Config/Models/Config/Materials/Config/cWaterDetailTex` · .psd · 46 · no · **no**: no viewer code path names this field
- materialset.xml · `CliffNormalTexture` · .psd · 33 · yes · yes: TerrainMaterialColors.cs:220-222,711-755,807-845
- materialset.xml · `SubSurfaceTexture` · .psd · 33 · no · **no**: no consumer: no subsurface pass in the viewer
- cfg · `Config/Models/Config/Materials/Config/cWaterDetailNormTex` · .psd · 29 · no · **no**: no viewer code path names this field
- cfg · `Config/Models/Config/Materials/Config/cWaterFlowTex` · .psd · 29 · no · **no**: no viewer code path names this field
- prp · `Prop/Material/cPropDiffuseTex` · .psd · 26 · yes · yes: IslandSceneLoader.cs:266-397 (ResolvePath :442-465, AddMipChain :467-514)
- prp · `Prop/Material/cPropNormalTex` · .psd · 26 · no · **no**: resolved only for Type=Terrain or Plant with NORMAL_MAP_ENABLED (PropModels.cs); never bound through the model decode
- cfg · `Config/Lights/Config/LightTexture` · .psd · 18 · no · **no**: light config: a LIGHT node declares no MODEL, so it is classified non-drawable (PlacementGraphic.cs:122-139); the viewer draws no light rig
- cfg · `Config/Models/Config/Materials/Config/cWaterDetailNormTex` · .png · 17 · no · **no**: no viewer code path names this field
- cfg · `Config/Decals/Config/Materials/Config/cModelSpecOcclusionTex` · .png · 15 · no · **no**: decal config: a DECAL node declares no MODEL, so the placement walk classifies it non-drawable and returns before its materials (PlacementGraphic.cs:122-139)
- prp · `Prop/Material/cModelDiffTex` · .psd · 15 · yes · yes: IslandSceneLoader.cs:266-397 (ResolvePath :442-465, AddMipChain :467-514)
- prp · `Prop/Material/cModelMetallicTex` · .psd · 15 · yes · yes: IslandSceneLoader.cs:266-397 (ResolvePath :442-465, AddMipChain :467-514)
- prp · `Prop/Material/cModelNormalTex` · .psd · 15 · yes · yes: IslandSceneLoader.cs:266-397 (ResolvePath :442-465, AddMipChain :467-514)
- prp · `Prop/Material/cSeparateAOTex` · .png · 15 · no · **no**: separate AO mask (PROP-MODELS.md:417); same gap as the .cfg key
- cfg · `Config/Models/Config/Materials/Config/cHeightMap` · .psd · 13 · no · **no**: parallax height map (SHADER-DEFINE-TABLE.md:355, include/model_materials.fxh:17); the viewer's model shader has no parallax path
- cfg · `Config/Decals/Config/Materials/Config/cModelDiffTex` · .png · 5 · no · **no**: decal config: a DECAL node declares no MODEL, so the placement walk classifies it non-drawable and returns before its materials (PlacementGraphic.cs:122-139)
- prp · `Prop/Materials/Material/cPropArcticSpecTex` · .png · 5 · no · **no**: no viewer code path names this field
- prp · `Prop/Materials/Material/cSubSurfaceTex` · .png · 5 · no · **no**: no viewer code path names this field
- cfg · `Config/Models/Config/Materials/Config/cSeparateAOTex` · .psd · 4 · no · **no**: separate AO mask (PROP-MODELS.md:417; the shipped model shader gates it with DISABLE_SEPARATE_AO_TEXTURE, ENGINE-PROP-SHADING.md:401); the viewer's model shader has no separate-AO input
- prp · `Prop/Materials/Material/cSubSurfaceTex` · .psd · 4 · no · **no**: no viewer code path names this field
- prp · `Prop/Material/cModelSpecOcclusionTex` · .png · 3 · no · **no**: dead key: no shipped shader reads it (ENGINE-PROP-SHADING.md §12), so not resolving it loses nothing
- gamedata.data · `placement/DynamicVariation/ConfigFilename` · .cfg · 2 · yes · yes: IslandPlacementAssets.cs:93-98,812-816
- prp · `Prop/Materials/Material/cModelDiffTex` · .png · 2 · yes · yes: IslandSceneLoader.cs:266-397 (ResolvePath :442-465, AddMipChain :467-514)

#### 3. Shared pool families

`referenced` means a followed reference kind resolved at least one file with that extension
during this run. `outside` is the part of the family that no island folder contains.

- *ext · files · outside island folders · referenced by a followed kind · classification · sample outside an island*
- .dds · 160,374 · 93,885 · yes · referenced: read by a followed kind · `data/cdlc04/graphics/vehicles/airship/maps/airship_damaged_diff_0.dds`
- .wem · 70,997 · 70,997 · no · not needed: Wwise audio bank. The viewer has no audio path and already prints `RenderOmission audio` (IslandPlacementAssets.cs:552-557) · `data/sound/generatedsoundbanks/windows/1000087087.wem`
- .fxo · 56,832 · 56,832 · no · not needed: compiled shader container. The viewer runs its own HLSL ports of the shipped .fx/.fxh sources; .fxo is read only by the offline ShaderAudit (GameEngineConstants.cs:24) · `data/shaders/cache/1322b0adf14ac311be950389d1a13dc9_0149259f6ac9ea4e31a6d42d97e98883_015af8df2b6b6d823c3f762cd93a96c4.fxo`
- .ctt · 52,547 · 3,100 · yes · needed and read: the island's height pages (HeightPageReader); island-local · `data/dlc12/scenario04/sessions/islands/colony01/hub_island_01/_gamedata/hub_island_01/normalmaps/0/2x7.ctt`
- .tmc · 26,339 · 1,538 · yes · needed and read: the island's mesh pages (MeshPageReader, Terrain.cs); island-local, so no shared reference is counted · `data/dlc12/scenario04/sessions/islands/colony01/hub_island_01/_gamedata/hub_island_01/meshes/0/0x0.tmc`
- .rdm · 23,790 · 23,790 · yes · referenced: read by a followed kind · `data/cdlc04/graphics/vehicles/airship/anim/airships_destruction_01.rdm`
- .ifo · 10,206 · 10,206 · no · not needed: `<Info>` document (BoundingBox / Position / Rotation) shipped beside an object; no viewer reader and no island document names one · `data/cdlc04/graphics/vehicles/airship/airship.ifo`
- .cfg · 7,927 · 7,927 · yes · referenced: read by a followed kind · `data/cdlc04/graphics/vehicles/airship/airship.cfg`
- .bfg · 7,885 · 7,885 · no · not needed: binary geometry blob shipped beside buildings and units; no viewer reader and no island document names one (the viewer draws the .rdm chain) · `data/cdlc04/graphics/vehicles/airship/airship.bfg`
- .brp · 3,424 · 3,424 · yes · partially needed: a .brp is a FileDB prop descriptor. The viewer prefers the same-stem .prp and reports the .brp-only case as a RenderOmission (PropModels.cs:75-85) · `data/cdlc05/graphics/props/decals/dirt_01.brp`
- .prp · 3,405 · 3,405 · yes · referenced: read by a followed kind · `data/cdlc05/graphics/props/decals/dirt_01.prp`
- .py · 2,185 · 2,185 · no · not needed: game script, never named by an island document · `data/script/benchmark/test1.py`
- .pyc · 2,151 · 2,151 · no · not needed: compiled game script, never named by an island document · `data/script/benchmark/__pycache__/bench.cpython-35.pyc`
- .fc · 2,017 · 2,017 · no · not needed: `<DummyRoot><Groups>` XML shipped beside an ornamental building (group list); no viewer reader and no island document names one · `data/cdlc05/graphics/buildings/ornamental/canal/irrigation_channel_ground.fc`
- .png · 979 · 118 · yes · referenced: read by a followed kind · `data/config/http/img/favicon.png`
- .json · 864 · 864 · no · not needed: UI/web data, never named by an island document · `data/config/http/libs/d3-sunburst/examples/visit-sequences.json`
- .data · 695 · 322 · yes · needed and read: the ` · rd3d.data` / ` · gamedata.data` members inside the .a7m (IslandSceneLoader); island-local · `data/dlc01/sessions/islands/pool/moderate_3rdparty06_01/moderate_3rdparty06_01.a7m · gamedata.data`
- .xml · 415 · 415 · yes · referenced: read by a followed kind · `data/config/engine/ambientsettings/global/anno_7.xml`
- .rdp · 307 · 307 · no · not needed: particle/effect definition; the viewer has no particle pass (already a RenderOmission) · `data/cdlc14/graphics/buildings/public/service_07/effects/lightning_loop_v01.rdp`
- .a7m · 301 · 155 · yes · needed and read: the island container (GameIsland.Open); island-local, so it is not a shared reference · `data/dlc01/sessions/islands/pool/moderate_3rdparty06_01/moderate_3rdparty06_01.a7m`
- .a7minfo · 301 · 155 · yes · needed and read: the island index record (IslandCatalog); island-local · `data/dlc01/sessions/islands/pool/moderate_3rdparty06_01/moderate_3rdparty06_01.a7minfo`
- .a7me · 258 · 154 · no · not needed for the render: `<AnnoEditorLevel>` (FileVersion, Dimensions, grid). The renderer never reads it; EditorLevelFile reads it only for a dimension/grid consistency check (EditorLevel.cs:85-345) · `data/dlc01/sessions/islands/pool/moderate_3rdparty06_01/moderate_3rdparty06_01.a7me`
- .txt · 242 · 242 · no · not needed: game text data, never named by an island document · `data/blacklists/brazilian.txt`
- .dectest · 143 · 143 · no · not needed: script test fixture, never named by an island document · `data/script/lib/test/decimaltestdata/abs.dectest`

#### 4. Declared engine inputs

`GameEngineTextureSet` is the profile's own list of engine textures (`GameEngineTextureSet.cs:5-52`).
Nothing in the viewer resolves this list. Blue noise is handled separately by
`IslandRenderDependencies.BlueNoisePath` (`ShippedPost.cs:153-179`); it is not a member of this
list in the Anno 1800 profile. Three of the five entries name an authoring `.psd`/`.png` and are
not present in the index under that name at all.

- *path · present in the index · read by a render path*
- `data/graphics/effects/water/foam01.psd` · no · **no**
- `data/graphics/effects/noise/noise_tex_3_16.png` · no · **no**
- `data/graphics/effects/noise/noise01.png` · no · **no**
- `data/graphics/effects/noise/noise_3d.dds` · yes · **no**
- `data/graphics/effects/underwater/underwater_heightmap_quarter_0.dds` · yes · **no**

`data/config/engine/posteffects/post/default.pfx` is likewise cited by the ported post chain
(Dx12Viewer.cs:1871-1900) and never read at run time.

## 16. Early reports (2026-11-02 `archive/testings/*`) — INFERRED unless restated with evidence above

These are uncited generated reports from the first island tools. Their populations agree with the later audits (301 islands, 0 failed; 2,181,668 prop instances; 44 managers) but no row carries an address or a reproducible command beyond the tool name, so every fact below is **INFERRED** (generated listing). Where a later section states the same fact with evidence, that section wins.

### 16.1 Page-set audit (`AUDIT-ISLANDS.md`, undated; B1–B11 steps; key result: material-map ids `{22, 27, 28, 29}` unknown to the set on 299/301 — see ANNO1800-10)

Read-only measurements of every island bundle shipped in the retail install: the terrain header,
the material set and its material-map ids, the height/tint/mesh page sets and the prop grid. No
project source was built or edited and the game was not launched.

Current whole-population reader gate: `SequenceCore --island-audit "<game>" <csv>` with no island
filter — **300 PASS, 1 FINDING** (the `data/sessions/_benchmark/` fixture); see
`docs/anno1800/audit/ALL-ISLAND-TESTS.md` for the gate table.

##### Method

Tooling (prebuilt, unmodified):

```
SequenceCore  C:\Users\vadim\AppData\Local\Temp\opencode\build-seqcore\x64\Debug\net10.0\SequenceCore.exe
RdaConsole    C:\Users\vadim\AppData\Local\Temp\opencode\build-tool-RdaConsole\x64\Debug\net10.0\RdaConsole.exe
game folder   C:\Program Files (x86)\Steam\steamapps\common\Anno 1800
```

1. Island list:

   ```powershell
   & "<RdaConsole>" find "<game folder>" "*.a7m"
   ```

   The listing returned **301** `*.a7m` entries; the file stem was taken from each and **301 unique stems** remained (no duplicates).

2. Per island, the bundle's `rd3d.data` and its page sets were read and the `[B]` block captured
   verbatim. The island is resolved by substring match on the indexed path, so the tint-page line
   of B10 was also checked: in **301/301** runs it named `…/_gamedata/<stem>/tintmaps/…`, i.e.
   every stem resolved to its own bundle and not to a longer sibling (e.g. `moderate_l_07` did not
   resolve to `moderate_l_07_river_01`).

3. For each island, lines `B1`–`B11` of the `[B]` block were parsed into PASS/FAIL plus the exact
   detail text, and aggregated.

##### Totals per step

- *step · check · PASS · FAIL · total*
- `B1` · rd3d terrain header · 301 · 0 · 301
- `B2` · island ambient resolves · 301 · 0 · 301
- `B3` · material set resolves · 301 · 0 · 301
- `B4` · material set lists resolvable materials · 301 · 0 · 301
- `B5` · material textures resolve (.psd -> _N.dds) · 301 · 0 · 301
- `B6` · material map ids resolve in the set · 2 · 299 · 301
- `B7` · height pages match rd3d flags · 301 · 0 · 301
- `B8` · tint pages match rd3d flags · 301 · 0 · 301
- `B9` · mesh pages match HasMeshArray · 46 · 255 · 301
- `B10` · tint page size matches rd3d · 301 · 0 · 301
- `B11` · prop files and instances resolve · 285 · 16 · 301

B1, B2, B3, B4, B5, B7, B8 and B10 passed on every one of the 301 islands. Only B6, B9 and B11 have failures.

##### Per-step failure table

- *step · check · failing islands · distinct detail texts*
- `B6` · material map ids resolve in the set · 299 · 126
- `B9` · mesh pages match HasMeshArray · 255 · 125
- `B11` · prop files and instances resolve · 16 · 3

Failure signatures (which steps fail together):

- *failing steps · islands*
- B6 + B9 · 250
- B6 · 33
- B6 + B11 · 12
- B6 + B9 + B11 · 4
- (none — all 11 passed) · 1
- B9 · 1

##### Exact failures

Detail text is quoted from the tool output. No detail line exceeded 300 characters, so nothing below is cut.

###### B6 — material map ids resolve in the set: FAIL on 299/301 islands

The set of unknown ids is always a subset of `{22, 27, 28, 29}`, and the declared id list is identical on all 301 islands. Grouping the 299 failures by the exact `unknown [...]` text:

- *unknown ids · islands*
- `[27,28,29]` · 244
- `[28,29]` · 29
- `[22,27,28,29]` · 24
- `[28]` · 2

Two islands pass this step: `campaign_moderate_player01_01` and `moderate_3rdparty08_01` (both print `unknown []`).

First 15 failing islands, verbatim detail:

```
benchmark_island: 409,600 B ids (102,400 blocks), 30 id(s) used, unknown [22,27,28,29], declared [0,1,2,3,4,5,6,7,8,9,10,11,12,13,14,15,16,17,18,19,20,21,23,24,25,26,30,31,32,33,34,35,36,37,38,39,41]  candidates: a_test_01_bjoern.xml, south_america_01.xml, terra_01_old.xml
campaign_colony01_atoll_01: 589,824 B ids (147,456 blocks), 29 id(s) used, unknown [27,28,29], declared [0,1,2,3,4,5,6,7,8,9,10,11,12,13,14,15,16,17,18,19,20,21,23,24,25,26,30,31,32,33,34,35,36,37,38,39,41]  candidates: south_america_01.xml, terra_01_old.xml
campaign_colony01_burnt_island_01: 147,456 B ids (36,864 blocks), 28 id(s) used, unknown [27,28,29], declared [0,1,2,3,4,5,6,7,8,9,10,11,12,13,14,15,16,17,18,19,20,21,23,24,25,26,30,31,32,33,34,35,36,37,38,39,41]  candidates: south_america_01.xml, terra_01_old.xml
campaign_colony01_la_isla_01: 409,600 B ids (102,400 blocks), 26 id(s) used, unknown [27,28,29], declared [0,1,2,3,4,5,6,7,8,9,10,11,12,13,14,15,16,17,18,19,20,21,23,24,25,26,30,31,32,33,34,35,36,37,38,39,41]  candidates: a_test_01_bjoern.xml, south_america_01.xml, terra_01_old.xml
campaign_colony01_prologue: 409,600 B ids (102,400 blocks), 28 id(s) used, unknown [27,28,29], declared [0,1,2,3,4,5,6,7,8,9,10,11,12,13,14,15,16,17,18,19,20,21,23,24,25,26,30,31,32,33,34,35,36,37,38,39,41]  candidates: south_america_01.xml, terra_01_old.xml
campaign_colony01_prologue_deco: 589,824 B ids (147,456 blocks), 9 id(s) used, unknown [27,28,29], declared [0,1,2,3,4,5,6,7,8,9,10,11,12,13,14,15,16,17,18,19,20,21,23,24,25,26,30,31,32,33,34,35,36,37,38,39,41]  candidates: a_test_01_bjoern.xml, south_america_01.xml, terra_01_old.xml
campaign_colony01_prosperity_01: 409,600 B ids (102,400 blocks), 29 id(s) used, unknown [27,28,29], declared [0,1,2,3,4,5,6,7,8,9,10,11,12,13,14,15,16,17,18,19,20,21,23,24,25,26,30,31,32,33,34,35,36,37,38,39,41]  candidates: south_america_01.xml, terra_01_old.xml
campaign_moderate_enemy01_01: 409,600 B ids (102,400 blocks), 30 id(s) used, unknown [22,27,28,29], declared [0,1,2,3,4,5,6,7,8,9,10,11,12,13,14,15,16,17,18,19,20,21,23,24,25,26,30,31,32,33,34,35,36,37,38,39,41]  candidates: a_test_01_bjoern.xml, south_america_01.xml, terra_01_old.xml
campaign_moderate_pyrphorians01: 147,456 B ids (36,864 blocks), 23 id(s) used, unknown [27,28,29], declared [0,1,2,3,4,5,6,7,8,9,10,11,12,13,14,15,16,17,18,19,20,21,23,24,25,26,30,31,32,33,34,35,36,37,38,39,41]  candidates: a_test_01_bjoern.xml, south_america_01.xml, terra_01_old.xml
colony01_3rdparty04_01: 262,144 B ids (65,536 blocks), 26 id(s) used, unknown [27,28,29], declared [0,1,2,3,4,5,6,7,8,9,10,11,12,13,14,15,16,17,18,19,20,21,23,24,25,26,30,31,32,33,34,35,36,37,38,39,41]  candidates: south_america_01.xml, terra_01_old.xml
colony01_3rdparty05_01: 65,536 B ids (16,384 blocks), 24 id(s) used, unknown [28,29], declared [0,1,2,3,4,5,6,7,8,9,10,11,12,13,14,15,16,17,18,19,20,21,23,24,25,26,30,31,32,33,34,35,36,37,38,39,41]  candidates: south_america_01.xml, terra_01_old.xml
colony01_c_01: 2,359,296 B ids (589,824 blocks), 28 id(s) used, unknown [28,29], declared [0,1,2,3,4,5,6,7,8,9,10,11,12,13,14,15,16,17,18,19,20,21,23,24,25,26,30,31,32,33,34,35,36,37,38,39,41]  candidates: south_america_01.xml, terra_01_old.xml
colony01_d_01: 65,536 B ids (16,384 blocks), 22 id(s) used, unknown [27,28,29], declared [0,1,2,3,4,5,6,7,8,9,10,11,12,13,14,15,16,17,18,19,20,21,23,24,25,26,30,31,32,33,34,35,36,37,38,39,41]  candidates: south_america_01.xml, terra_01_old.xml
colony01_d_02: 65,536 B ids (16,384 blocks), 22 id(s) used, unknown [27,28,29], declared [0,1,2,3,4,5,6,7,8,9,10,11,12,13,14,15,16,17,18,19,20,21,23,24,25,26,30,31,32,33,34,35,36,37,38,39,41]  candidates: a_test_01_bjoern.xml, south_america_01.xml, terra_01_old.xml
colony01_d_03: 65,536 B ids (16,384 blocks), 20 id(s) used, unknown [27,28,29], declared [0,1,2,3,4,5,6,7,8,9,10,11,12,13,14,15,16,17,18,19,20,21,23,24,25,26,30,31,32,33,34,35,36,37,38,39,41]  candidates: south_america_01.xml, terra_01_old.xml
```

###### B9 — mesh pages match HasMeshArray: FAIL on 255/301 islands

In **255/255** failures the derived `rd3d` page count is strictly smaller than the index count (`index` is a strict superset); no failure has `rd3d > index`, and none has equal counts. One island, `benchmark_island`, derives 0 pages. Derived counts range 0–749, index counts 26–775, per-island `diff` 1–144.

The 46 islands that pass this step:

```
campaign_colony01_prologue, campaign_moderate_pyrphorians01, colony01_3rdparty05_01, colony01_d_07, colony01_dggj_02, colony01_dggj_03, colony02_s_05, colony03_a01_08, colony03_d_01, colony03_d_02, colony03_d_03, colony03_d_04, colony03_d_05, colony03_d_06, colony03_d_07, colony03_d_08, colony03_d_09, colony03_d_10, colony03_d_11, colony03_d_12, colony03_d_13, colony03_d_14, colony03_d_15, colony03_d_16, colony03_d_17, colony03_d_18, moderate_3rdparty02_01, moderate_3rdparty03_01, moderate_3rdparty06_01, moderate_3rdparty08_01, moderate_d_01, moderate_d_02, moderate_d_04, moderate_dst_08, moderate_dst_09, moderate_dst_10, moderate_s_01, moderate_s_04, moderate_s_05, moderate_s_07, moderate_s_09, moderate_s_11, moderate_s_12, scenario02_blocker_01, scenario03_d_07, trader_island_02
```

First 15 failing islands, verbatim detail:

```
benchmark_island: rd3d 0 page(s), index 144 page(s), diff 144 (+0:0x0,+0:0x1,+0:0x2,+0:0x3)
campaign_colony01_atoll_01: rd3d 188 page(s), index 199 page(s), diff 11 (+0:10x10,+0:10x11,+0:11x10,+0:11x11)
campaign_colony01_burnt_island_01: rd3d 33 page(s), index 55 page(s), diff 22 (+0:0x0,+0:0x1,+0:0x2,+0:0x3)
campaign_colony01_la_isla_01: rd3d 121 page(s), index 144 page(s), diff 23 (+0:0x0,+0:0x1,+0:0x2,+0:0x7)
campaign_colony01_prologue_deco: rd3d 132 page(s), index 199 page(s), diff 67 (+0:0x0,+0:0x1,+0:0x10,+0:0x11)
campaign_colony01_prosperity_01: rd3d 126 page(s), index 144 page(s), diff 18 (+0:0x0,+0:0x1,+0:0x7,+0:0x8)
campaign_moderate_enemy01_01: rd3d 127 page(s), index 144 page(s), diff 17 (+0:0x0,+0:0x6,+0:0x7,+0:0x8)
campaign_moderate_player01_01: rd3d 137 page(s), index 144 page(s), diff 7 (+0:0x7,+0:0x8,+0:0x9,+0:1x8)
colony01_3rdparty04_01: rd3d 61 page(s), index 90 page(s), diff 29 (+0:0x0,+0:0x1,+0:0x2,+0:0x3)
colony01_c_01: rd3d 746 page(s), index 775 page(s), diff 29 (+0:0x0,+0:0x1,+0:0x9,+0:14x0)
colony01_d_01: rd3d 19 page(s), index 26 page(s), diff 7 (+0:0x0,+0:0x2,+0:0x3,+0:1x3)
colony01_d_02: rd3d 16 page(s), index 26 page(s), diff 10 (+0:0x0,+0:0x1,+0:0x2,+0:0x3)
colony01_d_03: rd3d 19 page(s), index 26 page(s), diff 7 (+0:0x0,+0:0x1,+0:0x2,+0:0x3)
colony01_d_04: rd3d 21 page(s), index 26 page(s), diff 5 (+0:0x0,+0:0x3,+0:2x0,+0:3x0)
colony01_d_05: rd3d 18 page(s), index 26 page(s), diff 8 (+0:0x0,+0:0x1,+0:0x2,+0:0x3)
```

###### B11 — prop files and instances resolve: FAIL on 16/301 islands

Two distinct causes: **14** islands declare no prop files at all (the step requires `propFiles.Count > 0`), and **2** islands name prop files that are not in the index.

The 14 empty-prop-grid islands all print the *same* detail text, so it is quoted once:

```
0 prop file(s), 0 missing [], 0 instance(s), 0 out of range
```

Islands with that detail:

```
colony01_dggj_03, colony01_dggj_05, colony01_dggj_07, colony03_d_02, colony03_d_04, colony03_d_06, colony03_d_07, colony03_d_09, colony03_d_10, colony03_d_11, colony03_d_12, colony03_d_14, colony03_d_15, scenario02_blocker_01
```

The 2 islands with missing prop files, verbatim detail:

```
colony01_m_06: 87 prop file(s), 3 missing [data/graphics/props/terrain_props/rocks/rocks_coast/rock_coast_01.prp, data/graphics/props/terrain_props/rocks/rocks_coast/rock_coast_02.prp, data/graphics/props/terrain_props/rocks/rocks_coast/rock_coast_03.prp], 17,767 instance(s), 0 out of range
colony01_m_06_river_01: 90 prop file(s), 3 missing [data/graphics/props/terrain_props/rocks/rocks_coast/rock_coast_01.prp, data/graphics/props/terrain_props/rocks/rocks_coast/rock_coast_02.prp, data/graphics/props/terrain_props/rocks/rocks_coast/rock_coast_03.prp], 17,915 instance(s), 0 out of range
```

---

##### How the shipped data explains B6, B9 and B11

- **B6**: the island document names its set in `rd3d Terrain/MaterialSetFileName` (`moderate_c_01 -> terra_01_st.xml`, `colony01_c_01 -> south_america_01.xml`); 98 of the 301 islands carry no such field and fall back to the profile default `terra_01.xml` (`src/IslandEditor.Sequence/SequenceVerification.cs:90`). The map stores 5-bit refs, so refs above the set size (e.g. 30/31 in a 29-material set) are empty slots, not unknown ids.
- **B9**: all 255 failures were strict subsets - shipped pages include empty slots. The rule is `expected subset of actual`.
- **B11**: the 14 empty grids are valid islands; the 2 islands with `rock_coast_0{1,2,3}.prp` resolve to the shipped `.brp` twins.

Current reader state for the same population: `SequenceCore --island-audit` reports 300 PASS and one
FINDING (the benchmark fixture, which omits `Terrain/MinMeshLevel` and
`Terrain/Levels/None/HasMeshArray`) — `docs/anno1800/audit/ALL-ISLAND-TESTS.md`.

### 16.2 Island corpus (`ISLANDS-CORPUS.md`)

- islands: 301
- decoded: 301
- failed: 0

##### Pages

- *set · declared · in index*
- height · 52,547 · 52,547
- mesh · 21,611 · 26,339
- tint · 69,658 · 69,658

Props: 653 distinct, 2,181,668 instances.

##### Grid sizes

- *grid · islands*
- 2048 · 28
- 4096 · 105
- 6144 · 41
- 8192 · 13
- 10240 · 82
- 12288 · 29
- 24576 · 3

##### Ambients (8)

- *name · islands*
- `south_america_caribic_01` · 123
- `Moderate_01` · 88
- `Colony_02` · 35
- `DLC03_01` · 32
- `Moderate_01_warm` · 16
- `Colony_02_scenario02` · 5
- `Colony_02_new_sb_horizon_bright` · 1
- `DLC03_02` · 1

##### Material sets (8)

- *name · islands*
- `south_america_01.xml` · 126
- `terra_01.xml` · 98
- `arctic_01.xml` · 33
- `colony02_01.xml` · 26
- `colony_02_dlc10_scenario02.xml` · 14
- `terra_01_campaign_uncle.xml` · 2
- `colony02_01_storyisland_03.xml` · 1
- `terra_01_st.xml` · 1

##### Vegetation sets (6)

- *name · islands*
- `Colony` · 110
- `Moderate` · 64
- `Colony02` · 32
- `Arctic` · 27
- `None` · 4
- `DLC10_Scenario02` · 3

##### Gamedata managers (44)

- *name · islands*
- `AIConstructionManager` · 301
- `AIUnitManager` · 301
- `ActiveTradeManager` · 301
- `AnimalManager` · 301
- `AreaIDs` · 301
- `AreaLinks` · 301
- `AreaManager` · 301
- `AreaManagerData` · 301
- `BlueprintManager` · 301
- `CSlotManager` · 301
- `CameraSequenceManager` · 301
- `DiscoveryManager` · 301
- `GameObjectManager` · 301
- `IncidentManager` · 301
- `IslandManager` · 301
- `ItemSessionManager` · 301
- `LoadingPierManager` · 301
- `MessageManager` · 301
- `MilitaryManager` · 301
- `PathManager` · 301
- `RegrowManager` · 301
- `SelectionManager` · 301
- `SessionCameraManager` · 301
- `SessionCoastManager` · 301
- `SessionFreeAreaProductivityManager` · 301
- `SessionParticipantManager` · 301
- `SessionRandomManager` · 301
- `SessionSettings` · 301
- `SessionSoundManager` · 301
- `SpawnAreaPoints` · 301
- `StreetOverlayManager` · 301
- `TerrainManager` · 301
- `VisitorManager` · 301
- `WorkforceTransferManager` · 301
- `WorldManager` · 301
- `MinimapManager` · 209
- `CoopPingManager` · 191
- `SessionEconomyManager` · 180
- `IrrigationManager` · 156
- `MemorizeManager` · 140
- `SeasonManager` · 94
- `CSelectionCursorManager` · 84
- `WaterManager` · 39
- `SessionCooldownManager` · 32
##### Prop files

- *prop · islands*
- `data/graphics/props/terrain_props/vegetation/water/underwater_plant_02.prp` · 253
- `data/graphics/props/terrain_props/vegetation/water/underwater_plant_01.prp` · 199
- `data/graphics/props/terrain_props/rocks/rocks_jungle/rock_jungle_17.prp` · 115
- `data/graphics/props/terrain_props/rocks/rocks_jungle/rock_jungle_19.prp` · 115
- `data/graphics/props/terrain_props/vegetation/bushes/bush_jungle_01_large.prp` · 115
- `data/graphics/props/terrain_props/vegetation/bushes/bush_jungle_01_medium.prp` · 114
- `data/graphics/props/terrain_props/vegetation/trees/jungle/tree_jungle_palm_01_03.prp` · 114
- `data/graphics/props/terrain_props/vegetation/trees/jungle/tree_jungle_palm_01_02.prp` · 113
- `data/graphics/props/terrain_props/vegetation/water/underwater_plant_03.prp` · 113
- `data/graphics/props/terrain_props/vegetation/trees/jungle/tree_jungle_palm_01.prp` · 111
- `data/graphics/props/terrain_props/rocks/rocks_jungle/rock_jungle_20.prp` · 108
- `data/graphics/props/terrain_props/rocks/rocks_moderate/rock_moderate_17.prp` · 101
- `data/graphics/props/terrain_props/vegetation/bushes/bush_jungle_01_small.prp` · 100
- `data/graphics/props/terrain_props/rocks/rocks_moderate/rock_moderate_19.prp` · 96
- `data/graphics/props/terrain_props/vegetation/bushes/bush_jungle_03_large.prp` · 96
- `data/graphics/props/terrain_props/vegetation/trees/dead/tree_dead_ground_01.prp` · 95
- `data/graphics/props/terrain_props/rocks/rocks_pebbles/pebbles_04.prp` · 94
- `data/graphics/props/terrain_props/rocks/rocks_pebbles/pebbles_01.prp` · 92
- `data/graphics/props/terrain_props/rocks/rocks_pebbles/pebbles_03.prp` · 92
- `data/graphics/props/terrain_props/rocks/rocks_pebbles/pebbles_02.prp` · 91
- `data/graphics/props/terrain_props/vegetation/bushes/bush_jungle_03_large_mountain.prp` · 91
- `data/graphics/props/terrain_props/vegetation/trees/dead/tree_dead_stump_top_03.prp` · 91
- `data/graphics/props/terrain_props/rocks/rocks_pebbles_jungle/pebbles_jungle_03.prp` · 90
- `data/graphics/props/terrain_props/vegetation/bushes/bush_jungle_high_01.prp` · 90
- `data/graphics/props/terrain_props/rocks/rocks_pebbles_jungle/pebbles_jungle_04.prp` · 89
- `data/graphics/props/terrain_props/rocks/rocks_pebbles_jungle/pebbles_jungle_01.prp` · 88
- `data/graphics/props/terrain_props/vegetation/trees/jungle/tree_jungle_palm_special_01.prp` · 88
- `data/graphics/props/terrain_props/vegetation/trees/moderate/tree_moderate_01_var0.prp` · 88
- `data/graphics/props/terrain_props/vegetation/trees/moderate/tree_moderate_01_var1.prp` · 87
- `data/graphics/props/terrain_props/vegetation/water/underwater_plant_08.prp` · 87
- `data/graphics/props/terrain_props/rocks/rocks_jungle/rock_jungle_15.prp` · 86
- `data/graphics/props/terrain_props/vegetation/trees/dead/tree_dead_var01_02.prp` · 86
- `data/graphics/props/terrain_props/rocks/rocks_jungle/rock_jungle_14.prp` · 85
- `data/graphics/props/terrain_props/rocks/rocks_moderate/rock_moderate_16.prp` · 85
- `data/graphics/props/terrain_props/rocks/rocks_moderate/rock_moderate_20.prp` · 85
- `data/graphics/props/terrain_props/vegetation/bushes/bush_jungle_03_medium_mountain.prp` · 85
- `data/graphics/props/terrain_props/vegetation/bushes/bush_jungle_high_01_var2.prp` · 85
- `data/graphics/props/terrain_props/vegetation/trees/dead/tree_dead_jungle_palm_03.prp` · 85
- `data/graphics/props/terrain_props/vegetation/trees/moderate/tree_moderate_02_var0.prp` · 85
- `data/graphics/props/terrain_props/vegetation/trees/moderate/tree_moderate_02_var1.prp` · 85
- `data/graphics/props/terrain_props/vegetation/water/underwater_plant_04.prp` · 85
- `data/graphics/props/terrain_props/vegetation/bushes/bush_jungle_02_large.prp` · 84
- `data/graphics/props/terrain_props/rocks/rocks_jungle/rock_jungle_04.prp` · 83
- `data/graphics/props/terrain_props/rocks/rocks_pebbles_jungle/pebbles_jungle_02.prp` · 83
- `data/graphics/props/terrain_props/vegetation/bushes/bush_moderate_01_medium.prp` · 83
- `data/graphics/props/terrain_props/vegetation/bushes/bush_moderate_02_medium.prp` · 83
- `data/graphics/props/terrain_props/vegetation/trees/dead/tree_dead_var01_04.prp` · 83
- `data/graphics/props/terrain_props/vegetation/trees/dead/tree_dead_var02_03.prp` · 83
- `data/graphics/props/terrain_props/vegetation/bushes/bush_moderate_01_large.prp` · 82
- `data/graphics/props/terrain_props/vegetation/trees/dead/tree_dead_large_01.prp` · 82
- `data/graphics/props/terrain_props/vegetation/trees/dead/tree_dead_palm_stump_01.prp` · 82
- `data/graphics/props/terrain_props/vegetation/trees/dead/tree_dead_ground_02.prp` · 81
- `data/graphics/props/terrain_props/vegetation/trees/moderate/tree_moderate_03_var0.prp` · 81
- `data/graphics/props/terrain_props/vegetation/bushes/bush_jungle_03_medium.prp` · 80
- `data/graphics/props/terrain_props/vegetation/trees/dead/tree_dead_jungle_palm_02.prp` · 80
- `data/graphics/props/terrain_props/vegetation/trees/dead/tree_dead_stump_03.prp` · 80
- `data/graphics/props/terrain_props/vegetation/trees/dead/tree_dead_var01_03.prp` · 80
- `data/graphics/props/terrain_props/vegetation/trees/dead/tree_dead_var02_01.prp` · 80
- `data/graphics/props/terrain_props/rocks/rocks_jungle/rock_jungle_16.prp` · 79
- `data/graphics/props/terrain_props/vegetation/trees/dead/tree_dead_palm_stump_02.prp` · 79
- `data/graphics/props/terrain_props/vegetation/trees/dead/tree_dead_var02_02.prp` · 79
- `data/graphics/props/terrain_props/vegetation/trees/dead/tree_dead_var02_04.prp` · 79
- `data/graphics/props/terrain_props/vegetation/trees/moderate/tree_moderate_03_var2.prp` · 79
- `data/graphics/props/terrain_props/rocks/rocks_jungle/rock_jungle_23.prp` · 78
- `data/graphics/props/terrain_props/vegetation/trees/moderate/tree_fir_02_var2.prp` · 78
- `data/graphics/props/terrain_props/vegetation/trees/moderate/tree_moderate_06_var1.brp` · 78
- `data/graphics/props/terrain_props/rocks/rocks_moderate/rock_moderate_18.prp` · 77
- `data/graphics/props/terrain_props/vegetation/trees/dead/tree_dead_stump_03_grey.prp` · 77
- `data/graphics/props/terrain_props/vegetation/trees/dead/tree_dead_stump_04_grey.prp` · 77
- `data/graphics/props/terrain_props/vegetation/trees/dead/tree_dead_var01_01.prp` · 77
- `data/graphics/props/terrain_props/vegetation/bushes/bush_jungle_02_medium.prp` · 76
- `data/graphics/props/terrain_props/vegetation/trees/dead/tree_dead_stump_04.prp` · 76
- `data/graphics/props/terrain_props/vegetation/trees/moderate/tree_moderate_07_var1.prp` · 76
- `data/graphics/props/terrain_props/vegetation/trees/moderate/tree_fir_02_var0.prp` · 75
- `data/graphics/props/terrain_props/vegetation/trees/moderate/tree_fir_03_var1.prp` · 75
- `data/graphics/props/terrain_props/vegetation/trees/moderate/tree_moderate_07_var0.prp` · 75
- `data/graphics/props/terrain_props/vegetation/trees/moderate/tree_fir_02_var1.prp` · 74
- `data/graphics/props/terrain_props/vegetation/trees/moderate/tree_fir_03_var0.prp` · 74
- `data/graphics/props/terrain_props/vegetation/trees/moderate/tree_fir_03_var2.prp` · 74
- `data/graphics/props/terrain_props/vegetation/trees/moderate/tree_moderate_06_var0.prp` · 74
- `data/graphics/props/terrain_props/rocks/rocks_moderate/rock_moderate_04.prp` · 73
- `data/graphics/props/terrain_props/rocks/rocks_moderate/rock_moderate_23.prp` · 73
- `data/graphics/props/terrain_props/vegetation/trees/jungle/tree_jungle_palm_04_03.prp` · 73
- `data/graphics/props/terrain_props/vegetation/trees/moderate/tree_fir_01_var1.prp` · 73
- `data/graphics/props/terrain_props/vegetation/bushes/bush_moderate_high_02_var1.prp` · 72
- `data/graphics/props/terrain_props/vegetation/trees/jungle/tree_jungle_palm_06_02.prp` · 72
- `data/graphics/props/terrain_props/vegetation/bushes/bush_jungle_02_small.prp` · 71
- `data/graphics/props/terrain_props/vegetation/bushes/bush_moderate_02_large.prp` · 71
- `data/graphics/props/terrain_props/vegetation/trees/dead/tree_dead_jungle_palm_01.prp` · 71
- `data/graphics/props/terrain_props/vegetation/trees/jungle/tree_jungle_palm_04_01.prp` · 71
- `data/graphics/props/terrain_props/vegetation/trees/jungle/tree_jungle_palm_06_03.prp` · 71
- `data/graphics/props/terrain_props/rocks/rocks_jungle/rock_jungle_13.prp` · 70
- `data/graphics/props/terrain_props/rocks/rocks_jungle/rock_jungle_02.prp` · 69
- `data/graphics/props/terrain_props/vegetation/trees/jungle/tree_jungle_palm_05.prp` · 69
- `data/graphics/props/terrain_props/vegetation/trees/jungle/tree_jungle_palm_06.prp` · 69
- `data/graphics/props/terrain_props/vegetation/trees/moderate/tree_fir_01_var2.prp` · 69
- `data/graphics/props/terrain_props/vegetation/trees/moderate/tree_fir_01_var0.prp` · 68
- `data/graphics/props/terrain_props/rocks/rocks_jungle/rock_jungle_01.prp` · 66
- `data/graphics/props/terrain_props/vegetation/trees/jungle/tree_jungle_palm_04_02.prp` · 66
- `data/graphics/props/terrain_props/vegetation/water/underwater_plant_05.prp` · 65

### 16.3 Island linkage (`LINKAGE.md`)

- islands: 301
- decoded: 301
- failed: 0
- island-local references: 148,544
- shared references: 220,664 (3,618 distinct)
- missing references: 0 (0 distinct)

##### Shared dependencies

These do **not** ship inside the island bundle; they are global game data.

- *path · islands*
- `data/config/engine/prop_sets/prop_sets.xml` · 301
- `data/graphics/landscape/terrain/moderate/m_default_spec_0.dds` · 301
- `data/graphics/landscape/terrain/moderate/m_default_spec_1.dds` · 301
- `data/graphics/landscape/terrain/moderate/m_default_spec_2.dds` · 301
- `data/graphics/landscape/terrain/moderate/m_default_spec_3.dds` · 301
- `data/graphics/landscape/terrain/moderate/m_default_spec_4.dds` · 301
- `data/graphics/landscape/terrain/moderate/m_beach_02_height_0.dds` · 260
- `data/graphics/landscape/terrain/moderate/m_beach_02_height_1.dds` · 260
- `data/graphics/landscape/terrain/moderate/m_beach_02_height_2.dds` · 260
- `data/graphics/landscape/terrain/moderate/m_beach_02_height_3.dds` · 260
- `data/graphics/landscape/terrain/moderate/m_beach_02_height_4.dds` · 260
- `data/graphics/landscape/terrain/moderate/m_beach_02_norm_0.dds` · 260
- `data/graphics/landscape/terrain/moderate/m_beach_02_norm_1.dds` · 260
- `data/graphics/landscape/terrain/moderate/m_beach_02_norm_2.dds` · 260
- `data/graphics/landscape/terrain/moderate/m_beach_02_norm_3.dds` · 260
- `data/graphics/landscape/terrain/moderate/m_beach_02_norm_4.dds` · 260
- `data/graphics/landscape/terrain/texture_pool/a_hill_08_height_0.dds` · 260
- `data/graphics/landscape/terrain/texture_pool/a_hill_08_height_1.dds` · 260
- `data/graphics/landscape/terrain/texture_pool/a_hill_08_height_2.dds` · 260
- `data/graphics/landscape/terrain/texture_pool/a_hill_08_height_3.dds` · 260
- `data/graphics/landscape/terrain/texture_pool/a_hill_08_height_4.dds` · 260
- `data/graphics/landscape/terrain/texture_pool/a_hill_08_norm_0.dds` · 260
- `data/graphics/landscape/terrain/texture_pool/a_hill_08_norm_1.dds` · 260
- `data/graphics/landscape/terrain/texture_pool/a_hill_08_norm_2.dds` · 260
- `data/graphics/landscape/terrain/texture_pool/a_hill_08_norm_3.dds` · 260
- `data/graphics/landscape/terrain/texture_pool/a_hill_08_norm_4.dds` · 260
- `data/graphics/props/terrain_props/vegetation/water/maps/plants_underwater_moderate_01_0.dds` · 256
- `data/graphics/props/terrain_props/vegetation/water/maps/plants_underwater_moderate_01_1.dds` · 256
- `data/graphics/props/terrain_props/vegetation/water/maps/plants_underwater_moderate_01_2.dds` · 256
- `data/graphics/props/terrain_props/vegetation/water/maps/plants_underwater_moderate_01_3.dds` · 256
- `data/graphics/props/terrain_props/vegetation/water/maps/plants_underwater_moderate_01_4.dds` · 256
- `data/graphics/props/terrain_props/vegetation/water/rdm/plant_underwater_moderate_02_lod0.rdm` · 254
- `data/graphics/props/terrain_props/vegetation/water/underwater_plant_02.prp` · 253
- `data/graphics/props/terrain_props/rocks/rocks_moderate/maps/rock_moderate17_norm_0.dds` · 249
- `data/graphics/props/terrain_props/rocks/rocks_moderate/maps/rock_moderate17_norm_1.dds` · 249
- `data/graphics/props/terrain_props/rocks/rocks_moderate/maps/rock_moderate17_norm_2.dds` · 249
- `data/graphics/props/terrain_props/rocks/rocks_moderate/maps/rock_moderate17_norm_3.dds` · 249
- `data/graphics/props/terrain_props/rocks/rocks_moderate/maps/rock_moderate17_norm_4.dds` · 249
- `data/graphics/props/terrain_props/rocks/rocks_moderate/rdm/rock_moderate17_lod0.rdm` · 249
- `data/graphics/props/terrain_props/rocks/rocks_moderate/maps/rock_moderate19_norm_0.dds` · 246
- `data/graphics/props/terrain_props/rocks/rocks_moderate/maps/rock_moderate19_norm_1.dds` · 246
- `data/graphics/props/terrain_props/rocks/rocks_moderate/maps/rock_moderate19_norm_2.dds` · 246
- `data/graphics/props/terrain_props/rocks/rocks_moderate/maps/rock_moderate19_norm_3.dds` · 246
- `data/graphics/props/terrain_props/rocks/rocks_moderate/maps/rock_moderate19_norm_4.dds` · 246
- `data/graphics/props/terrain_props/rocks/rocks_moderate/rdm/rock_moderate19_lod0.rdm` · 246
- `data/graphics/props/terrain_props/rocks/rocks_moderate/maps/rock_moderate17_diff_0.dds` · 245
- `data/graphics/props/terrain_props/rocks/rocks_moderate/maps/rock_moderate17_diff_1.dds` · 245
- `data/graphics/props/terrain_props/rocks/rocks_moderate/maps/rock_moderate17_diff_2.dds` · 245
- `data/graphics/props/terrain_props/rocks/rocks_moderate/maps/rock_moderate17_diff_3.dds` · 245
- `data/graphics/props/terrain_props/rocks/rocks_moderate/maps/rock_moderate17_diff_4.dds` · 245
- `data/graphics/effects/default_model_normal_0.dds` · 241
- `data/graphics/props/terrain_props/rocks/rocks_moderate/maps/rock_moderate19_diff_0.dds` · 241
- `data/graphics/props/terrain_props/rocks/rocks_moderate/maps/rock_moderate19_diff_1.dds` · 241
- `data/graphics/props/terrain_props/rocks/rocks_moderate/maps/rock_moderate19_diff_2.dds` · 241
- `data/graphics/props/terrain_props/rocks/rocks_moderate/maps/rock_moderate19_diff_3.dds` · 241
- `data/graphics/props/terrain_props/rocks/rocks_moderate/maps/rock_moderate19_diff_4.dds` · 241
- `data/graphics/props/terrain_props/rocks/rocks_pebbles/maps/pebbles_01_norm_0.dds` · 241
- `data/graphics/props/terrain_props/rocks/rocks_pebbles/maps/pebbles_01_norm_1.dds` · 241
- `data/graphics/props/terrain_props/rocks/rocks_pebbles/maps/pebbles_01_norm_2.dds` · 241
- `data/graphics/props/terrain_props/rocks/rocks_pebbles/maps/pebbles_01_norm_3.dds` · 241
- `data/graphics/props/terrain_props/rocks/rocks_pebbles/maps/pebbles_01_norm_4.dds` · 241
- `data/graphics/props/terrain_props/rocks/rocks_pebbles/rdm/pebbles_03_lod0.rdm` · 235
- `data/graphics/props/terrain_props/rocks/rocks_pebbles/rdm/pebbles_04_lod0.rdm` · 235
- `data/graphics/props/terrain_props/rocks/rocks_pebbles/maps/pebbles_01_diff_0.dds` · 232
- `data/graphics/props/terrain_props/rocks/rocks_pebbles/maps/pebbles_01_diff_1.dds` · 232
- `data/graphics/props/terrain_props/rocks/rocks_pebbles/maps/pebbles_01_diff_2.dds` · 232
- `data/graphics/props/terrain_props/rocks/rocks_pebbles/maps/pebbles_01_diff_3.dds` · 232
- `data/graphics/props/terrain_props/rocks/rocks_pebbles/maps/pebbles_01_diff_4.dds` · 232
- `data/graphics/props/terrain_props/rocks/rocks_pebbles/rdm/pebbles_01_lod0.rdm` · 232
- `data/graphics/landscape/terrain/moderate/m_beach_02_spec_0.dds` · 227
- `data/graphics/landscape/terrain/moderate/m_beach_02_spec_1.dds` · 227
- `data/graphics/landscape/terrain/moderate/m_beach_02_spec_2.dds` · 227
- `data/graphics/landscape/terrain/moderate/m_beach_02_spec_3.dds` · 227
- `data/graphics/landscape/terrain/moderate/m_beach_02_spec_4.dds` · 227
- `data/graphics/landscape/terrain/texture_pool/m_roots_01_height_0.dds` · 227
- `data/graphics/landscape/terrain/texture_pool/m_roots_01_height_1.dds` · 227
- `data/graphics/landscape/terrain/texture_pool/m_roots_01_height_2.dds` · 227
- `data/graphics/landscape/terrain/texture_pool/m_roots_01_height_3.dds` · 227
- `data/graphics/landscape/terrain/texture_pool/m_roots_01_height_4.dds` · 227
- `data/graphics/landscape/terrain/texture_pool/m_roots_01_norm_0.dds` · 227
- `data/graphics/landscape/terrain/texture_pool/m_roots_01_norm_1.dds` · 227
- `data/graphics/landscape/terrain/texture_pool/m_roots_01_norm_2.dds` · 227
- `data/graphics/landscape/terrain/texture_pool/m_roots_01_norm_3.dds` · 227
- `data/graphics/landscape/terrain/texture_pool/m_roots_01_norm_4.dds` · 227
- `data/graphics/landscape/terrain/texture_pool/m_roots_01_spec_0.dds` · 227
- `data/graphics/landscape/terrain/texture_pool/m_roots_01_spec_1.dds` · 227
- `data/graphics/landscape/terrain/texture_pool/m_roots_01_spec_2.dds` · 227
- `data/graphics/landscape/terrain/texture_pool/m_roots_01_spec_3.dds` · 227
- `data/graphics/landscape/terrain/texture_pool/m_roots_01_spec_4.dds` · 227
- `data/graphics/landscape/terrain/texture_pool/s_beach_09_height_0.dds` · 227
- `data/graphics/landscape/terrain/texture_pool/s_beach_09_height_1.dds` · 227
- `data/graphics/landscape/terrain/texture_pool/s_beach_09_height_2.dds` · 227
- `data/graphics/landscape/terrain/texture_pool/s_beach_09_height_3.dds` · 227
- `data/graphics/landscape/terrain/texture_pool/s_beach_09_height_4.dds` · 227
- `data/graphics/landscape/terrain/texture_pool/s_beach_09_norm_0.dds` · 227
- `data/graphics/landscape/terrain/texture_pool/s_beach_09_norm_1.dds` · 227
- `data/graphics/landscape/terrain/texture_pool/s_beach_09_norm_2.dds` · 227
- `data/graphics/landscape/terrain/texture_pool/s_beach_09_norm_3.dds` · 227
- `data/graphics/landscape/terrain/texture_pool/s_beach_09_norm_4.dds` · 227
- `data/graphics/props/terrain_props/rocks/rocks_pebbles/rdm/pebbles_02_lod0.rdm` · 227
- `data/graphics/props/terrain_props/rocks/rocks_moderate/maps/rock_moderate20_norm_0.dds` · 208
- `data/graphics/props/terrain_props/rocks/rocks_moderate/maps/rock_moderate20_norm_1.dds` · 208
- `data/graphics/props/terrain_props/rocks/rocks_moderate/maps/rock_moderate20_norm_2.dds` · 208
- `data/graphics/props/terrain_props/rocks/rocks_moderate/maps/rock_moderate20_norm_3.dds` · 208
- `data/graphics/props/terrain_props/rocks/rocks_moderate/maps/rock_moderate20_norm_4.dds` · 208
- `data/graphics/props/terrain_props/rocks/rocks_moderate/rdm/rock_moderate20_lod0.rdm` · 208
- `data/graphics/props/terrain_props/rocks/rocks_moderate/maps/rock_moderate20_diff_0.dds` · 206
- `data/graphics/props/terrain_props/rocks/rocks_moderate/maps/rock_moderate20_diff_1.dds` · 206
- `data/graphics/props/terrain_props/rocks/rocks_moderate/maps/rock_moderate20_diff_2.dds` · 206
- `data/graphics/props/terrain_props/rocks/rocks_moderate/maps/rock_moderate20_diff_3.dds` · 206
- `data/graphics/props/terrain_props/rocks/rocks_moderate/maps/rock_moderate20_diff_4.dds` · 206
- `data/graphics/props/terrain_props/vegetation/water/rdm/plant_underwater_moderate_01_lod0.rdm` · 199
- `data/graphics/props/terrain_props/vegetation/water/underwater_plant_01.prp` · 199
- `data/graphics/props/terrain_props/rocks/rocks_moderate/maps/rock_moderate16_norm_0.dds` · 182
- `data/graphics/props/terrain_props/rocks/rocks_moderate/maps/rock_moderate16_norm_1.dds` · 182
- `data/graphics/props/terrain_props/rocks/rocks_moderate/maps/rock_moderate16_norm_2.dds` · 182
- `data/graphics/props/terrain_props/rocks/rocks_moderate/maps/rock_moderate16_norm_3.dds` · 182
- `data/graphics/props/terrain_props/rocks/rocks_moderate/maps/rock_moderate16_norm_4.dds` · 182
- `data/graphics/props/terrain_props/rocks/rocks_moderate/rdm/rock_moderate16_lod0.rdm` · 182
- `data/graphics/props/terrain_props/vegetation/bushes/maps/bushes_jungle_02_norm_0.dds` · 181
- `data/graphics/props/terrain_props/vegetation/bushes/maps/bushes_jungle_02_norm_1.dds` · 181
- `data/graphics/props/terrain_props/vegetation/bushes/maps/bushes_jungle_02_norm_2.dds` · 181
- `data/graphics/props/terrain_props/vegetation/bushes/maps/bushes_jungle_02_norm_3.dds` · 181
- `data/graphics/props/terrain_props/vegetation/bushes/maps/bushes_jungle_02_norm_4.dds` · 181
- `data/graphics/props/terrain_props/rocks/rocks_moderate/maps/rock_moderate16_diff_0.dds` · 177
- `data/graphics/props/terrain_props/rocks/rocks_moderate/maps/rock_moderate16_diff_1.dds` · 177
- `data/graphics/props/terrain_props/rocks/rocks_moderate/maps/rock_moderate16_diff_2.dds` · 177
- `data/graphics/props/terrain_props/rocks/rocks_moderate/maps/rock_moderate16_diff_3.dds` · 177
- `data/graphics/props/terrain_props/rocks/rocks_moderate/maps/rock_moderate16_diff_4.dds` · 177
- `data/graphics/props/terrain_props/rocks/rocks_moderate/maps/rock_moderate04_norm_0.dds` · 170
- `data/graphics/props/terrain_props/rocks/rocks_moderate/maps/rock_moderate04_norm_1.dds` · 170
- `data/graphics/props/terrain_props/rocks/rocks_moderate/maps/rock_moderate04_norm_2.dds` · 170
- `data/graphics/props/terrain_props/rocks/rocks_moderate/maps/rock_moderate04_norm_3.dds` · 170
- `data/graphics/props/terrain_props/rocks/rocks_moderate/maps/rock_moderate04_norm_4.dds` · 170
- `data/graphics/props/terrain_props/rocks/rocks_moderate/rdm/rock_moderate04_lod0.rdm` · 170
- `data/graphics/props/terrain_props/rocks/rocks_moderate/maps/rock_moderate04_diff_0.dds` · 165
- `data/graphics/props/terrain_props/rocks/rocks_moderate/maps/rock_moderate04_diff_1.dds` · 165
- `data/graphics/props/terrain_props/rocks/rocks_moderate/maps/rock_moderate04_diff_2.dds` · 165
- `data/graphics/props/terrain_props/rocks/rocks_moderate/maps/rock_moderate04_diff_3.dds` · 165
- `data/graphics/props/terrain_props/rocks/rocks_moderate/maps/rock_moderate04_diff_4.dds` · 165
- `data/graphics/props/terrain_props/rocks/rocks_moderate/maps/rock_moderate23_norm_0.dds` · 162
- `data/graphics/props/terrain_props/rocks/rocks_moderate/maps/rock_moderate23_norm_1.dds` · 162
- `data/graphics/props/terrain_props/rocks/rocks_moderate/maps/rock_moderate23_norm_2.dds` · 162
- `data/graphics/props/terrain_props/rocks/rocks_moderate/maps/rock_moderate23_norm_3.dds` · 162
- `data/graphics/props/terrain_props/rocks/rocks_moderate/maps/rock_moderate23_norm_4.dds` · 162
- `data/graphics/props/terrain_props/rocks/rocks_moderate/rdm/rock_moderate23_lod0.rdm` · 162
- `data/graphics/props/terrain_props/rocks/rocks_moderate/maps/rock_moderate14_norm_0.dds` · 161
- `data/graphics/props/terrain_props/rocks/rocks_moderate/maps/rock_moderate14_norm_1.dds` · 161
- `data/graphics/props/terrain_props/rocks/rocks_moderate/maps/rock_moderate14_norm_2.dds` · 161
- `data/graphics/props/terrain_props/rocks/rocks_moderate/maps/rock_moderate14_norm_3.dds` · 161
- `data/graphics/props/terrain_props/rocks/rocks_moderate/maps/rock_moderate14_norm_4.dds` · 161
- `data/graphics/props/terrain_props/rocks/rocks_moderate/maps/rock_moderate23_diff_0.dds` · 161
- `data/graphics/props/terrain_props/rocks/rocks_moderate/maps/rock_moderate23_diff_1.dds` · 161
- `data/graphics/props/terrain_props/rocks/rocks_moderate/maps/rock_moderate23_diff_2.dds` · 161
- `data/graphics/props/terrain_props/rocks/rocks_moderate/maps/rock_moderate23_diff_3.dds` · 161
- `data/graphics/props/terrain_props/rocks/rocks_moderate/maps/rock_moderate23_diff_4.dds` · 161
- `data/graphics/props/terrain_props/rocks/rocks_moderate/rdm/rock_moderate14_lod0.rdm` · 161
- `data/graphics/props/terrain_props/rocks/rocks_moderate/maps/rock_moderate14_diff_0.dds` · 156
- `data/graphics/props/terrain_props/rocks/rocks_moderate/maps/rock_moderate14_diff_1.dds` · 156
- `data/graphics/props/terrain_props/rocks/rocks_moderate/maps/rock_moderate14_diff_2.dds` · 156
- `data/graphics/props/terrain_props/rocks/rocks_moderate/maps/rock_moderate14_diff_3.dds` · 156
- `data/graphics/props/terrain_props/rocks/rocks_moderate/maps/rock_moderate14_diff_4.dds` · 156
- `data/graphics/props/terrain_props/rocks/rocks_moderate/maps/rock_moderate15_norm_0.dds` · 152
- `data/graphics/props/terrain_props/rocks/rocks_moderate/maps/rock_moderate15_norm_1.dds` · 152
- `data/graphics/props/terrain_props/rocks/rocks_moderate/maps/rock_moderate15_norm_2.dds` · 152
- `data/graphics/props/terrain_props/rocks/rocks_moderate/maps/rock_moderate15_norm_3.dds` · 152
- `data/graphics/props/terrain_props/rocks/rocks_moderate/maps/rock_moderate15_norm_4.dds` · 152
- `data/graphics/props/terrain_props/rocks/rocks_moderate/rdm/rock_moderate15_lod0.rdm` · 152
- `data/graphics/props/terrain_props/vegetation/bushes/maps/bushes_moderate_01_diff_0.dds` · 150
- `data/graphics/props/terrain_props/vegetation/bushes/maps/bushes_moderate_01_diff_1.dds` · 150
- `data/graphics/props/terrain_props/vegetation/bushes/maps/bushes_moderate_01_diff_2.dds` · 150
- `data/graphics/props/terrain_props/vegetation/bushes/maps/bushes_moderate_01_diff_3.dds` · 150
- `data/graphics/props/terrain_props/vegetation/bushes/maps/bushes_moderate_01_diff_4.dds` · 150
- `data/graphics/props/terrain_props/rocks/rocks_moderate/maps/rock_moderate15_diff_0.dds` · 149
- `data/graphics/props/terrain_props/rocks/rocks_moderate/maps/rock_moderate15_diff_1.dds` · 149
- `data/graphics/props/terrain_props/rocks/rocks_moderate/maps/rock_moderate15_diff_2.dds` · 149
- `data/graphics/props/terrain_props/rocks/rocks_moderate/maps/rock_moderate15_diff_3.dds` · 149
- `data/graphics/props/terrain_props/rocks/rocks_moderate/maps/rock_moderate15_diff_4.dds` · 149
- `data/graphics/props/terrain_props/vegetation/trees/dead/rdm/tree_dead_ground_01_lod0.rdm` · 144
- `data/graphics/props/terrain_props/rocks/rocks_moderate/maps/rock_moderate18_norm_0.dds` · 143
- `data/graphics/props/terrain_props/rocks/rocks_moderate/maps/rock_moderate18_norm_1.dds` · 143
- `data/graphics/props/terrain_props/rocks/rocks_moderate/maps/rock_moderate18_norm_2.dds` · 143
- `data/graphics/props/terrain_props/rocks/rocks_moderate/maps/rock_moderate18_norm_3.dds` · 143
- `data/graphics/props/terrain_props/rocks/rocks_moderate/maps/rock_moderate18_norm_4.dds` · 143
- `data/graphics/props/terrain_props/rocks/rocks_moderate/rdm/rock_moderate18_lod0.rdm` · 143
- `data/graphics/props/terrain_props/rocks/rocks_moderate/maps/rock_moderate18_diff_0.dds` · 139
- `data/graphics/props/terrain_props/rocks/rocks_moderate/maps/rock_moderate18_diff_1.dds` · 139
- `data/graphics/props/terrain_props/rocks/rocks_moderate/maps/rock_moderate18_diff_2.dds` · 139
- `data/graphics/props/terrain_props/rocks/rocks_moderate/maps/rock_moderate18_diff_3.dds` · 139
- `data/graphics/props/terrain_props/rocks/rocks_moderate/maps/rock_moderate18_diff_4.dds` · 139
- `data/graphics/props/terrain_props/vegetation/trees/dead/rdm/tree_dead_stump_top_03_grey_lod0.rdm` · 137
- `data/graphics/landscape/terrain/moderate/m_beach_03_height_0.dds` · 134
- `data/graphics/landscape/terrain/moderate/m_beach_03_height_1.dds` · 134
- `data/graphics/landscape/terrain/moderate/m_beach_03_height_2.dds` · 134
- `data/graphics/landscape/terrain/moderate/m_beach_03_height_3.dds` · 134
- `data/graphics/landscape/terrain/moderate/m_beach_03_height_4.dds` · 134
- `data/graphics/landscape/terrain/moderate/m_beach_03_norm_0.dds` · 134
- `data/graphics/landscape/terrain/moderate/m_beach_03_norm_1.dds` · 134
- `data/graphics/landscape/terrain/moderate/m_beach_03_norm_2.dds` · 134
- `data/graphics/landscape/terrain/moderate/m_beach_03_norm_3.dds` · 134

### 16.4 Manager census (`MANAGERS-ALL.md`; the `MANAGERS-ALL.csv` cited in §2.1)

- islands: 301
- decoded: 301
- failed: 0
- managers: 44

##### Managers

- *manager · islands · with children · max nodes · total nodes · child tags*
- `WorldManager` · 301 · 301 · 30,714 · 85,936 · `EnvironmentGrid`(301), `RiverGrid`(301), `StreetMap`(301), `Water`(301), `AirBlockerGrid`(27)
- `SessionSoundManager` · 301 · 301 · 29,387 · 917,657 · `AmbientMoodSoundHandler`(301), `EnvironmentHandler`(301)
- `AreaIDs` · 301 · 84 · 2,307 · 22,853 · `block`(22552)
- `CameraSequenceManager` · 301 · 50 · 520 · 3,402 · `Sequence`(54)
- `AnimalManager` · 301 · 301 · 125 · 5,411 · `HerdAreas`(301), `HerdGrid`(301)
- `SpawnAreaPoints` · 301 · 301 · 52 · 15,169 · `None`(4956)
- `SessionCameraManager` · 301 · 301 · 32 · 9,632 · `EditorSavedCameraStates`(301)
- `IrrigationManager` · 156 · 155 · 18 · 753 · `m_StaticTileGrid`(155)
- `ItemSessionManager` · 301 · 301 · 12 · 2,432 · `AreaBuffs`(301), `ItemMap`(301), `ProductItem`(301), `SessionBuffs`(301), `SetBuffs`(301), `AdditionalAreaEffects`(155), `AdditionalSessionEffects`(155), `TrackedPaths`(155), `DynamicRangeSources`(150), `SpecialItemRewardsEarned`(1)
- `SelectionManager` · 301 · 301 · 6 · 1,145 · `SelectionGroupController`(300), `StoredSelections`(1)
- `SeasonManager` · 94 · 32 · 5 · 222 · `CurrentSeason`(32), `NextSeason`(32), `OverwriteSeasons`(32), `UsedSeasons`(32)
- `AreaManagerData` · 301 · 301 · 4 · 781 · `None`(480)
- `GameObjectManager` · 301 · 301 · 4 · 710 · `GameObjectLabelMap`(301), `DynamicObjectGroupCollection`(54)
- `SessionCooldownManager` · 32 · 32 · 3 · 96 · `MonumentEventArea`(32), `MonumentEventCooldown`(32)
- `AIConstructionManager` · 301 · 301 · 2 · 602 · `PlannedSettlements`(301)
- `CSlotManager` · 301 · 301 · 2 · 602 · `SnapPartner`(301)
- `RegrowManager` · 301 · 301 · 2 · 602 · `TreeMap`(301)
- `TerrainManager` · 301 · 301 · 2 · 602 · `HeightMap`(301)
- `WorkforceTransferManager` · 301 · 301 · 2 · 602 · `ParticipantData`(301)
- `AIUnitManager` · 301 · 0 · 1 · 301
- `ActiveTradeManager` · 301 · 0 · 1 · 301
- `AreaLinks` · 301 · 0 · 1 · 301
- `AreaManager` · 301 · 0 · 1 · 301
- `BlueprintManager` · 301 · 0 · 1 · 301
- `CSelectionCursorManager` · 84 · 0 · 1 · 84
- `CoopPingManager` · 191 · 0 · 1 · 191
- `DiscoveryManager` · 301 · 0 · 1 · 301
- `IncidentManager` · 301 · 0 · 1 · 301
- `IslandManager` · 301 · 0 · 1 · 301
- `LoadingPierManager` · 301 · 0 · 1 · 301
- `MemorizeManager` · 140 · 0 · 1 · 140
- `MessageManager` · 301 · 0 · 1 · 301
- `MilitaryManager` · 301 · 0 · 1 · 301
- `MinimapManager` · 209 · 0 · 1 · 209
- `PathManager` · 301 · 0 · 1 · 301
- `SessionCoastManager` · 301 · 0 · 1 · 301
- `SessionEconomyManager` · 180 · 0 · 1 · 180
- `SessionFreeAreaProductivityManager` · 301 · 0 · 1 · 301
- `SessionParticipantManager` · 301 · 0 · 1 · 301
- `SessionRandomManager` · 301 · 0 · 1 · 301
- `SessionSettings` · 301 · 0 · 1 · 301
- `StreetOverlayManager` · 301 · 0 · 1 · 301
- `VisitorManager` · 301 · 0 · 1 · 301
- `WaterManager` · 39 · 0 · 1 · 39

### 16.5 Document name catalog (`NAMES.md`)

Every tag and attribute name the shipped FileDB documents declare, read from each
document's own dictionary. Grouped by document family.

##### Families

- *family · documents · tags · attributes · unreadable*
- `effect .fxo` · 56,832 · 56 · 62 · 0
- `height page .ctt` · 52,547 · 4 · 5 · 0
- `island gamedata.data` · 301 · 110 · 68 · 0
- `island rd3d.data` · 301 · 20 · 42 · 0
- `island/session info` · 394 · 16 · 26 · 0
- `mesh page .tmc` · 26,339 · 3 · 10 · 0
- `prop .brp` · 3,424 · 6 · 24 · 0
- `session gamedata.data` · 93 · 102 · 68 · 0

##### Tag names (215 distinct)

- *tag · families*
- `AIConstructionManager` · island gamedata.data, session gamedata.data
- `AIUnitManager` · island gamedata.data, session gamedata.data
- `Action` · island gamedata.data, session gamedata.data
- `ActiveMap` · island rd3d.data
- `ActiveMapGrid` · island/session info
- `ActiveTradeManager` · island gamedata.data, session gamedata.data
- `AdditionalAreaEffects` · island gamedata.data, session gamedata.data
- `AdditionalSessionEffects` · island gamedata.data, session gamedata.data
- `AirBlockerGrid` · island gamedata.data
- `AllKeyframes` · island gamedata.data, session gamedata.data
- `AllNormalMapLevels` · island rd3d.data
- `AmbientMoodGrid` · island gamedata.data
- `AmbientMoodSoundHandler` · island gamedata.data, session gamedata.data
- `AnimalManager` · island gamedata.data, session gamedata.data
- `AreaBuffs` · island gamedata.data, session gamedata.data
- `AreaIDs` · island gamedata.data, session gamedata.data
- `AreaLinks` · island gamedata.data, session gamedata.data
- `AreaManager` · island gamedata.data, session gamedata.data
- `AreaManagerData` · island gamedata.data, session gamedata.data
- `Asset` · island gamedata.data, session gamedata.data
- `BaseTextureData` · island rd3d.data
- `BlueprintManager` · island gamedata.data, session gamedata.data
- `CSelectionCursorManager` · island gamedata.data, session gamedata.data
- `CSlotManager` · island gamedata.data, session gamedata.data
- `Cam` · island gamedata.data, session gamedata.data
- `CameraSequenceManager` · island gamedata.data, session gamedata.data
- `CamerasAtTime` · island gamedata.data, session gamedata.data
- `CoarseHeightMap` · island rd3d.data
- `ComputeShader` · effect .fxo
- `ComputeShaderBuffers` · effect .fxo
- `ComputeShaderSRVs` · effect .fxo
- `ComputeShaderUAVs` · effect .fxo
- `Config` · island/session info
- `ConstantBuffers` · effect .fxo
- `Constants` · effect .fxo
- `ConstantsSRV` · effect .fxo
- `ConstantsUAV` · effect .fxo
- `Constraint` · session gamedata.data
- `CoopPingManager` · island gamedata.data, session gamedata.data
- `CurrentSeason` · island gamedata.data, session gamedata.data
- `DangerPoints` · island gamedata.data
- `Data` · height page .ctt, prop .brp
- `DatasetCountGrid` · island gamedata.data
- `Deltas` · height page .ctt
- `Desc` · effect .fxo
- `Difficulty` · island/session info
- `DiscoveryManager` · island gamedata.data, session gamedata.data
- `DomainShader` · effect .fxo
- `DomainShaderBuffers` · effect .fxo
- `DomainShaderSRVs` · effect .fxo
- `Downsampled` · height page .ctt
- `DynamicObjectGroupCollection` · island gamedata.data, session gamedata.data
- `DynamicRangeSources` · island gamedata.data, session gamedata.data
- `EditorSavedCameraStates` · island gamedata.data, session gamedata.data
- `EffectFile` · effect .fxo
- `Element` · island/session info
- `Elements` · effect .fxo
- `EnvironmentGRid` · island gamedata.data, session gamedata.data
- `EnvironmentGrid` · island gamedata.data, session gamedata.data
- `EnvironmentHandler` · island gamedata.data, session gamedata.data
- `FileNames` · island rd3d.data
- `Flags` · island rd3d.data
- `FogOfWarGrid` · session gamedata.data
- `GameObjectLabelMap` · island gamedata.data, session gamedata.data
- `GameObjectManager` · island gamedata.data, session gamedata.data
- `GameSessionManager` · island gamedata.data, session gamedata.data
- `GeometryShader` · effect .fxo
- `GeometryShaderBuffers` · effect .fxo
- `GeometryShaderSRVs` · effect .fxo
- `GlobalBinding` · effect .fxo
- `GlobalConstantBuffers` · effect .fxo
- `GlobalDefines` · effect .fxo
- `GlobalResourceConstants` · effect .fxo
- `GlobalsSRV` · effect .fxo
- `GlobalsUAV` · effect .fxo
- `GritMap2` · island rd3d.data
- `GroundObjects` · mesh page .tmc
- `HasMeshArray` · island rd3d.data
- `HeightMap` · height page .ctt, island gamedata.data, session gamedata.data
- `HerdAreas` · island gamedata.data
- `HerdGrid` · island gamedata.data
- `HullShader` · effect .fxo
- `HullShaderBuffers` · effect .fxo
- `HullShaderSRVs` · effect .fxo
- `IncidentManager` · island gamedata.data, session gamedata.data
- `Inputs` · effect .fxo
- `Instances` · island rd3d.data
- `IrrigationManager` · island gamedata.data, session gamedata.data
- `IslandManager` · island gamedata.data, session gamedata.data
- `ItemMap` · island gamedata.data, session gamedata.data
- `ItemSessionManager` · island gamedata.data, session gamedata.data
- `KeyframeTypeVisibility` · island gamedata.data, session gamedata.data
- `Levels` · island rd3d.data
- `LoadingPierManager` · island gamedata.data, session gamedata.data
- `LocalConstantBuffers` · effect .fxo
- `LocalDefines` · effect .fxo
- `LocalResourceConstants` · effect .fxo
- `LowPolyData` · prop .brp
- `MapSource` · island/session info
- `MapTemplate` · island/session info
- `Materials` · prop .brp
- `MaxYArray` · island rd3d.data
- `MemorizeManager` · island gamedata.data, session gamedata.data
- `Meshes` · mesh page .tmc
- `MessageManager` · island gamedata.data, session gamedata.data
- `MilitaryManager` · island gamedata.data, session gamedata.data
- `MinYArray` · island rd3d.data
- `MineSlotMapping` · island/session info
- `MinimapManager` · island gamedata.data, session gamedata.data
- `MonumentEventArea` · island gamedata.data, session gamedata.data
- `MonumentEventCooldown` · island gamedata.data, session gamedata.data
- `NextSeason` · island gamedata.data, session gamedata.data
- `Nodes` · island rd3d.data
- `ObjectGroups` · island gamedata.data, session gamedata.data
- `ObjectMetaInfo` · island/session info
- `OverwriteSeasons` · island gamedata.data, session gamedata.data
- `Owner` · island gamedata.data, session gamedata.data
- `Parameters` · effect .fxo
- `ParticipantData` · island gamedata.data, session gamedata.data
- `Passes` · effect .fxo
- `PathManager` · island gamedata.data, session gamedata.data
- `PixelShader` · effect .fxo
- `PixelShaderBuffers` · effect .fxo
- `PixelShaderSRVs` · effect .fxo
- `PlannedSettlements` · island gamedata.data, session gamedata.data
- `PreviewAudio` · island gamedata.data, session gamedata.data
- `ProbeGrid` · prop .brp
- `ProductItem` · island gamedata.data, session gamedata.data
- `Projection` · island gamedata.data, session gamedata.data
- `Prop` · prop .brp
- `PropGrid` · island rd3d.data
- `RandomIslandConfig` · island/session info
- `RandomlyPlacedThirdParties` · island/session info
- `RegrowManager` · island gamedata.data, session gamedata.data
- `RenderStateBlocks` · effect .fxo
- `RenderTargets0` · effect .fxo
- `RenderTargets1` · effect .fxo
- `RenderTargets2` · effect .fxo
- `RenderTargets3` · effect .fxo
- `RenderTargets4` · effect .fxo
- `RenderTargets5` · effect .fxo
- `RenderTargets6` · effect .fxo
- `RenderTargets7` · effect .fxo
- `RiverGrid` · island gamedata.data, session gamedata.data
- `RootSignature` · effect .fxo
- `SamplerStateBlocks` · effect .fxo
- `SeasonManager` · island gamedata.data, session gamedata.data
- `SelectionGroupController` · island gamedata.data, session gamedata.data
- `SelectionManager` · island gamedata.data, session gamedata.data
- `Sequence` · island gamedata.data, session gamedata.data
- `SequenceAction` · island gamedata.data, session gamedata.data
- `SequenceConstraint` · session gamedata.data
- `SessionBuffs` · island gamedata.data, session gamedata.data
- `SessionCameraManager` · island gamedata.data, session gamedata.data
- `SessionCoastManager` · island gamedata.data, session gamedata.data
- `SessionCooldownManager` · island gamedata.data, session gamedata.data
- `SessionEconomyManager` · island gamedata.data, session gamedata.data
- `SessionFreeAreaProductivityManager` · island gamedata.data, session gamedata.data
- `SessionParticipantManager` · island gamedata.data, session gamedata.data
- `SessionRandomManager` · island gamedata.data, session gamedata.data
- `SessionSettings` · island gamedata.data, session gamedata.data
- `SessionSoundManager` · island gamedata.data, session gamedata.data
- `SetBuffs` · island gamedata.data, session gamedata.data
- `ShaderStages` · effect .fxo
- `Shaders` · effect .fxo
- `SlotObjects` · island/session info
- `SlushMap` · island rd3d.data
- `SnapPartner` · island gamedata.data
- `SpawnAreaPoints` · island gamedata.data, session gamedata.data
- `SpecialItemRewardsEarned` · island gamedata.data
- `StateBlocks` · effect .fxo
- `States` · effect .fxo
- `StoredSelections` · island gamedata.data, session gamedata.data
- `StreetID` · island gamedata.data, session gamedata.data
- `StreetMap` · island gamedata.data, session gamedata.data
- `StreetOverlayManager` · island gamedata.data, session gamedata.data
- `Techniques` · effect .fxo
- `TemplateConstantBuffers` · effect .fxo
- `TemplateElement` · island/session info
- `Terrain` · island rd3d.data
- `TerrainManager` · island gamedata.data, session gamedata.data
- `TextureSets` · prop .brp
- `TintMapLevels` · island rd3d.data
- `TintsMap` · island rd3d.data
- `TrackedPaths` · island gamedata.data, session gamedata.data
- `TreeMap` · island gamedata.data
- `Type` · island/session info
- `UsedSeasons` · island gamedata.data, session gamedata.data
- `V2_VarMapData` · island gamedata.data, session gamedata.data
- `VarMapData` · island gamedata.data, session gamedata.data
- `Version` · island/session info
- `VersionList` · island/session info
- `VertexLayout` · effect .fxo
- `VertexShader` · effect .fxo
- `VertexShaderBuffers` · effect .fxo
- `VertexShaderSRVs` · effect .fxo
- `View` · island gamedata.data, session gamedata.data
- `VisitorManager` · island gamedata.data, session gamedata.data
- `Water` · island gamedata.data, session gamedata.data
- `WaterFlow` · island rd3d.data
- `WaterInfos` · island rd3d.data
- `WaterManager` · island gamedata.data, session gamedata.data
- `WorkforceTransferManager` · island gamedata.data, session gamedata.data
- `WorldManager` · island gamedata.data, session gamedata.data
- `animationStarts` · island gamedata.data, session gamedata.data
- `block` · island gamedata.data, session gamedata.data
- `counts` · island gamedata.data
- `default` · island gamedata.data, session gamedata.data
- `m_AreaPointGrid` · island gamedata.data, session gamedata.data
- `m_AreaRect` · island gamedata.data, session gamedata.data
- `m_StaticTileGrid` · island gamedata.data, session gamedata.data
- `map` · mesh page .tmc
- `val` · island gamedata.data
- `value` · island gamedata.data, island/session info, session gamedata.data
- `values` · island gamedata.data, session gamedata.data

##### Attribute names (223 distinct)

- *attribute · families*
- `ActionCount` · island gamedata.data, session gamedata.data
- `ActionType` · island gamedata.data, session gamedata.data
- `ActiveMapRect` · island/session info
- `AdaptTerrainHeight` · island rd3d.data
- `AddedTime` · island gamedata.data, session gamedata.data
- `AspectRatio` · island gamedata.data
- `AssetCount` · island gamedata.data, session gamedata.data
- `AssetCreationGUIDOverride` · session gamedata.data
- `At` · island gamedata.data
- `BBox` · island gamedata.data
- `Begin` · island gamedata.data, session gamedata.data
- `BindGlobalDescriptorTable` · effect .fxo
- `BindMaterialDescriptorTable` · effect .fxo
- `BindPoint` · effect .fxo
- `BoxMax` · prop .brp
- `BoxMin` · prop .brp
- `BreakableFirstLastTangents` · island gamedata.data, session gamedata.data
- `ByteCode` · effect .fxo
- `ByteCodeSize` · effect .fxo
- `ByteCount` · island gamedata.data, session gamedata.data
- `CamCount` · island gamedata.data, session gamedata.data
- `CellsCount` · island gamedata.data
- `Color` · island rd3d.data, prop .brp
- `ComputeShaderBindings` · effect .fxo
- `ConstraintCount` · session gamedata.data
- `ConstraintType` · session gamedata.data
- `ConstructionArea` · island gamedata.data
- `ContainsGlobalDescTable` · effect .fxo
- `Count` · effect .fxo
- `Coverages` · mesh page .tmc
- `Data` · island gamedata.data, session gamedata.data
- `DiffAlphaData` · prop .brp
- `DiffTexFileName` · prop .brp
- `Dimension` · effect .fxo
- `Dimensions` · prop .brp
- `Direction` · island gamedata.data, session gamedata.data
- `DynamicColor0` · effect .fxo
- `DynamicColor1` · effect .fxo
- `DynamicColor2` · effect .fxo
- `DynamicColor3` · effect .fxo
- `DynamicColor4` · effect .fxo
- `DynamicColor5` · effect .fxo
- `DynamicColor6` · effect .fxo
- `DynamicColor7` · effect .fxo
- `DynamicDepth` · effect .fxo
- `EditorSessionGUID` · session gamedata.data
- `ElementCount` · island/session info
- `ElementType` · island/session info
- `ExecuteOnScriptCancel` · island gamedata.data, session gamedata.data
- `FOV` · island gamedata.data
- `FarClip` · island gamedata.data
- `FarClipPlane` · session gamedata.data
- `FertilityGuids` · island/session info
- `FileName` · mesh page .tmc
- `FilePath` · island gamedata.data, session gamedata.data
- `FileTypeName` · island/session info
- `FileVersion` · island gamedata.data, island/session info, session gamedata.data
- `Flags` · island gamedata.data, island rd3d.data, prop .brp, session gamedata.data
- `Format` · effect .fxo
- `From` · island gamedata.data, session gamedata.data
- `GUID` · session gamedata.data
- `GlobalAmbientName` · island gamedata.data, session gamedata.data
- `GlossFactor` · prop .brp
- `GlossMetalData` · prop .brp
- `GlossTexFileName` · prop .brp
- `GridHeight` · island rd3d.data
- `GridOriginRS` · prop .brp
- `GridWidth` · island rd3d.data
- `GritMapHeight` · island rd3d.data
- `GritMapWidth` · island rd3d.data
- `HasAirGrid` · island gamedata.data
- `HasFogOfWarGrid` · session gamedata.data
- `HasMesh` · island rd3d.data
- `Height` · island gamedata.data, session gamedata.data
- `HeightMap` · island gamedata.data, session gamedata.data
- `HeightPageBorderTexels` · island rd3d.data
- `ID` · island gamedata.data, mesh page .tmc, session gamedata.data
- `Index` · effect .fxo, island rd3d.data
- `Indices` · mesh page .tmc, prop .brp
- `InitialPlayableArea` · island/session info
- `Interpolation` · island gamedata.data, session gamedata.data
- `IrradianceBlue` · prop .brp
- `IrradianceGreen` · prop .brp
- `IrradianceRed` · prop .brp
- `IsEnlargedTemplate` · island/session info
- `IsInitialized` · island gamedata.data
- `IslandLabel` · island/session info
- `Length` · island gamedata.data, session gamedata.data
- `LevelSizeX` · island rd3d.data
- `LevelSizeZ` · island rd3d.data
- `Locked` · island/session info
- `ManualTangentMode` · island gamedata.data, session gamedata.data
- `MapFilePath` · island/session info
- `MapSize` · island/session info
- `MaterialAlphas2` · island rd3d.data
- `MaterialIDBlockSize` · island rd3d.data
- `MaterialIDs2` · island rd3d.data
- `MaterialMapHeight` · island rd3d.data
- `MaterialMapWidth` · island rd3d.data
- `MaterialSetFileName` · island rd3d.data
- `MaxUV` · prop .brp
- `MaxY` · island rd3d.data
- `MetalTexFileName` · prop .brp
- `MinMeshLevel` · island rd3d.data
- `MinUV` · prop .brp
- `MinY` · island rd3d.data
- `Name` · effect .fxo, island gamedata.data, session gamedata.data
- `NearClip` · island gamedata.data, session gamedata.data
- `NextType` · effect .fxo
- `NodeSize` · island rd3d.data
- `NodeSizeWS` · island rd3d.data
- `NodesPerMeshCluster` · island rd3d.data
- `NorthAmbientName` · session gamedata.data
- `NumDwords` · effect .fxo
- `NumGlobalConstantsCB` · effect .fxo
- `NumGlobalConstantsSR` · effect .fxo
- `NumMaterialConstantsCB` · effect .fxo
- `NumMaterialConstantsSR` · effect .fxo
- `ObjectGuid` · island/session info
- `ObjectId` · island/session info
- `Occlusion` · prop .brp
- `PageSize` · island rd3d.data
- `PlayableArea` · island gamedata.data, island/session info, session gamedata.data
- `Position` · island rd3d.data, island/session info
- `PositionsXZ` · mesh page .tmc
- `PrecompiledBinaryFileName` · effect .fxo
- `PrecompiledShaderFileName` · effect .fxo
- `Predefined` · effect .fxo
- `PreviewAudioCount` · island gamedata.data, session gamedata.data
- `Qualifier` · effect .fxo
- `QuantBits` · height page .ctt
- `RandomPoint` · island gamedata.data
- `RandomizeFertilities` · island/session info
- `RangeCount` · effect .fxo
- `RangeIndex` · effect .fxo
- `RangeOffset` · effect .fxo
- `Ranges` · effect .fxo
- `Register` · effect .fxo
- `RegisterSpace` · effect .fxo
- `ResourceBindFlag` · effect .fxo
- `ResourceSlot` · effect .fxo
- `ResourceStates` · effect .fxo
- `RootFlags` · effect .fxo
- `RootSignatureName` · effect .fxo
- `Rotation` · island rd3d.data
- `Rotation90` · island/session info
- `RotationsY` · mesh page .tmc
- `SH` · prop .brp
- `SameWeightFirstLastTangents` · island gamedata.data, session gamedata.data
- `Scale` · island rd3d.data
- `ScaleFactor` · height page .ctt
- `ScriptContent` · session gamedata.data
- `ScriptPath` · island gamedata.data, session gamedata.data
- `SeasonEndTime` · island gamedata.data, session gamedata.data
- `SeasonStartTime` · island gamedata.data, session gamedata.data
- `SequenceActionName` · island gamedata.data, session gamedata.data
- `SequenceCount` · island gamedata.data, session gamedata.data
- `SequenceID` · island gamedata.data, session gamedata.data
- `ShaderRegister` · effect .fxo
- `Shared` · effect .fxo
- `Size` · effect .fxo, island/session info
- `Slot` · effect .fxo
- `SourceHash` · effect .fxo
- `SourceLayerGridName` · island/session info
- `SourceLayerGridUUID` · island/session info
- `SourceMap` · island/session info
- `SouthAmbientName` · session gamedata.data
- `Space` · effect .fxo
- `SparseEnabled` · island gamedata.data, session gamedata.data
- `StateBlockName0` · effect .fxo
- `StateBlockName1` · effect .fxo
- `StateBlockName2` · effect .fxo
- `StateBlockName3` · effect .fxo
- `TableIndex` · effect .fxo
- `TableOffset` · effect .fxo
- `TableType` · effect .fxo
- `TangentIn` · island gamedata.data, session gamedata.data
- `TangentOut` · island gamedata.data, session gamedata.data
- `Target` · session gamedata.data
- `TemplateName` · effect .fxo
- `TexSetIdx` · prop .brp
- `Time` · island gamedata.data, session gamedata.data
- `TimeOfDay` · island gamedata.data
- `TimeTick` · island gamedata.data, session gamedata.data
- `TintMapHeight` · island rd3d.data
- `TintMapWidth` · island rd3d.data
- `TintPageSize` · island rd3d.data
- `Topology` · effect .fxo
- `Type` · effect .fxo, prop .brp
- `UniformParameterValues` · effect .fxo
- `UnitScale` · island rd3d.data
- `Up` · island gamedata.data, session gamedata.data
- `UsedMaterialBits` · mesh page .tmc
- `UsingSplitImageHeightMaps` · island rd3d.data
- `Value` · effect .fxo, island gamedata.data, session gamedata.data
- `Values` · effect .fxo
- `VegetationPropSetName` · island gamedata.data, session gamedata.data
- `Version` · island rd3d.data
- `Vertices` · mesh page .tmc, prop .brp
- `Visibility` · effect .fxo
- `VoxelSizeRS` · prop .brp
- `Width` · island gamedata.data, session gamedata.data
- `WorldSize` · island gamedata.data, session gamedata.data
- `bits` · island gamedata.data, island rd3d.data, island/session info, session gamedata.data
- `data` · island gamedata.data, session gamedata.data
- `default` · island gamedata.data, session gamedata.data
- `height` · height page .ctt, island rd3d.data, mesh page .tmc
- `id` · island gamedata.data, island/session info, session gamedata.data
- `l` · island rd3d.data
- `m_QuayReplacementExecuted` · island gamedata.data, session gamedata.data
- `m_XSize` · island gamedata.data, session gamedata.data
- `m_YSize` · island gamedata.data, session gamedata.data
- `map` · height page .ctt, island rd3d.data
- `mode` · island gamedata.data, session gamedata.data
- `objectlink` · island gamedata.data, session gamedata.data
- `size` · island gamedata.data
- `val` · island gamedata.data, session gamedata.data
- `values` · island gamedata.data, session gamedata.data
- `variation` · session gamedata.data
- `width` · height page .ctt, island rd3d.data, mesh page .tmc
- `x` · island gamedata.data, island rd3d.data, island/session info, session gamedata.data
- `y` · island gamedata.data, island rd3d.data, island/session info, session gamedata.data
- `z` · island rd3d.data

### 16.6 Session templates (`SESSIONS.md`)

- *`.a7tinfo` templates · 93*
- island elements · 176
- resolved `.a7m` · 176
- missing `.a7m` · 0
- `.a7minfo` island infos · 301
- source maps · 301
- source maps missing · 0

##### Templates

- *template · ElementCount · elements with path*
- `data/dlc01/sessions/maps/sunken_treasures/moderate_continental_01/moderate_c_01.a7tinfo` · 48 · 33
- `data/dlc03/sessions/maps/colony_03_sp/colony_03_sp.a7tinfo` · 55 · 46
- `data/dlc06/sessions/maps/land_of_lions/colony02_01/colony02_01.a7tinfo` · 17 · 5
- `data/dlc06/sessions/maps/land_of_lions/colony02_01_mp/colony02_01_mp.a7tinfo` · 14 · 1
- `data/dlc10/scenario02/sessions/maps/scenario_02_colony_01/scenario_02_colony_01.a7tinfo` · 10 · 9
- `data/dlc11/scenario03/sessions/maps/scenario_03_colony_01/scenario_03_colony_01.a7tinfo` · 19 · 18
- `data/dlc12/scenario04/sessions/maps/scenario_04_colony_01/scenario_04_colony_01.a7tinfo` · 22 · 9
- `data/dlc12/sessions/maps/campaign/colony01/campaign_chapter03_colony01/campaign_chapter03_colony01_dlc12enlarged.a7tinfo` · 26 · 7
- `data/dlc12/sessions/maps/pool/colony01/colony01_l_01/colony01_l_01_dlc12enlarged.a7tinfo` · 23 · 1
- `data/dlc12/sessions/maps/pool/colony01/colony01_l_02/colony01_l_02_dlc12enlarged.a7tinfo` · 23 · 1
- `data/dlc12/sessions/maps/pool/colony01/colony01_l_03/colony01_l_03_dlc12enlarged.a7tinfo` · 23 · 1
- `data/dlc12/sessions/maps/pool/colony01/colony01_lm_01/colony01_lm_01_dlc12enlarged.a7tinfo` · 17 · 2
- `data/dlc12/sessions/maps/pool/colony01/colony01_m_01/colony01_m_01_dlc12enlarged.a7tinfo` · 20 · 1
- `data/dlc12/sessions/maps/pool/colony01/colony01_m_02/colony01_m_02_dlc12enlarged.a7tinfo` · 20 · 1
- `data/dlc12/sessions/maps/pool/colony01/colony01_m_03/colony01_m_03_dlc12enlarged.a7tinfo` · 20 · 1
- `data/dlc12/sessions/maps/pool/colony01/colony01_mm_01/colony01_mm_01_dlc12enlarged.a7tinfo` · 18 · 1
- `data/dlc12/sessions/maps/pool/colony01/colony01_s_01/colony01_s_01_dlc12enlarged.a7tinfo` · 17 · 1
- `data/dlc12/sessions/maps/pool/colony01/colony01_s_02/colony01_s_02_dlc12enlarged.a7tinfo` · 17 · 1
- `data/dlc12/sessions/maps/pool/colony01/colony01_s_03/colony01_s_03_dlc12enlarged.a7tinfo` · 17 · 1
- `data/dlc12/sessions/maps/pool/colony01/colony01_sm_01/colony01_sm_01_dlc12enlarged.a7tinfo` · 17 · 1
- `data/eoy21/sessions/maps/green_game_jam/ggj_colony01_01/ggj_colony01_01.a7tinfo` · 2 · 1
- `data/sessions/_benchmark/template/benchmark_session.a7tinfo` · 8 · 7
- `data/sessions/maps/campaign/colony01/campaign_chapter03_colony01/campaign_chapter03_colony01.a7tinfo` · 18 · 6
- `data/sessions/maps/campaign/colony01/campaign_prologue_colony01/campaign_prologue_colony01.a7tinfo` · 15 · 14
- `data/sessions/maps/campaign/moderate/campaign_chapter01_moderate_01/campaign_chapter01_moderate_01.a7tinfo` · 30 · 6
- `data/sessions/maps/pool/colony01/colony01_l_01/colony01_l_01.a7tinfo` · 15 · 0
- `data/sessions/maps/pool/colony01/colony01_l_02/colony01_l_02.a7tinfo` · 15 · 0
- `data/sessions/maps/pool/colony01/colony01_l_03/colony01_l_03.a7tinfo` · 15 · 0
- `data/sessions/maps/pool/colony01/colony01_lm_01/colony01_lm_01.a7tinfo` · 11 · 1
- `data/sessions/maps/pool/colony01/colony01_m_01/colony01_m_01.a7tinfo` · 13 · 0
- `data/sessions/maps/pool/colony01/colony01_m_02/colony01_m_02.a7tinfo` · 13 · 0
- `data/sessions/maps/pool/colony01/colony01_m_03/colony01_m_03.a7tinfo` · 13 · 0
- `data/sessions/maps/pool/colony01/colony01_mm_01/colony01_mm_01.a7tinfo` · 11 · 0
- `data/sessions/maps/pool/colony01/colony01_s_01/colony01_s_01.a7tinfo` · 11 · 0
- `data/sessions/maps/pool/colony01/colony01_s_02/colony01_s_02.a7tinfo` · 11 · 0
- `data/sessions/maps/pool/colony01/colony01_s_03/colony01_s_03.a7tinfo` · 11 · 0
- `data/sessions/maps/pool/colony01/colony01_sm_01/colony01_sm_01.a7tinfo` · 11 · 0
- `data/sessions/maps/pool/moderate/moderate_archipel_ll_01/moderate_archipel_ll_01.a7tinfo` · 26 · 0
- `data/sessions/maps/pool/moderate/moderate_archipel_lm_01/moderate_archipel_lm_01.a7tinfo` · 26 · 0
- `data/sessions/maps/pool/moderate/moderate_archipel_ls_01/moderate_archipel_ls_01.a7tinfo` · 25 · 0
- `data/sessions/maps/pool/moderate/moderate_archipel_ml_01/moderate_archipel_ml_01.a7tinfo` · 21 · 0
- `data/sessions/maps/pool/moderate/moderate_archipel_mm_01/moderate_archipel_mm_01.a7tinfo` · 22 · 0
- `data/sessions/maps/pool/moderate/moderate_archipel_ms_01/moderate_archipel_ms_01.a7tinfo` · 22 · 0
- `data/sessions/maps/pool/moderate/moderate_archipel_sl_01/moderate_archipel_sl_01.a7tinfo` · 18 · 0
- `data/sessions/maps/pool/moderate/moderate_archipel_sm_01/moderate_archipel_sm_01.a7tinfo` · 20 · 0
- `data/sessions/maps/pool/moderate/moderate_archipel_ss_01/moderate_archipel_ss_01.a7tinfo` · 20 · 0
- `data/sessions/maps/pool/moderate/moderate_atoll_ll_01/moderate_atoll_ll_01.a7tinfo` · 27 · 0
- `data/sessions/maps/pool/moderate/moderate_atoll_lm_01/moderate_atoll_lm_01.a7tinfo` · 27 · 0
- `data/sessions/maps/pool/moderate/moderate_atoll_ls_01/moderate_atoll_ls_01.a7tinfo` · 26 · 0
- `data/sessions/maps/pool/moderate/moderate_atoll_ml_01/moderate_atoll_ml_01.a7tinfo` · 20 · 0
- `data/sessions/maps/pool/moderate/moderate_atoll_mm_01/moderate_atoll_mm_01.a7tinfo` · 20 · 0
- `data/sessions/maps/pool/moderate/moderate_atoll_ms_01/moderate_atoll_ms_01.a7tinfo` · 21 · 0
- `data/sessions/maps/pool/moderate/moderate_atoll_sl_01/moderate_atoll_sl_01.a7tinfo` · 18 · 0
- `data/sessions/maps/pool/moderate/moderate_atoll_sm_01/moderate_atoll_sm_01.a7tinfo` · 18 · 0
- `data/sessions/maps/pool/moderate/moderate_atoll_ss_01/moderate_atoll_ss_01.a7tinfo` · 18 · 0
- `data/sessions/maps/pool/moderate/moderate_corners_ll_01/moderate_corners_ll_01.a7tinfo` · 27 · 0
- `data/sessions/maps/pool/moderate/moderate_corners_ll_02/moderate_corners_ll_02.a7tinfo` · 27 · 0
- `data/sessions/maps/pool/moderate/moderate_corners_lm_01/moderate_corners_lm_01.a7tinfo` · 27 · 0
- `data/sessions/maps/pool/moderate/moderate_corners_ls_01/moderate_corners_ls_01.a7tinfo` · 27 · 0
- `data/sessions/maps/pool/moderate/moderate_corners_ml_01/moderate_corners_ml_01.a7tinfo` · 21 · 0
- `data/sessions/maps/pool/moderate/moderate_corners_mm_01/moderate_corners_mm_01.a7tinfo` · 21 · 0
- `data/sessions/maps/pool/moderate/moderate_corners_ms_01/moderate_corners_ms_01.a7tinfo` · 25 · 0
- `data/sessions/maps/pool/moderate/moderate_corners_sl_01/moderate_corners_sl_01.a7tinfo` · 21 · 0
- `data/sessions/maps/pool/moderate/moderate_corners_sm_01/moderate_corners_sm_01.a7tinfo` · 21 · 0
- `data/sessions/maps/pool/moderate/moderate_corners_ss_01/moderate_corners_ss_01.a7tinfo` · 21 · 0
- `data/sessions/maps/pool/moderate/moderate_islandarc_ll_01/moderate_islandarc_ll_01.a7tinfo` · 27 · 0
- `data/sessions/maps/pool/moderate/moderate_islandarc_lm_01/moderate_islandarc_lm_01.a7tinfo` · 27 · 0
- `data/sessions/maps/pool/moderate/moderate_islandarc_ls_01/moderate_islandarc_ls_01.a7tinfo` · 25 · 0
- `data/sessions/maps/pool/moderate/moderate_islandarc_ml_01/moderate_islandarc_ml_01.a7tinfo` · 20 · 0
- `data/sessions/maps/pool/moderate/moderate_islandarc_mm_01/moderate_islandarc_mm_01.a7tinfo` · 22 · 0
- `data/sessions/maps/pool/moderate/moderate_islandarc_ms_01/moderate_islandarc_ms_01.a7tinfo` · 22 · 0
- `data/sessions/maps/pool/moderate/moderate_islandarc_sl_01/moderate_islandarc_sl_01.a7tinfo` · 17 · 0
- `data/sessions/maps/pool/moderate/moderate_islandarc_sm_01/moderate_islandarc_sm_01.a7tinfo` · 18 · 0
- `data/sessions/maps/pool/moderate/moderate_islandarc_ss_01/moderate_islandarc_ss_01.a7tinfo` · 18 · 0
- `data/sessions/maps/pool/moderate/moderate_ll_01/moderate_ll_01.a7tinfo` · 23 · 0
- `data/sessions/maps/pool/moderate/moderate_lm_01/moderate_lm_01.a7tinfo` · 23 · 0
- `data/sessions/maps/pool/moderate/moderate_ls_01/moderate_ls_01.a7tinfo` · 22 · 0
- `data/sessions/maps/pool/moderate/moderate_ml_01/moderate_ml_01.a7tinfo` · 18 · 0
- `data/sessions/maps/pool/moderate/moderate_mm_01/moderate_mm_01.a7tinfo` · 19 · 0
- `data/sessions/maps/pool/moderate/moderate_ms_01/moderate_ms_01.a7tinfo` · 19 · 0
- `data/sessions/maps/pool/moderate/moderate_sl_01/moderate_sl_01.a7tinfo` · 15 · 0
- `data/sessions/maps/pool/moderate/moderate_sm_01/moderate_sm_01.a7tinfo` · 16 · 0
- `data/sessions/maps/pool/moderate/moderate_snowflake_ll_01/moderate_snowflake_ll_01.a7tinfo` · 30 · 0
- `data/sessions/maps/pool/moderate/moderate_snowflake_ll_02/moderate_snowflake_ll_02.a7tinfo` · 27 · 0
- `data/sessions/maps/pool/moderate/moderate_snowflake_lm_01/moderate_snowflake_lm_01.a7tinfo` · 27 · 0
- `data/sessions/maps/pool/moderate/moderate_snowflake_ls_01/moderate_snowflake_ls_01.a7tinfo` · 27 · 0
- `data/sessions/maps/pool/moderate/moderate_snowflake_ml_01/moderate_snowflake_ml_01.a7tinfo` · 23 · 0
- `data/sessions/maps/pool/moderate/moderate_snowflake_mm_01/moderate_snowflake_mm_01.a7tinfo` · 23 · 0
- `data/sessions/maps/pool/moderate/moderate_snowflake_ms_01/moderate_snowflake_ms_01.a7tinfo` · 23 · 0
- `data/sessions/maps/pool/moderate/moderate_snowflake_sl_01/moderate_snowflake_sl_01.a7tinfo` · 20 · 0
- `data/sessions/maps/pool/moderate/moderate_snowflake_sm_01/moderate_snowflake_sm_01.a7tinfo` · 21 · 0
- `data/sessions/maps/pool/moderate/moderate_snowflake_ss_01/moderate_snowflake_ss_01.a7tinfo` · 20 · 0
- `data/sessions/maps/pool/moderate/moderate_ss_01/moderate_ss_01.a7tinfo` · 17 · 0

##### First elements

- *template · path · label · position · rot · fertilities*
- `moderate_c_01.a7tinfo` · `data/dlc01/sessions/islands/pool/moderate_c_01/moderate_c_01.a7m` · continental_island · 0,0 · 1 · 4
- `moderate_c_01.a7tinfo` · `data/dlc01/sessions/islands/pool/moderate_3rdparty06_01/moderate_3rdparty06_01.a7m` · old_nate_island · 0,0 · 3 · 0
- `moderate_c_01.a7tinfo` · `data/dlc01/sessions/islands/pool/moderate_battlesite_01/moderate_battlesite_01.a7m` · 0,0 · 1 · 0
- `colony_03_sp.a7tinfo` · `data/dlc03/sessions/islands/pool/colony03_a02_03/colony03_a02_03.a7m` · gas_island03 · 0,0 · 0 · 0
- `colony_03_sp.a7tinfo` · `data/dlc03/sessions/islands/pool/colony03_a03_01/colony03_a03_01.a7m` · arctic_continental_island · 0,0 · 2 · 0
- `colony_03_sp.a7tinfo` · `data/dlc03/sessions/islands/pool/colony03_a02_02/colony03_a02_02.a7m` · gas_island04 · 0,0 · 0 · 0
- `colony02_01.a7tinfo` · `data/dlc06/sessions/islands/pool/colony02_storyisland_02/colony02_storyisland_02.a7m` · storyisland_02 · 0,0 · 1 · 0
- `colony02_01.a7tinfo` · `data/dlc06/sessions/islands/pool/colony02_storyisland_03/colony02_storyisland_03.a7m` · storyisland_03 · 0,0 · 0 · 3
- `colony02_01.a7tinfo` · `data/dlc06/sessions/islands/pool/colony02_storyisland_01/colony02_storyisland_01.a7m` · storyisland_01 · 0,0 · 3 · 0
- `colony02_01_mp.a7tinfo` · `data/dlc06/sessions/islands/pool/colony02_3rdparty10_01/colony02_3rdparty10_01.a7m` · ketemaisland · 0,0 · 0 · 0
- `scenario_02_colony_01.a7tinfo` · `data/dlc10/scenario02/sessions/islands/pool/scenario02_l_01/scenario02_l_01.a7m` · Scenario02_Prata · 0,0 · 2 · 4
- `scenario_02_colony_01.a7tinfo` · `data/dlc10/scenario02/sessions/islands/pool/scenario02_s_02/scenario02_s_02.a7m` · Scenario02_Small_02 · 0,0 · 3 · 1
- `scenario_02_colony_01.a7tinfo` · `data/dlc10/scenario02/sessions/islands/pool/scenario02_s_01/scenario02_s_01.a7m` · Scenario02_Small_01 · 0,0 · 2 · 5
- `scenario_03_colony_01.a7tinfo` · `data/dlc11/scenario03/sessions/islands/pool/scenario03_s_01/scenario03_s_01.a7m` · Scenario3Island_S01 · 0,0 · 0 · 1
- `scenario_03_colony_01.a7tinfo` · `data/dlc11/scenario03/sessions/islands/pool/scenario03_s_02/scenario03_s_02.a7m` · Scenario3Island_S02 · 0,0 · 0 · 1
- `scenario_03_colony_01.a7tinfo` · `data/dlc11/scenario03/sessions/islands/pool/scenario03_s_03/scenario03_s_03.a7m` · Scenario3Island_S03 · 0,0 · 0 · 2
- `scenario_04_colony_01.a7tinfo` · `data/dlc12/scenario04/sessions/islands/colony01/trader_island_01/trader_island_01.a7m` · sc04yaosca · 0,0 · 0 · 0
- `scenario_04_colony_01.a7tinfo` · `data/dlc12/scenario04/sessions/islands/colony01/hub_island_03/hub_island_03.a7m` · sc04dasilva · 0,0 · 3 · 0
- `scenario_04_colony_01.a7tinfo` · `data/dlc12/scenario04/sessions/islands/colony01/trader_island_02/trader_island_02.a7m` · sc04paloma · 0,0 · 0 · 0
- `campaign_chapter03_colony01_dlc12enlarged.a7tinfo` · `data/sessions/islands/pool/colony01/colony01_3rdparty04_01/colony01_3rdparty04_01.a7m` · LaFortuneIsland · 0,0 · 2 · 0
- `campaign_chapter03_colony01_dlc12enlarged.a7tinfo` · `data/sessions/islands/pool/colony01/colony01_3rdparty05_01/colony01_3rdparty05_01.a7m` · Campaign_SA_IzabelIsland · 0,0 · 3 · 0
- `campaign_chapter03_colony01_dlc12enlarged.a7tinfo` · `data/sessions/islands/campaign/colony01/chapter03/campaign_colony01_la_isla_01/campaign_colony01_la_isla_01.a7m` · Campaign_SA_PlayerStartIsland · 0,0 · 1 · 4
- `colony01_l_01_dlc12enlarged.a7tinfo` · `data/dlc12/sessions/islands/pool/colony01/colony01_c_01/colony01_c_01.a7m` · continental_island_colony01 · 0,0 · 0 · 5
- `colony01_l_02_dlc12enlarged.a7tinfo` · `data/dlc12/sessions/islands/pool/colony01/colony01_c_01/colony01_c_01.a7m` · continental_island_colony01 · 0,0 · 0 · 5
- `colony01_l_03_dlc12enlarged.a7tinfo` · `data/dlc12/sessions/islands/pool/colony01/colony01_c_01/colony01_c_01.a7m` · continental_island_colony01 · 0,0 · 0 · 5
- `colony01_lm_01_dlc12enlarged.a7tinfo` · `data/sessions/islands/pool/colony01/colony01_l_05/colony01_l_05.a7m` · 0,0 · 0 · 0
- `colony01_lm_01_dlc12enlarged.a7tinfo` · `data/dlc12/sessions/islands/pool/colony01/colony01_c_01/colony01_c_01.a7m` · continental_island_colony01 · 0,0 · 0 · 5
- `colony01_m_01_dlc12enlarged.a7tinfo` · `data/dlc12/sessions/islands/pool/colony01/colony01_c_01/colony01_c_01.a7m` · continental_island_colony01 · 0,0 · 0 · 5
- `colony01_m_02_dlc12enlarged.a7tinfo` · `data/dlc12/sessions/islands/pool/colony01/colony01_c_01/colony01_c_01.a7m` · continental_island_colony01 · 0,0 · 0 · 5
- `colony01_m_03_dlc12enlarged.a7tinfo` · `data/dlc12/sessions/islands/pool/colony01/colony01_c_01/colony01_c_01.a7m` · continental_island_colony01 · 0,0 · 0 · 5
- `colony01_mm_01_dlc12enlarged.a7tinfo` · `data/dlc12/sessions/islands/pool/colony01/colony01_c_01/colony01_c_01.a7m` · continental_island_colony01 · 0,0 · 0 · 5
- `colony01_s_01_dlc12enlarged.a7tinfo` · `data/dlc12/sessions/islands/pool/colony01/colony01_c_01/colony01_c_01.a7m` · continental_island_colony01 · 0,0 · 0 · 5
- `colony01_s_02_dlc12enlarged.a7tinfo` · `data/dlc12/sessions/islands/pool/colony01/colony01_c_01/colony01_c_01.a7m` · continental_island_colony01 · 0,0 · 0 · 5
- `colony01_s_03_dlc12enlarged.a7tinfo` · `data/dlc12/sessions/islands/pool/colony01/colony01_c_01/colony01_c_01.a7m` · continental_island_colony01 · 0,0 · 0 · 5
- `colony01_sm_01_dlc12enlarged.a7tinfo` · `data/dlc12/sessions/islands/pool/colony01/colony01_c_01/colony01_c_01.a7m` · continental_island_colony01 · 0,0 · 0 · 5
- `ggj_colony01_01.a7tinfo` · `data/eoy21/sessions/islands/pool/ggj_l_01/ggj_l_01.a7m` · GGJIsland · 0,0 · 3 · 6
- `benchmark_session.a7tinfo` · `data/sessions/_benchmark/islands/benchmark_island/benchmark_island.a7m` · 0,0 · 0 · 0
- `benchmark_session.a7tinfo` · `data/sessions/islands/pool/moderate/moderate_m_09/moderate_m_09_river_01.a7m` · 0,0 · 0 · 0
- `benchmark_session.a7tinfo` · `data/sessions/islands/pool/moderate/community_island/community_island_river_01.a7m` · 0,0 · 0 · 0
- `campaign_chapter03_colony01.a7tinfo` · `data/sessions/islands/pool/colony01/colony01_3rdparty04_01/colony01_3rdparty04_01.a7m` · LaFortuneIsland · 0,0 · 2 · 0
- `campaign_chapter03_colony01.a7tinfo` · `data/sessions/islands/pool/colony01/colony01_3rdparty05_01/colony01_3rdparty05_01.a7m` · Campaign_SA_IzabelIsland · 0,0 · 3 · 0
- `campaign_chapter03_colony01.a7tinfo` · `data/sessions/islands/campaign/colony01/chapter03/campaign_colony01_la_isla_01/campaign_colony01_la_isla_01.a7m` · Campaign_SA_PlayerStartIsland · 0,0 · 1 · 4
- `campaign_prologue_colony01.a7tinfo` · `data/sessions/islands/campaign/colony01/prologue/campaign_colony01_prologue/campaign_colony01_prologue.a7m` · prologue_island · 0,0 · 1 · 0
- `campaign_prologue_colony01.a7tinfo` · `data/sessions/islands/campaign/colony01/prologue/campaign_colony01_prologue_deco/campaign_colony01_prologue_deco.a7m` · 0,0 · 1 · 0
- `campaign_prologue_colony01.a7tinfo` · `data/sessions/islands/pool/colony01/colony01_l_01/colony01_l_01.a7m` · 0,0 · 0 · 0
- `campaign_chapter01_moderate_01.a7tinfo` · `data/sessions/islands/pool/moderate/moderate_3rdparty02_01/moderate_3rdparty02_01.a7m` · BlakeIsland · 0,0 · 3 · 0
- `campaign_chapter01_moderate_01.a7tinfo` · `data/sessions/islands/pool/moderate/moderate_3rdparty08_01/moderate_3rdparty08_01.a7m` · KahinaIsland · 0,0 · 0 · 0
- `campaign_chapter01_moderate_01.a7tinfo` · `data/sessions/islands/campaign/moderate/chapter04/campaign_moderate_pyrphorians01/campaign_moderate_pyrphorians01.a7m` · 0,0 · 3 · 0
- `colony01_lm_01.a7tinfo` · `data/sessions/islands/pool/colony01/colony01_l_05/colony01_l_05.a7m` · 0,0 · 0 · 0

## 17. Engine naming notes carried with this group (belong to `ANNO1800-20-EXE-MAP-TOOLING.md`)

Kept verbatim-condensed so nothing is lost; group 20 is the natural home.

### 17.1 The two Python names the bridge table lacks (`engine/ENGINE-PYTHON-NAMES.md`, 2026-11-08)

Question: `engine-python-api.tsv` (13,285 rows) has no `loadSession` and no `onMenuOpened`,
yet the shipped script `data/script/benchmark/test1.py` calls
`Anno6.Session.loadSession(5100000)` and `Anno6.GameEvents.onMenuOpened.append(...)`.
Where do the two names come from?

Machine-readable rows: [`engine-python-names.tsv`](engine/engine-python-names.tsv) — six rows, every
shipped file that contains either name, with its byte offset.

Binary: `Anno1800.exe` (430,808,600 B, sha256
`c323fd6be31bef2cfd30a80cc6585818ba01e99799dc48e47862ab5a150da1e7`) — the same binary as
[`ENGINE-PYTHON-BRIDGE.md`](archive/superseded-2026-11-27/engine/ENGINE-PYTHON-BRIDGE.md). The archive is the shipped
`<game>\maindata` read through the project's own reader (`GameFileDatabase` → `RdaFileSystem`).

---

##### 0. Answer

**Outcome (a), with its parenthetical corrected — the benchmark scripts are stale relative to
the shipped exe. The `.pyc` does *not* lack the names; both `.py` and `.pyc` contain them.**

- *outcome · verdict · evidence*
- **a. the benchmark script is stale** · **supported in substance** · the two scripts target five names the shipped exe does not register at all (`GUIState`, `GUISTATE_GS__TITLE_SCREEN`, `doTitleContinue`, `loadSession`, `onMenuOpened`); `bench.py`'s source is not even shipped (§3)
- a′. "the `.pyc` lacks the names too" · **falsified** · `test1.cpython-35.pyc` offset 492 = `loadSession`, offset 952 = `onMenuOpened`; `bench.cpython-35.pyc` 830 / 2009 (§2)
- **b. the C++ binding produces them dynamically** · **refuted** · 112/112 registration calls in the `Anno6` init body pass a static NUL-terminated literal in `RDX`; 0 are computed (§6). Neither byte sequence exists anywhere in the exe (§7)
- **c. a Python wrapper supplies them** · **refuted** · 2,185 `.py` files scanned; 13 lines mention `Anno6` in 3 files; no wrapper defines or patches either name (§5)

The parenthetical test in (a) is the part that is wrong, not the conclusion: the `.pyc` is stale
with respect to the **exe**, not with respect to the `.py`. The pyc was compiled from exactly the
shipped source (`source_size` 688 = `test1.py` length, same line numbers), and both files still
name an API from an older build.

---

##### 1. Method

Everything below is a byte-level fact; no Ghidra project was opened and no process was attached.

- *step · tool · what it establishes*
- archive extraction · `IslandViewer --dump <game> <path> <out>` (`src/IslandEditor.Viewer/App/Program.FileCommands.cs:81`) · the shipped bytes of one script
- full script scan · **`tools/annore/shipped/PyNameScan`** (new, §9) · per-file byte offsets in every `.pyc`, line numbers in every `.py`
- CPython 3.5 marshal · `%TEMP%\opencode\pynames\marshal35.py` · code objects, `co_names`, `co_consts`, bytecode
- bytecode · `%TEMP%\opencode\pynames\dis35.py` · which attribute is loaded at which offset (3.5 is variable-length: `HAVE_ARGUMENT = 90`)
- PE map · `%TEMP%\opencode\pynames\pe.py` · VA↔file offset, section of every hit, whole-file scans
- `.pdata` · `%TEMP%\opencode\pynames\pdata.py` · exact function extents (279,568 `RUNTIME_FUNCTION` entries)
- instruction check · `%TEMP%\opencode\pynames\disasm.py`, `rdx_scan.py` · what each registration call receives as its name

The exe is not section-encrypted for the regions used here: the registration literals live in
`.xtext` as plain ASCII (§7), as `ENGINE-PYTHON-BRIDGE.md` §3 already established.

---

##### 2. Task 1 — the benchmark `.pyc`

```
IslandViewer.exe --dump "<game>" data/script/benchmark/__pycache__/test1.cpython-35.pyc test1.pyc
```

`test1.cpython-35.pyc` — 1,019 B, sha256 `e50a26d6…3d3d28`.

- *header field · value*
- magic · 3350 (`0x0d16`) = CPython 3.5
- source mtime · 1452769871 = **2016-01-14 11:11:11Z**
- source size · **688**
- marshal body · 1,007 B, parsed to the last byte (`consumed 1019 of 1019`)

The shipped source `data/script/benchmark/test1.py` is **688 B** (sha256 `4d44b6d0…93a30b7`), and
the code objects' line numbers land on the source lines (`OnMetaMenuOpenend` line 8,
`OnLevelLoaded` line 18). The pyc is the compilation of exactly this file.

Decoded code objects:

```
CODE <module>              names: Anno6, Benchmark, benchmark, GameEvents, onMenuOpened, append, OnMetaMenuOpenend
CODE Benchmark             names: __name__, __module__, __qualname__, __init__, OnMetaMenuOpenend, OnLevelLoaded
CODE Benchmark.OnMetaMenuOpenend  names: Anno6, Session, loadSession, print, GameEvents, onSessionLoaded, append, OnLevelLoaded
CODE Benchmark.OnLevelLoaded      names: print, str
```

Bytecode of `OnMetaMenuOpenend` (offsets are within `co_code`, 80 B):

```
 12 LOAD_GLOBAL Anno6
 15 LOAD_ATTR   Session
 18 LOAD_ATTR   loadSession        <-- the name, as an interned marshal string
 21 LOAD_CONST   5100000
 24 CALL_FUNCTION 1
 28 LOAD_GLOBAL print
 38 LOAD_GLOBAL Anno6
 41 LOAD_ATTR   GameEvents
 44 LOAD_ATTR   onSessionLoaded
```

Module-level code (66 B):

```
 40 LOAD_NAME   Anno6
 43 LOAD_ATTR   GameEvents
 46 LOAD_ATTR   onMenuOpened       <-- the name
 49 LOAD_ATTR   append
 58 CALL_FUNCTION 1
```

Both names are therefore present as `co_names` entries and as bytecode operands. The raw string
bytes are at file offsets **492** (`loadSession`) and **952** (`onMenuOpened`); they are
`Z`-tagged (short ASCII, interned) marshal strings, `5a 0b "loadSession"` /
`5a 0c "onMenuOpened"` in the stream.

`bench.cpython-35.pyc` (2,076 B, sha256 `c93769dd…7205c9`) is the same shape but larger:
`source_size` 1772, **`bench.py` is not shipped** (only the pyc is). Its
`Benchmark.OnMetaMenuOpenend` uses `Anno6.GUIState.GUISTATE_GS__TITLE_SCREEN`,
`Anno6.UI.doTitleContinue`, `Anno6.Session.loadSession`, `Anno6.GameEvents.onMenuOpened`,
`Anno6.GameEvents.onCameraSequenceEnd`; `StartSequence` uses bare globals `game`/`session`.
`loadSession` is at 830, `onMenuOpened` at 2009.

---

##### 3. Task 2 — every shipped `.pyc`

**Scan:** all **2,151** `.pyc` in the archive (27,262,390 B total; all under `data/script/` —
2,053 `lib`, 85 `pydevd`, 4 `flow`, 3 `benchmark`, 2 `scripts`, 2 `system`, 1 `__pycache__`,
1 `support`). For each file, ASCII and UTF-16LE byte search of `loadSession` and `onMenuOpened`,
plus the controls `onSessionLoaded`, `unloadSession`, `GameEvents`, `Anno6`.

- *pattern · `.pyc` files · occurrences*
- `loadSession` · **2** · 2
- `onMenuOpened` · **2** · 2
- `onSessionLoaded` (control) · 2 · 2
- `unloadSession` (control) · 0 · 0
- `GameEvents` · 2 · 2
- `Anno6` · 4 · 4

Every hit, with offset (decimal, from the start of the file):

- *file · name · offset*
- `data/script/benchmark/__pycache__/test1.cpython-35.pyc` · `loadSession` · 492
- `data/script/benchmark/__pycache__/test1.cpython-35.pyc` · `onMenuOpened` · 952
- `data/script/benchmark/__pycache__/bench.cpython-35.pyc` · `loadSession` · 830
- `data/script/benchmark/__pycache__/bench.cpython-35.pyc` · `onMenuOpened` · 2009

All six rows in [`engine-python-names.tsv`](engine/engine-python-names.tsv) are `confirmed`: each is a
byte-exact hit at the stated offset, and each `.pyc` hit is additionally a `co_names` entry of a
code object decoded by the marshal reader (so it is a live identifier, not a substring of
something else).

**Absence statement.** 2,151 files / 27,262,390 B scanned for ASCII `loadSession` and
`onMenuOpened` and for their UTF-16LE encodings. Neither name occurs in any pyc outside
`benchmark/__pycache__`; `onMenuOpened` occurs in exactly the two benchmark pycs and nowhere
else. The other two `Anno6` pycs are `system/__pycache__/__init__.cpython-35.pyc` (offset 386)
and `system/__pycache__/stdoutcatcher.cpython-35.pyc` (451); neither contains either name.

**Compiled-only leftovers.** `bench.py` has no source, and `scripts/tls.cpython-35.pyc` /
`scripts/tlsdb.cpython-35.pyc` also have no `.py`. Under CPython 3.5 a sourceless `.pyc` inside
`__pycache__` is **not importable** (PEP 3147); a sourceless module needs the legacy
`module.pyc` location. So `benchmark/bench` cannot be imported at all, and the benchmark package
is dead weight in the shipped tree.

---

##### 4. Task 3 — every shipped `.py`

**Scan:** all **2,185** `.py` (30,575,715 B; all under `data/script/`). Same patterns as §3,
plus a line classifier for `import`/`from … import` statements naming a bridge module, and for
`def loadSession` / `def onMenuOpened` / `setattr(Anno6…`.

- *pattern · files · lines*
- `loadSession` · **1** · 1 (`test1.py:11`)
- `onMenuOpened` · **1** · 1 (`test1.py:25`)
- `onSessionLoaded` · 1 · 1 (`test1.py:14`)
- `unloadSession` · 0 · 0
- `Anno6` · 3 · 13

The 13 lines that mention `Anno6`, in full:

- *file:line · text*
- `benchmark/test1.py:1` · `import Anno6`
- `benchmark/test1.py:11` · `Anno6.Session.loadSession(5100000)`
- `benchmark/test1.py:14` · `someVar = Anno6.GameEvents.onSessionLoaded`
- `benchmark/test1.py:25` · `Anno6.GameEvents.onMenuOpened.append(benchmark.OnMetaMenuOpenend)`
- `system/__init__.py:2..8` · `from Anno6 import Category` / `Severity` / `Cheat` / `RenderEnableFlagType` / `SessionCameraControl` / `TextDisplayMode` / `LogLevel` (7 lines)
- `system/stdoutcatcher.py:2` · `import Anno6`
- `system/stdoutcatcher.py:11` · `Anno6.Console.print(output)`

So there are nine import statements in three files, and **no** `import Anno6 as …`, no
`from Anno6 import *`, no `def loadSession`/`def onMenuOpened`, and no `setattr(Anno6, …)`.
`system/__init__.py` imports only enum classes and installs a stdout hook;
`system/stdoutcatcher.py` calls `Anno6.Console.print` and patches nothing. Nothing in the tree
imports the `benchmark` package either (`import benchmark` / `from benchmark` → 0 matches; the
one regex hit, `from test.re_tests import benchmarks`, is the bundled CPython test suite).

**No Python wrapper exists** that could add either name.

---

##### 5. Task 4 — the decision

###### 5.1 Why not (b): the binding cannot synthesise these names

`Anno6` registers every method through one of four shared pybind11 helpers. Within the module
init body `0x1415ec380..0x1415f0681` (17,153 B, extent from `.pdata`, not a heuristic):

- *helper · calls*
- `0x1412a0370` · 36
- `0x14128b2d0` · 51
- `0x14161fda0` (event/property def) · 23
- `0x141610e30` · 2
- **total** · **112**

Instrumenting `RDX` at every one of those 112 call sites (last write to `RDX` before the `CALL`):
**112/112 are `LEA RDX,[RIP+disp]` pointing at a static NUL-terminated literal; 0 are computed**
(a stack slot, a register, or a call result). Two examples from the same body:

```
0x1415f026b  lea rdx,[rip+0x3b90f26]   ; 0x145181198 "onSessionLoaded"
0x1415f0275  call 0x14161fda0

0x1415ee8e3  lea rdx,[rip+0x3aa7856]   ; 0x145096140 "unloadSession"
0x1415ee8ed  call 0x1412a0370
```

The helper itself copies that pointer into the pybind11 `function_record` name and the name
finally reaches CPython as a plain `const char *`:

```
0x14161fdb5  mov rbp,rdx               ; entry: name = arg2
0x14161fe9d  mov rdx,rbp
0x14161fea3  call 0x140984870          ; shared attribute installer
0x140984a43    mov rdx,r13             ; name again
0x140984a46    call qword ptr [0x144eca508]   ; PyObject_SetAttrString(obj, name, value)
```

Class names are literals in the same way: `0x1415ee130 lea rax,[0x1450be680] "Session"`
(stored at `0x1415ee137`, class record at `0x1415ee182`, type init at `0x1415ee193`) and
`0x14161fced lea rax,[0x145181218] "GameEvents"` inside the class thunk `0x14161fcc0`
(record `0x140147040` at `0x14161fd45`, init `0x1400f6d70` at `0x14161fd52`).

A pybind11 name is therefore a pointer to bytes that must exist in the image (or be produced by
code that itself needs those bytes). **No such bytes exist for either name** (§7). A dynamic
producer would need `"load"` / `"Session"` / `"onMenu"` / `"Opened"` fragments or a table entry;
`loadSession` and `onMenuOpened` do not occur in the image at all, and the capital-L
`LoadSession` that does occur is a C++ action name, not a pybind registration (§7).

###### 5.2 Why not (c): no wrapper

§4: 2,185 `.py`, 3 files mentioning `Anno6`, no definition or patch of either name. The bundled
`pydevd` debugger and the CPython `lib/` tree are present but do not touch `Anno6`.

###### 5.3 What "stale" means here, precisely

`test1.py` uses five API pieces:

- *reference · in the 13,285-row table? · literal in the exe?*
- `Anno6.Session` (class) · yes · yes, `0x1450be680`
- `Anno6.GameEvents` (class) · yes · yes, `0x145181218`
- `Anno6.GameEvents.onSessionLoaded` · yes (inferred, `0x1415f0275`) · yes, `0x145181198`
- `Anno6.Session.loadSession` · **no** · **no**
- `Anno6.GameEvents.onMenuOpened` · **no** · **no**

`bench.pyc` adds three more misses: `Anno6.GUIState` (`GUIState` exists in the exe only as a
savegame-header field name, `0x1450701b0`, between `SavedPlayTime` and `Timestamp` — not a
Python class), `GUISTATE_GS__TITLE_SCREEN` (0 occurrences in the exe) and
`Anno6.UI.doTitleContinue` (0 occurrences). Its `StartSequence` also calls bare globals `game`
and `session` (`LOAD_GLOBAL` at `co_code` 24/40 and 103), which the script host must inject;
that path is not traced here and does not affect the verdict (it is about globals, not about
`Anno6.Session` attributes).

The pyc timestamp (2016-01-14) is three years before release and eight years before the exe's
PE `TimeDateStamp` (2024-11-11, patch-build date, not a proof of script age by itself). The
decisive fact is not the date: it is that the shipped binary cannot satisfy the script.

**Consequence.** Running `benchmark.test1` against this build raises `AttributeError` on
`Anno6.Session.loadSession` at `test1.py:11` (and would raise on `onMenuOpened` at line 25 even
if line 11 were fixed). The benchmark package is dead code; it is neither imported by any
shipped script nor importable in the case of `bench`.

---

##### 6. Task 5 — how `Anno6` registers `Session` / `GameEvents`

###### 6.1 `GameEvents` — 23 events, one literal each

`GameEvents` is created by the class thunk `0x14161fcc0` (called at `0x1415f008c`), then 23
events are registered on the returned class object, each by
`LEA RDX,[literal]` + `CALL 0x14161fda0`:

- *call site · literal · name*
- `0x1415f00ca` · `0x1451811a8` · `onRenderTimer`
- `0x1415f0107` · `0x1451811b8` · `onGUITimer`
- `0x1415f0144` · `0x1451811c8` · `onGameTimer`
- `0x1415f0181` · `0x1451811d8` · `onSessionEnter`
- `0x1415f01be` · `0x145181168` · `onAssetCreated`
- `0x1415f01fb` · `0x145181178` · `onAssetRemoved`
- `0x1415f0238` · `0x145181188` · `onSessionLoad`
- `0x1415f0275` · `0x145181198` · `onSessionLoaded`
- `0x1415f02b2` · `0x145181120` · `onSessionUnloaded`
- `0x1415f02ef` · `0x145181138` · `onQuestStarted`
- `0x1415f032c` · `0x145181148` · `onQuestResolved`
- `0x1415f0369` · `0x145181158` · `onSessionLeave`
- `0x1415f03a6` · `0x1451815a8` · `onQuestObjectCollected`
- `0x1415f03e3` · `0x1451815c0` · `onObjectSelected`
- `0x1415f0420` · `0x1451815d8` · `onObjectBuilt`
- `0x1415f045d` · `0x1451815e8` · `onObjectDestroyed`
- `0x1415f049a` · `0x145181550` · `onObjectGUIDChanged`
- `0x1415f04d7` · `0x145181568` · `onGUIDUnlocked`
- `0x1415f0514` · `0x145181578` · `onAssetWatcherDone`
- `0x1415f0551` · `0x145181590` · `onCameraSequenceEnd`
- `0x1415f058e` · `0x145181518` · `onDataUnload`
- `0x1415f05cb` · `0x145181528` · `onDataReload`
- `0x1415f0608` · `0x145181538` · `onChangeSelection`

There is no gap in the literal table where `onMenuOpened` would fit: the 23 event strings are
interleaved with other registration literals across `0x145181120..0x1451815e8` — the gaps hold
`replaceMainModulePyBind11`, `GameEvents`, `getAbortReplay`, `getPauseTime`, `fakePressedKeys`,
`doTestEnvironmentCheck`, `getErrorOutput`, `addToReplayLog`, `finishReplay`, `Utils`, … i.e.
other registrations, not an omitted event.

`Session` is the same: its methods sit in the module body as `lea rdx,[literal]` + `call`, e.g.
`unloadSession` at `0x1415ee8e3/0x1415ee8ed`. No `loadSession` literal exists, so no such call
site can exist.

###### 6.2 What this rules out

* **a length-prefixed table** — the name travels as one register (`mov rbp,rdx`, `mov rdx,r13`,
  `call PyObject_SetAttrString`), i.e. a NUL-terminated `const char *`, not `(ptr, len)`;
* **a name assembled from parts** — every one of the 112 calls supplies a finished literal; there
  is no formatting or concatenation at any of them, and no fragment pair that could compose
  `loadSession`/`onMenuOpened`;
* **a callback** — the name parameter is written immediately before the call at every site; no
  call site lets the helper obtain the name itself.

###### 6.3 A real but different gap: 10 module-level aliases

A function outside the extraction's scope, `0x1415f1c00..0x1415f2828` (3,112 B from `.pdata`;
single caller `0x1415f186d` in `0x1415f16b0..0x1415f1bf4`), installs lowercase module aliases.
It references exactly 10 CamelCase class literals and their 10 lowercase counterparts, and each
pair goes through one of three 261-byte thunks (`0x141621690`, `0x1416217a0`, `0x1416218b0`),
each of which ends in `call qword ptr [0x144eca508]` = `PyObject_SetAttrString` (slot →
`IMAGE_IMPORT_BY_NAME` RVA `0x5e50a72`):

```
Console -> console      Game -> game          GameEvents -> gameevents   Session -> session
UI -> ui                Net -> net            Logger -> logger           Render -> render
Utils -> utils          Debug -> debug
```

Evidence: `0x1415f1d68 lea rax,[0x14506ccb0] "Console"`, `0x1415f20be lea rax,[0x1450be680]
"Session"`, `0x1415f20f9 lea rax,[0x145096350] "session"`, `0x1415f207c call qword ptr
[0x144eca508]` with `RDX = "gameevents"`. These 10 aliases are **not** in the 13,285-row table
(no `module`-kind rows for `Anno6`); that is a genuine depth-2 gap in the extraction.

Two limits on this finding. First, the alias set is fixed to those 20 literals — it cannot
create `loadSession` or `onMenuOpened`. Second, `bench.pyc` does **not** use `Anno6.game`: its
`StartSequence` / `OnSequenceEnd` use bare globals `game` (`LOAD_GLOBAL` at `co_code` 24, 40)
and `session` (`LOAD_GLOBAL` at 103). Those globals must be injected into the script's namespace
by the host (`rdgs::CScriptEnginePython`, `0x1451813f8` / `0x145181370`) by a path not traced
here — **OPEN**. That mechanism is about *globals*, not about attributes of `Anno6.GameEvents`,
so it does not bear on the two missing names.

---

##### 7. The exe: what is and is not there

Whole-file scan, 430,808,600 B, case-sensitive unless stated:

- *pattern · ASCII hits · UTF-16LE hits*
- `loadSession` · **6** · 0
- `onMenuOpened` · **0** · 0
- `menuopened` (case-insensitive) · 0 · —
- `onmenuopen` (case-insensitive) · 0 · —
- `onMenu` · 74 (all `ConstructionMenu` / `NavigationMenu` / … — none is an event name) · —

All six `loadSession` hits are substrings of `UnloadSession` / `unloadSession` /
`ActionUnloadSession` identifiers:

- *VA · enclosing string*
- `0x145095a9a` · `UnloadSession` (game-session action name)
- `0x145096142` · `unloadSession` (the Python method, registration literal `0x145096140`)
- `0x1451d5924` · `(Type: {}, GUID: {}, QuestID: {}), CActionUnloadSession`
- `0x1451d593f` · `rdgs::CActionUnloadSession::OnExecute`
- `0x1451d59a0` · `D:\Projects\Anno7\Source\Components\GameSession\Actions\ActionUnloadSession.cpp`
- `0x1452ad660` · `ActionUnloadSession`

A separate capital-L family exists for the C++ action, and is **not** a Python binding:
`LoadSession` `0x1451d55e0`, `ActionLoadSession` `0x1452ad800`, `FirstLoadSession` `0x1452e00f8`,
`rdgs::CActionLoadSession::OnExecute` `0x145101b80`,
`…\Actions\ActionLoadSession.cpp` `0x145101b30`. The Python-visible spelling is lowercase; that
spelling does not exist in the image.

The same scan over every DLL/EXE in `Bin\Win64` (668,152,432 B in total, the exe included)
finds no `onMenuOpened` anywhere and no `loadSession` outside the six substrings in
`Anno1800.exe`.
`python35.dll` is present (CPython 3.5, matching pyc magic 3350) but carries no `Anno6` binding;
as `ENGINE-PYTHON-BRIDGE.md` §1 established, the modules are `PyInit_*` functions in the exe.

---

##### 8. Limits / open

1. **Archive-wide string search not performed.** `maindata` is 93.7 GB in 38 `.rda` files, with
   per-block compression; a raw scan cannot see inside compressed blocks. The claim is therefore
   "the names are absent from the exe and from every shipped script", not "absent from every
   shipped byte". For the decision this is not load-bearing: no registration path in `Anno6`
   reads a name from game data (§6), and the only *alias* install path found uses a fixed
   10-name literal set (§6.3).
2. **No execution.** The script was not run in the game's interpreter; the `AttributeError` is
   predicted from the absence of the attribute in the binding, not observed.
3. **`bench.py` has no shipped source.** Its intent is read from bytecode only.
4. **Benchmark invocation path not established.** No shipped `.py` imports `benchmark`; whether a
   developer console command can run `benchmark/test1.py` by path (`rdgs::CScriptEnginePython::
   RunScriptFile`, `0x145181370`) was not traced. This does not change the outcome — the script
   fails on its first `loadSession` access either way.
5. **`.pyc` mtime is a compile-time stamp**, not a build id; the staleness claim rests on the
   binding surface, not the timestamp.

---

##### 9. Reproducing

New tool (checked in, reads the archive through the project's own reader):

```
dotnet build tools\annore\shipped\PyNameScan\PyNameScan.csproj -c Release
PyNameScan <gameFolder> <out.tsv> [--list <paths.txt>] [--extract <dir>] [--patterns a,b,c]
```

The run behind §3/§4:

```
PyNameScan "C:\Program Files (x86)\Steam\steamapps\common\Anno 1800" py-name-scan.tsv `
           --list py-paths.txt --patterns "loadSession,onMenuOpened,onSessionLoaded,unloadSession,GameEvents,Anno6"
```

prints `py files 2185  pyc files 2151  py bytes 30,575,715  pyc bytes 27,262,390`.

Scratch decoders (not part of the repository, under `%TEMP%\opencode\pynames\`):
`marshal35.py` (3.5 marshal reader), `dis35.py` (variable-length 3.5 bytecode), `pe.py`
(section/VA map), `pdata.py` (`.pdata` extents), `disasm.py`, `rdx_scan.py` (name-argument
instrumentation).

Re-check the exe in one command:

```
python pe.py Anno1800.exe loadSession onMenuOpened
```

expects `6 hit(s)` (all inside `*UnloadSession*`) and `0 hit(s)`.

##### 10. The 10 lowercase aliases (resolved 2026-11-08)

`FUN_1415f1c00` (`0x1415f1c00`) sets each class object on the module twice: once under the
capitalized name and once under its lowercase mirror, through the attribute setter at
`0x5e50a72`. Each pair uses the same object pointer; the pattern at `0x1415f1c00` is
`setattr(module, "Console", obj)` followed by `setattr(module, "console", obj)`.

- *alias · string · target · string*
- `console` · `0x1450c9020` · `Console` · `0x14506ccb0`
- `debug` · `0x1450657e0` · `Debug` · `0x145059280`
- `game` · `0x14506c928` · `Game` · `0x145052cc0`
- `gameevents` · `0x145181338` · `GameEvents` · `0x145181218`
- `logger` · `0x145094684` · `Logger` · `0x14509463c`
- `net` · `0x14509d638` · `Net` · `0x1451812c4`
- `render` · `0x14507c300` · `Render` · `0x145052d04`
- `session` · `0x145096350` · `Session` · `0x1450be680`
- `ui` · `0x145095800` · `UI` · `0x145053030`
- `utils` · `0x145181344` · `Utils` · `0x145181270`

Data: `engine-python-aliases.tsv`. These are aliases of existing objects, not new registrations;
they do not change the 13,285-row surface, they add the second spelling.

### 17.2 Naming the obfuscated RTTI classes (`engine/ENGINE-VTABLE-NAMES.md`, 2026-11-08)

The RTTI class names in this binary are four-letter codes (`.?AVZED`), but a vtable's slots
point at real functions, and many of those functions carry an engine log-string name of the form
`namespace::Class::Method`. The owner of the most named slots is therefore a candidate name for
the class behind the code.

This is the bridge between `engine-vtables.tsv` and `engine-tree.tsv`. It names structure; it
does not rename the binary.

##### Counts

- *item · value*
- vtables holding at least one named slot · **237**
- of which one owner has 2+ votes · **49**
- single-vote candidates · 188

##### Classes with 2+ matching slots (strong)

- *class code · vtable · slots · named · semantic name · votes*
- `VIS` · `0x145149380` · 26 · 7 · `rdgs::CLogisticNode` · 7/7
- `RSN` · `0x14514bdb0` · 26 · 7 · `rdgs::CLogisticNode` · 7/7
- `SQR` · `0x14510a298` · 11 · 6 · `rdgs::CEventRouter` · 6/6
- `RSY` · `0x1450f4048` · 36 · 4 · `rdgs::CLogisticNode` · 4/4
- `SJQ` · `0x145106cc0` · 36 · 4 · `rdgs::CLogisticNode` · 4/4
- `VIS` · `0x145149258` · 36 · 4 · `rdgs::CLogisticNode` · 4/4
- `RSO` · `0x14514b960` · 36 · 4 · `rdgs::CLogisticNode` · 4/4
- `RSN` · `0x14514bc88` · 36 · 4 · `rdgs::CLogisticNode` · 4/4
- `SJV` · `0x14514bff0` · 36 · 4 · `rdgs::CLogisticNode` · 4/4
- `EAQ` · `0x14514b7c0` · 6 · 3 · `rdgs::CTrain` · 3/3
- `ZFP` · `0x1451f3b70` · 31 · 3 · `rd3d::CDevice3D12` · 3/3
- `VHU` · `0x1451484d8` · 52 · 4 · `rdgs::CPropertyMonument` · 2/4
- `SJV` · `0x14514c118` · 26 · 4 · `rdgs::CLogisticNode` · 2/4
- `SEV` · `0x145104c80` · 32 · 3 · `rdgs::IIncident` · 2/3
- `BAEM` · `0x1452a0610` · 21 · 3 · `CBloombergInterface` · 2/3
- `` · `0x1454a1598` · 8 · 3 · `ConnectionManager::FileConnection` · 2/3
- `RFB` · `0x1450ebe18` · 70 · 2 · `rdgs::CCameraSequenceManager` · 2/2
- `RHV` · `0x1450ec620` · 54 · 2 · `rdgs::CAIUnitManager` · 2/2
- `RTN` · `0x1450ee7e0` · 12 · 2 · `rdgs::CTriggerDescription` · 2/2
- `RVR` · `0x1450f3ab8` · 46 · 2 · `rdgs::CMetaGameObjectManager` · 2/2
- `RSY` · `0x1450f3f18` · 37 · 2 · `rdgs::CLogisticNode` · 2/2
- `RTV` · `0x1450fb4a8` · 12 · 2 · `rdgs::CTriggerDescription` · 2/2
- `RYH` · `0x1450fb510` · 12 · 2 · `rdgs::CTriggerDescription` · 2/2
- `SEW` · `0x145104950` · 32 · 2 · `rdgs::IIncident` · 2/2
- `SEM` · `0x145104b78` · 32 · 2 · `rdgs::IIncident` · 2/2
- `SEU` · `0x145104d88` · 32 · 2 · `rdgs::IIncident` · 2/2
- `SEN` · `0x145104e90` · 32 · 2 · `rdgs::IIncident` · 2/2
- `SJQ` · `0x145106be8` · 26 · 2 · `rdgs::CLogisticNode` · 2/2
- `TZJ` · `0x145115ac8` · 36 · 2 · `rdgs::CPropertyResidence7` · 2/2
- `TZF` · `0x1451180d8` · 52 · 2 · `rdgs::CPropertyFactory7` · 2/2
- `CZG` · `0x145122638` · 52 · 2 · `rdgs::CPropertyFactory7` · 2/2
- `VIS` · `0x145149130` · 36 · 2 · `rdgs::CLogisticNode` · 2/2
- `VIF` · `0x145149a10` · 27 · 2 · `rdgs::CPropertyIncidentResolver` · 2/2
- `EAP` · `0x14514b7f8` · 6 · 2 · `rdgs::CTransporter` · 2/2
- `RSO` · `0x14514b830` · 37 · 2 · `rdgs::CLogisticNode` · 2/2
- `RSN` · `0x14514bb60` · 36 · 2 · `rdgs::CLogisticNode` · 2/2
- `SJV` · `0x14514be90` · 43 · 2 · `rdgs::CLogisticNode` · 2/2
- `ZDX` · `0x1451ec688` · 31 · 2 · `rd3d::CDevice3D` · 2/2
- `ZHY` · `0x1451f2af8` · 5 · 2 · `rd3d::CGUIFontWin` · 2/2
- `ZFT` · `0x1451f32b0` · 9 · 2 · `rd3d::CPermanentGPUDescriptorPool12` · 2/2
- `ZFM` · `0x1451f34e0` · 30 · 2 · `rd3d::CCommandManager12` · 2/2
- `ZFN` · `0x1451f3d10` · 82 · 2 · `rd3d::CTransientGPUDescriptorPool12` · 2/2
- `ZJA` · `0x1451f5210` · 31 · 2 · `rd3d::CDevice3D11` · 2/2
- `ZRC` · `0x1452069c0` · 29 · 2 · `nu::CNuggetsAPIImpl` · 2/2
- `BRCL` · `0x145499dd0` · 3 · 2 · `CAkIOHookBlockingImpl` · 2/2
- `BREY` · `0x14549cdd8` · 7 · 2 · `MarkerVariableLengthWriter` · 2/2
- `BREZ` · `0x14549ce18` · 5 · 2 · `HttpVariableLengthWriter` · 2/2
- `BRHZ` · `0x1454a1128` · 6 · 2 · `CrashAnalyser` · 2/2
- `BRIP` · `0x1454a3810` · 7 · 2 · `MarkerVariableLengthWriter` · 2/2

Single-vote candidates are in `engine-vtable-names.tsv` but are not listed here: an inherited
base slot alone cannot identify the class.

##### Worked examples

- `. ?AVZFP` at `0x1451f3b70` (31 slots) has three named slots, all `rd3d::CDevice3D12` - the
  D3D12 device class.
- `. ?AVSQR` at `0x14510a298` has six named slots, all `rdgs::CEventRouter`, so the class is an
  event-router implementation.
- `. ?AVVIS` / `. ?AVRSN` logistic-node vtables have 7/7 `rdgs::CLogisticNode` slots.

##### Limits

- A vtable contains its base classes' slots too, so the majority owner can be a base class when
  the derived class overrides little. The vote count is printed for exactly this reason.
- The mapping is evidence from named virtuals, not from a symbol table. The code remains the
  stable identifier; use the name as an annotation.
- 175 of the 237 bridges are single-vote and should be treated as candidates.

##### Files

- `engine-vtable-names.tsv` - every bridge: `class_code, vtable, slots, named_slots, semantic_name, owner_votes, evidence`.

### 17.3 Names applied in `Anno1800.exe.bndb` (`RE-NAMES.md`, 2026-11-09)

User symbols written into the database and read back with `bn_function_info`.

Valid **only** for the 1800 database loaded from
`C:\Program Files (x86)\Steam\steamapps\common\Anno 1800\Bin\Win64\Anno1800.exe`
(image `0x140000000`–`0x15a056920`, entry `0x159a40020`). These addresses must not be used in the
Anno 117 database, and vice versa — the two games share the algorithm but not the layout.

- *address · name · evidence*
- `0x140076d80` · `rda_header_read` · `(*(*arg1 + 0x18))(arg2, &arg1[0x13], 0x318) == 0x318`, then compares `"Resource File V2.2"` (C++ `std::string` path); on success `arg1[0x80] = arg1[0x75]`. Matches the 117 reader's shape exactly, with the flag at `0x80` instead of `0x7d`.
- `0x14007fd40` · `rda_header_write` · `xor edx,edx; mov r8d,0x318; lea rcx,[rbp-0x3c0]; call memset`, then `lea r9,[rel data_145050360] {"Resource File V2.2"}` into an assign helper — i.e. zero 792 bytes and stamp the magic, exactly like the 117 writer
- `0x145050360` · `rda_magic_v22` · bytes `52 65 73 6f 75 72 63 65 20 46 69 6c 65 20 56 32 2e 32` = `Resource File V2.2` (read back from the database)
- `0x140076ea0` · `rda_read_descriptor` · `0x140076ee2 mov r8d, 0x20` then `0x140076eeb call qword [rax+0x18]` with `rdx = this+0x3c0`; next position taken from `[+0x3d8]` (record `+0x18`). Same construction as the 117 `rda_read_descriptor`; verified in the local disassembly.

##### Archive open path — candidate, not established

`0x14007e480` has exactly **one** direct relationship to the 1800 header reader and also reaches
`rdsdk::CCryptUtils::SignResourceFile`, so its direction (open vs save) is **not established**. It is
deliberately left unnamed. The caller-side chain from the file-level scan —
`0x1400e0db0` (CheckFileIntegrity) → `0x1400813a0` (mount) → `0x140080500` → `0x14007e480` — is a
hypothesis, not a finding.

##### Tool caveat worth keeping

`tools\annore\pe_vtable.py` will happily dump a region that is **not** a vtable. For
`0x140076d80` / `0x14007e480` the dumped table was `.pdata`: proof is
`(0x19a56af4 − 0x19a52000) / 12 = 1599` exactly, i.e. `RUNTIME_FUNCTION` entry 1599. The same
explanation covers the mixed table dumped earlier around `0x157737914` on the 117 side. Check the
stride before believing a dump: 12 bytes of `{Begin, End, UnwindInfo}` is `.pdata`; 4-byte RVAs in a
data section is a relative vtable.

The archive-class vtable reported by the file-level scan is `0x145050388` (stored by the constructor
`0x140076290`), with `+0x18` = read and `+0x48` = signing — **reported, not re-verified here**.

##### Pinned cross references

Pinned tabs open in the 1800 database (`x`): `0x140076d80` reader · `0x14007fd40` writer ·
`0x145050360` magic. Saved afterwards so they persist with the view state.

##### Deliberately not named

- `0x14007e480` — contains `strncmp(buf, "Resource File V2.2", n)` guarded by `cmp rbx, 0x104`.
  It is a magic comparison, but the meaning of the `0x104` (260) bound is not established, so it gets
  no name until that is understood. Naming it "reader" would repeat the mistake corrected in the 117
  notes.

##### References, computed from the file bytes

`tools\annore\pe_refs.py` on the shipped 1800 executable:

```
target 0x145050360: 3 references
  lea 0x140076df8   (inside rda_header_read   0x140076d80)
  lea 0x14007e8fb   (inside 0x14007e480, the unnamed strncmp check)
  lea 0x140080124   (inside rda_header_write  0x14007fd40)
```

Same method as for 117: decode `REX 8D/8B modrm disp32` over the executable sections and compare
`next_instruction + disp` with the target — independent of any xref database.

## C. Corrections

| # | older claim | newer claim | evidence that decided | dates |
|---|---|---|---|---|
| C1 | `FUN_1411763e0` is "the `rd3d.data` header reader" (`island/ISLAND-READER-CHAIN.md`) | blob hand-off into a render job; header read by `0x141dd6890` → `0x141c72510` | only call `0x141176358`; no field read (§4.0) | → 2026-11-07 |
| C2 | `Terrain/Version` absent defaults to 2; only a present different value rejects | required, exactly 2; absent → 0 → abort | `0x141dd6b68 XOR R13D,R13D`; `0x141dd6ecb/ee3/ef0`; `0x141dd6f79`/`0x141dd6f7d` → `0x141dd7c2b` | 2026-11-07 |
| C3 | `MaterialIDBlockSize` default 0 | 4 | `0x141c72ad3 MOV R9D,4` | 2026-11-07 |
| C4 | `MaxMeshLevel` absent (no default) | default 8, omitted on disk (0/100 present) | `0x141c72b70 MOV R9D,8`; writer omit rule `0x14009982c` | 2026-11-07/08 |
| C5 | `LevelSizeX/Z` accessor `FUN_1400997c0` | `FUN_140099720` (`0x140099780 CMP [rax],4`) | `0x141de1992`, `0x141de19a8` | 2026-11-07 |
| C6 | viewer reads `MapSource`/`SourceMap` as if engine fields | not engine fields: 0 ASCII / 0 UTF-16 occurrences in the image; but the **data** carries `MapSource/SourceMap` on 301/301 `.a7minfo` | whole-image scan (RULES §0) vs `BundleCensus --info` (§9.3) | 2026-11-07 / 11-10 |
| C7 | `.a7minfo` `MapSize` = `128 128` on `moderate_3rdparty06_01`, i.e. present (DECODED-ISLANDS §10 via FileDBReader + `IslandFormats-46.182\a7minfo.xml`; `IslandCatalog.cs:16-20`) | `MapSize` present on **0/301** `.a7minfo` as read by the project's own FileDB reader | `BundleCensus --info` 301 documents, 12 fields (§9.3); engine reads an 8-byte `MapSize` (`0x14025d4e2`) and falls back to 1024×1024 (`0x1407328d7`) | 2026-11-07 vs 2026-11-10. **Unresolved which decode is right**: the two decoders disagree; kept as OPEN O19 |
| C8 | `Rotation90` int32 (`READER-ISLAND-XPATHS.md:95`) | 1-byte field (type tag 1), default 4 | `0x140099a01`, `0x140099a0a`, `0x141177d4d mov r9b, 4` | 2026-11-08 |
| C9 | `CEngineSettings` `+0x91` selects "the binary config path" and XML leaves stale squares (`engine/ENGINE-GRAPHICS-SETTINGS.md` §4) | `+0x91` is read/write direction; squares recomputed on every load | `FUN_140090960` branches; `0x141c723d5` | 2026-11-07 |
| C10 | 3 data references to `RegisterPass` (`ENGINE-PASS-INVENTORY.md:539`, `ENGINE-PRIORITY.md:100`) | 2 (`0x159b2b8b4` is `.pdata` entry #74,255) | `RUNTIME_FUNCTION` structure | 2026-11-07 |
| C11 | `FUN_141ddc8f0` is a `.tmc` page path user (loader) | it is the releaser on island destroy; requester is `FUN_141dde030` | instructions (§7.2) | 2026-11-24 |
| C12 | `guid` per-field exe read not found → INFERRED | CONFIRMED for `Objects/None/GUID` (`0x140ab2018 CALL 0x140099720`); AreaManagerData `guid` stays INFERRED | the int readers were outside the first scan | 2026-11-24 |
| C13 | loader should follow only `*FileName` + `*_ENABLED`-gated `c*Tex` | not adopted: 3,948 `.prp` materials name `cPropDiffuseTex` without the flag; rule would drop `cHeightMap`, `cSeparateAOTex`, … | population census (§7.1) | 2026-11-24 |
| C14 | "the meshes are empty" (one file read) | L0/L1 placeholders, L2 852/1024 filled | 26 files of `moderate_3rdparty06_01`; viewer log 852 | 2026-11-07 |
| C15 | "4 texel/WS" engine albedo density | that is L7; L2 is 128 texel/WS | `TERRAIN_BAKED_TEX_SIZE = 512` per node | 2026-11-07 |
| C16 | DDS pixel format at offset 80 | offset 76 (magic 4 + header 72) | re-run of the study | 2026-11-07 |
| C17 | `.ctt` decode failures from command-line length / MAX_PATH | the `_CTT` wrapper (8 bytes) must be stripped | byte measurement; engine `0x141dcf963` | 2026-11-07 |
| C18 | viewer reads `RiverGrid`/`WorldManager/Water` (XPATHS §4) | parsed only, no consumer | `IslandWater.cs:38-53` (§8.2) | 2026-11-24 |
| C19 | reader reads only `GameObject` | walks every container (`EditorObject` carries the water paths) | `GameDataTree.cs:93-97` | 2026-11-10 |
| C20 | `ObjectLabels`, `TerrainSettings`, `NuggetsMasks`, `Regions`, `Nuggets` are `gamedata.data` documents (task statement) | not tags of `gamedata.data`; they are `.a7minfo` `VersionList` document-type names | byte scan (§2.7) + decoded `.a7minfo` (§14.2) | 2026-11-07 |
| C21 | DECODED-ISLANDS: `MaterialIDBlockSize=2` on the seven islands | data value 2 on those seven; engine default 4 applies only when absent — no conflict, recorded so the two numbers are not confused | §5.2 | 2026-11-07/08 |

## O. Open

| # | item | state | what was tried (source) |
|---|---|---|---|
| O1 | island root serializer = `vtable[0xa8]` of `*(TLS_app+0x208)` | UNKNOWN | decompiled `FUN_14088f4e0`; xref `"GameSessionManager"` (only `FUN_14072dc00`, `FUN_14097ae20` script VM, `FUN_1402a4d80` factory); vtable at the only data xref of `FUN_14072dc00` (`0x159a92fec`) is 4-byte RVAs, ambiguous, not used (READER-GAMEDATA §10) |
| O2 | `PropGrid+0x30/+0x38/+0x40` third vector | UNKNOWN | neither `FUN_141efe3b0` nor `FUN_141f1f460` touches it |
| O3 | `ObjectGroup` body `FUN_140c36140` | UNKNOWN | writer not decompiled |
| O4 | document owning `Regions` (`FUN_142182ea0`, `FUN_142307040`, `FUN_14434c660`, `FUN_1584cf140`) | UNKNOWN | reader proven, file not |
| O5 | PropGrid consumer walking `session+0x220` (filled `0x141efe770`) | UNKNOWN | only `FUN_141f05280`, `FUN_141f03c00`, `FUN_141f07da0` identified by strings |
| O6 | `NuggetsMasks`, `ObjectLabels`, `TerrainSettings` | NOT FOUND | ASCII scan of 403,488,768 bytes of initialised blocks + both data files; immediates-built names would not be caught, but the tag would then also be absent from data, which it is |
| O7 | settings `+0x48` (island `+0xec`) | UNKNOWN | never touched by `FUN_141c72510`; no guess |
| O8 | addresses of the `HasMeshArray`/`MinYArray`/`MaxYArray` calls in `FUN_141de0c00` | not captured | mapping from corpus 309645–309647 only |
| O9 | document served by `FUN_141dde390` (per-node `HasMesh`) | not established | callers `0x141e1fc8c`/`0x141e1fcc2` in `FUN_141e1fc60` not followed |
| O10 | `FUN_14072f8c0` (top of the blob hand-off) | not identified | not the island loader; called from three `0x14072xxxx` session/resource functions (AGENTS.md) |
| O11 | does `thunk_FUN_14f8ebe50` re-parse `rd3d.data`? | UNKNOWN | thunk into `0x14f8…`, not decompiled — the one remaining route to a second header reader |
| O12 | `thunk_FUN_14f8ed6a0` / `FUN_1400927b0` internals | INFERRED ("fetch member by name") | not decompiled |
| O13 | `Terrain/Flags` (`+0x4c`) consumer and bit meaning (values 5/9/10 on 3 islands) | UNKNOWN | read proven `0x141c72bee`; no consumer in reader/level/page path |
| O14 | `Rotation90` = 4 semantics | not established | 4 is default, outside 0..3 data |
| O15 | `MaxMeshLevel` absent on all 301 | 0/100 measured; 301 rests on the port audit `18-PORT-RULES.md:340` + omit rule | name scan stopped at 100 |
| O16 | short block-map payloads | not proven | count forced to w·h without length check (`0x141e277f6`/`0x141e27fa7`) |
| O17 | `UnitScale = 0` guard elsewhere | not excluded | none among `+0xb0` hits in `0x141dc0000–0x141e40000` |
| O18 | stored `-999` in shipped `MinYArray`/`MaxYArray` | not scanned | engine substitution path exists |
| O19 | `.a7minfo` `MapSize`: FileDBReader decode prints `128 128`, project reader finds 0/301 | OPEN | §C7; resolve by decoding one `.a7minfo` with both readers and comparing the tag table |
| O20 | `TintsMap` vs `TintMapLevels/BaseTextureData` | UNKNOWN | same size, same leading values on one island |
| O21 | `HasMeshArray` bit order; `Levels/None` order = LOD index | consistent, not proven | 300/301 and 301/301 checks; no instruction read |
| O22 | Bezier `d` / `u0` meaning; whether 1800 recomputes tangents (117: `0x142c907a0` → `0x14227e570`) | UNKNOWN | no 1800 consumer found |
| O23 | `SlushMap` four-word semantics; `ObjectMetaInfo/SlotObjects` binding | UNKNOWN | profile declares 4 words for provenance only |
| O24 | `mapimage.png`, `activemapimage.png` derivation | NOT FOUND | only `/gamemapimage.png` literal exists |
| O25 | object fields `SequenceData`, `DyeColor`, `Mesh/Flags/flags`, `QuestObject`, `ParticipantID` engine read sites | NOT FOUND | §8.2 ranked list; `Mesh/Conditions` and `CurrentSequenceID` now traced (§11) |
| O26 | gameplay condition bits after creation, BONELINK pose, one-shot `.rdp` trigger, `DAYNIGHT_TRANSFORM` | NOT FOUND | producers `0x140ad76c0`/`0x140ad7b60` not followed |
| O27 | `AreaIDs/val` second int; session `HeightMap` unit | not established | every cell `(2, 0)` |
| O28 | 117 `ShaderType` → effect mapping (Anno 117) | OPEN | → `docs/anno117/` |

## N. Not carried

Tokens the coverage gate flags that are dropped on purpose, grouped by source and reason.

| source | reason | tokens |
|---|---|---|
| `ANNO1800-ISLAND-DATA-COVERAGE-2026-11-24.md` | spelling/formatting variant of a fact carried in the section named in §0 (sub-path, offset list, quoted call text), or a tooling/doc path that the section links under its new name | `.rdp/.brp/.bfg/.ifo/.sp` `docs/anno1800/readers/reader-gamedata.md` `docs/anno1800/readers/reader-island-xpaths.md` `docs/audit/reader-reach-2026-11-11.md` `docs/audit/reader-unread-2026-11-10.md` `instances/none/{index,position,rotation,scale,color,adaptterrainheight}` `objects/birdflock` `objects/feedbackcontroller/*` `objects/mesh/dyecolor` `objects/mesh/flags/flags` `objects/mesh/sequencedata/currentsequenceid` `objects/participantid/id` `objects/questobject/objectwasvisible` `terrain/gritmapwidth/height` `tintmaplevels/allnormalmaplevels` |
| `ANNO1800-PLACEMENT-GATES-2026-11-26.md` | spelling/formatting variant of a fact carried in the section named in §0 (sub-path, offset list, quoted call text), or a tooling/doc path that the section links under its new name | `3rd_party_05_fountain_01` `animation_transform` `colony02_3rdparty10_01-userview-*` `color_transform` `distancescale_transform` `r8=[comp+0x10]` `r9=[comp+0x14]` `docs/evidence/1800/screens-2026-11-26/thirdparty/*-close-{before,after-state}.png` `startinvisible` `visibility_transform` |
| `CONTENT-LAYERS.md` | path spellings and script API names (`session.*` etc.); the facts are in §10.2 in condensed spelling | `<island>.a7m\\|_gamedata/<island>/*.ctt` `<island>.a7m\\|_gamedata/<island>/*.tmc` `<island>.a7m\\|gamedata.data` `<island>.a7m\\|rd3d.data` `@action` `@condition` `@delay(ms)` `camera.xml` `data\graphics\**\*.cfg` `data\shaders\**` `delay` `export\main\asset\assets.xml` `export\main\asset\properties.xml` `flow/*` `game.*` `meta_background_camera.a6cam` `render.*` `session.*` `site-packages` `sys.stdout` `system.*` `system/*` `tick()` `ts.*` |
| `DECODED-ISLANDS-STUDY.md` | spelling/formatting variant of a fact carried in the section named in §0 (sub-path, offset list, quoted call text), or a tooling/doc path that the section links under its new name | `centre` `filedbreader-3.0.3/filedbreader/filedbreader.exe` `filedbreader-3.0.3/filedbreader/fileformats/*.xml` `islandformats-46.182/*.xml` `meshes/0/*` `meshes/0/0x0.xml` `meshes/1/*` `meshes/3/0x0.xml` `meshes/4/0x0.xml` `meshes/5/0x0.xml` `meshes/6/0x0.xml` `meshes/7/0x0.xml` `rdaconsole-1.2/build/rdaconsole.exe` `reference/decoded/native-islands/data/` `tintatlas.build` `viewerapp` `zipfile` |
| `ENGINE-IMPLICIT-LOADS-2026-11-24.md` | spelling/formatting variant of a fact carried in the section named in §0 (sub-path, offset list, quoted call text), or a tooling/doc path that the section links under its new name | `0x141177b00` `0x141ddc8f0` `0x141dde030` `docs/anno1800/readers/anno1800-engine-file-loaders-2026-11-24.md` |
| `ENGINE-REFERENCE-FIELDS-2026-11-24.md` | spelling/formatting variant of a fact carried in the section named in §0 (sub-path, offset list, quoted call text), or a tooling/doc path that the section links under its new name | `&unk_1451ec87c` `0x141cd51d0` `0x141cd5d10` `0x141e0ed00` `0x141e162e0` `cmodel*` `cmodel*tex` `config/lowpolydata/texturesets/none/glosstexfilename` `config/lowpolydata/texturesets/none/metaltexfilename` `cprop*` `cprop*tex` `cpropmetallictex` `…/groundobjects/…/filename` `…eb7` `…ec8` `…ee8` `…f17` `…f28` `…f48` `…f78` `…f89` `…fa9` |
| `ISLAND-DATA-AUDIT.md` | generated per-island index (§1) and value-domain samples beyond the first three per path, plus §4 optional-path duplicates — summarised in §12; counts/paths carried there | -0.041987 -0.106702 -0.351517 -0.432237 -0.45202 -0.469633 -0.47597 -0.567103 -0.593648 -0.605855 -0.611385 -0.628984 -0.707107 -0.780503 -0.791333 -0.816706 -0.882862 -0.935239 -3.623865 -3.928283 -4.226291 -4.287175 -4.600137 -41.15213 0.154125 0.475 0.48 0.52 0.603478 0.678788 0.75563 0.777418 0.849302 0.851138 0.879462 0.882906 0.892008 0.934311 0.939915 0.960447 0.963649 0.966184 1.004489 1.024722 1.106719 10.46056 10.4876 10.49219 114.0977 121.3558 136.0865 158.2822 159.8527 16.53245 163.5049 168.3224 17.09768 17.11456 170.0948 172.3026 177.5369 177.985 181.6996 185.3342 185.4539 189.927 190.3441 2.319581 2.605215 2.731874 203.4321 231.8544 285.8044 35.34265 38.63237 4.58518 41.99308 43.52639 47.79153 5.061808 5.367355 5.945624 50.26898 51.06236 51.74786 52.18568 52.22036 53.43375 58.83088 59.85683 6.036687 6.757925 61.96466 70.32135 78.11763 82.31161 84.38682 99.71284 1044474912 1056125747 1056293519 1056964614 1057300147 1057300153 1060898400 1062463808 1062824929 1062855718 1062893280 1063388700 10675 1072814992 1074224584 1075082244 1076280281 1076811527 10773 10816 1099483151 1108172511 1109034893 1109915881 1112085359 1114329809 11145 1114598756 11156 1116513416 1118085003 1118357005 1120365818 11294 11308 11434 11447 11637 11692 1179648 12118 12198 12296 12349 12406 12449 12567 12573 12801 12990 13147 13227 1322849927492 1322849927500 1322849927572 1322849927588 1322849927596 13547 13586 13592 1408749273492 1413044240693 14164 14228 14571 14652 1471 1479 14798 15105 1532 1548 1550483193936 15866 15914 15946 1597 16039 161484 16162 1618 1645 1657 16660 16661 16668 16842753 16851 16905 1702 17112 17213 17294 17353 17400 17407 17514 17605 17737 1778116460628 17954 17980 18193 18487 1872 19024 19263 19727 1975 19995 20098 20220 20485 20694 2093 20950 21207 21318 2139 21508 21553 21614 21626 2163 21742 21945 22002 2211908157546 2218 2242 22525 2262 22650 2327 2365 2380 24032 2413 24136 2417 24789 25961 26022 2644 2651 268436464 268436465 274877907008 2749 2764 27958 2796 2807 28366 2850 285213673 2966 29713 29951 3022 3039 3072 3181 3195314000 3199974336 3212836864 3213186388 3213204464 3214864112 3215073824 3221714808 32424 3297 3298534884096 3306 33438 3345 33683 3374 33950 3566 36448 3658 3754440 3784 37871 3969 3986 3991 4011 4409937730430368336 4453601538312596512 4512140001239874496 4515079670173287496 4566047213826657484 4582728179614680496 4583300473274114592 4602006464596675424 4616263834022322720 4616540365481003504 4668705908707312712 4718592 4724738 4735450207293293640 4741225046351253048 4815210842364482528 4845 5340 549755814016 5649 5712 62306 65537 66088 70192 7037 7310575239084404557 73728 7563 7646 7825 8195 824633721024 88268 9092 9165 9210951949212450414 9214329648932978336 9214329648932978351 9216581448746663571 9216581448746663572 9216616628823785106 9216616628823785107 9216616628823785108 9216616628823785109 9216616628823785110 9216616633118752743 9217742533025595238 9217742533025595336 9437184 `colony01_d_06` `colony01_d_08` `colony01_d_09` `colony01_d_10` `colony01_d_11` `colony01_d_12` `colony01_d_13` `colony01_d_14` `colony01_d_15` `colony01_d_16` `colony01_d_17` `colony01_d_18` `colony01_d_19` `colony01_d_20` `colony01_dggj_01` `colony01_dggj_04` `colony01_dggj_06` `colony01_dggj_08` `colony01_dggj_09` `colony01_dggj_10` `colony01_dggj_11` `colony01_l_01_river_01` `colony01_l_02_river_01` `colony01_l_03_river_01` `colony01_l_04` `colony01_l_04_river_01` `colony01_l_05_river_01` `colony01_l_06` `colony01_l_06_river_01` `colony01_l_07` `colony01_l_07_river_01` `colony01_l_08` `colony01_l_08_river_01` `colony01_m_01_river_01` `colony01_m_02_river_01` `colony01_m_03_river_01` `colony01_m_04` `colony01_m_04_river_01` `colony01_m_05` `colony01_m_05_river_01` `colony01_m_07` `colony01_m_07_river_01` `colony01_m_08` `colony01_m_08_river_01` `colony01_m_09` `colony01_m_09_river_01` `colony01_m_10` `colony01_m_10_river_01` `colony01_s_04` `colony01_s_05` `colony01_s_06` `colony01_s_07` `colony02_d_01` `colony02_d_02` `colony02_d_03` `colony02_d_04` `colony02_d_05` `colony02_d_06` `colony02_d_07` `colony02_d_08` `colony02_d_09` `colony02_d_10` `colony02_l_03` `colony02_l_05` `colony02_l_06` `colony02_m_02` `colony02_m_04` `colony02_m_05` `colony02_m_09` `colony02_s_01` `colony02_s_02` `colony02_s_03` `colony02_settlement_01` `colony03_a01_02` `colony03_a01_02_mp` `colony03_a01_03` `colony03_a01_04` `colony03_a01_05` `colony03_a01_06` `colony03_a01_07` `colony03_a02_01` `colony03_a02_04` `data/dlc03/config/engine/material_sets/a` `data/graphics/props/furniture/table_01.p` `data/graphics/props/lamps/electric_lamp_` `data/graphics/props/lamps/lantern_02.prp` `data/graphics/props/storage/ammo_crate_0` `data/graphics/props/storage/artillery_sh` `hub_island_02` `moderate_battlesite_02` `moderate_battlesite_03` `moderate_d_03` `moderate_d_05` `moderate_d_06` `moderate_d_07` `moderate_d_08` `moderate_d_09` `moderate_d_10` `moderate_d_11` `moderate_d_12` `moderate_d_13` `moderate_d_14` `moderate_d_15` `moderate_dst_01` `moderate_dst_02` `moderate_dst_03` `moderate_dst_04` `moderate_dst_05` `moderate_dst_06` `moderate_dst_07` `moderate_dst_11` `moderate_encounter_01` `moderate_l_02` `moderate_l_02_river_01` `moderate_l_03` `moderate_l_03_river_01` `moderate_l_04` `moderate_l_04_river_01` `moderate_l_05` `moderate_l_05_river_01` `moderate_l_06` `moderate_l_06_river_01` `moderate_l_08` `moderate_l_08_river_01` `moderate_l_09` `moderate_l_09_river_01` `moderate_l_10` `moderate_l_10_river_01` `moderate_l_11` `moderate_l_11_river_01` `moderate_l_12` `moderate_l_12_river_01` `moderate_l_13` `moderate_l_13_river_01` `moderate_l_14` `moderate_l_14_river_01` `moderate_m_01` `moderate_m_01_river_01` `moderate_m_02` `moderate_m_02_river_01` `moderate_m_03` `moderate_m_03_river_01` `moderate_m_04` `moderate_m_04_river_01` `moderate_m_05` `moderate_m_05_river_01` `moderate_m_06` `moderate_m_06_river_01` `moderate_m_07` `moderate_m_07_river_01` `moderate_m_08` `moderate_m_08_river_01` `moderate_s_02` `moderate_s_03` `moderate_s_06` `moderate_s_08` `moderate_s_10` `moderate_strandedsailor_01` `scenario02_d_01` `scenario02_d_02` `scenario02_d_03` `scenario02_d_05` `scenario02_d_06` `scenario02_d_07` `scenario02_d_08` `scenario02_d_09` `scenario02_d_10` `scenario02_d_11` `scenario03_3rdparty04_01` `scenario03_d_01` `scenario03_d_01_aa` `scenario03_d_02` `scenario03_d_02_aa` `scenario03_d_03` `scenario03_d_04` `scenario03_d_04_aa` `scenario03_d_05` `scenario03_d_09` `scenario03_d_10` `scenario03_d_11` `scenario03_d_12` `scenario03_d_12_aa` `scenario03_d_13` `scenario03_d_14` `scenario03_d_15` `scenario03_d_16` `scenario03_d_17` `scenario03_d_17_aa` `scenario03_d_18` `scenario03_d_19` `scenario03_d_20` `scenario03_d_20_aa` `scenario03_l_04` `scenario03_m_01` `scenario03_m_01_river_01` `scenario03_s_04` `scenario03_storyisland_01` `scenario03_storyisland_02` `scenario03_storyisland_03` `scenario03_storyisland_04` `scenario03_storyisland_05` `sl111_crackingthecode_marker1` `sl111_crackingthecode_marker2` |
| `ISLAND-OVERWRITES.md` | spelling/formatting variant of a fact carried in the section named in §0 (sub-path, offset list, quoted call text), or a tooling/doc path that the section links under its new name | `adjusttoterrainheight` `instance.position.y` `viewer/dx12viewer.cs` |
| `ISLAND-REFS-2026-11-07.md` | spelling/formatting variant of a fact carried in the section named in §0 (sub-path, offset list, quoted call text), or a tooling/doc path that the section links under its new name | `\|rd3d.data` |
| `READER-BUNDLE-2026-11-10.md` | spelling/formatting variant of a fact carried in the section named in §0 (sub-path, offset list, quoted call text), or a tooling/doc path that the section links under its new name | gamedatatree.cs:90-92 islandplacementassets.cs:482 islandsceneloader.cs:160-161 islandsceneloader.cs:173 islandsceneloader.cs:673-693 21800 `--names` `//*[not(self::flags)]/map` `<name>river</name>` `<template>bezierpath</template>` `<template>coastline</template>` `<template>lake</template>` `<template>river</template>` `<template>workareaslot</template>` `activemapgrid/y` `bezier-path-children.tsv` `bezier-point-signatures.tsv` `bezier-point-tags.tsv` `entry.mapsizex/mapsizey` `gamedatatree.cs:90-92` `gameprofiles.cs:23,58-63` `instances/none/*` `islandplacementassets.cs:482` `islandsceneloader.cs:160-161` `islandsceneloader.cs:173` `islandsceneloader.cs:673-693` `islandwater.flow` `levelsizex·nodesizews` `path/maximum` `path/minimum` `prop/color` `prop/scale` `readheightarrays` `reference/decoded/native-islands/tools/islandformats-46.182/island_rd3d.xml:3` `skinguids` `src/islandeditor.core/games/gameid.cs` `terrain/allnormalmaplevels/basetexturedata/{width,height,map}` `terrain/levels/none/hasmesharray/{bits,x,y}` `terrain/levels/none/nodes/*` `terrain/levels/none/{levelsizex,levelsizez,nodesizews}` `terrain/levels/none/{minyarray,maxyarray}` `terraingritmap.load` `variations` `waterspline.kind/watercolor` `…\info\a7minfo-fields.tsv` `…\members\bundle-members.csv` `…\rd3d\rd3d-blocks.tsv` |
| `READER-CODE-DEFAULTS.md` | spelling/formatting variant of a fact carried in the section named in §0 (sub-path, offset list, quoted call text), or a tooling/doc path that the section links under its new name | 0x141dd6ed3 0x141dd6f83 `+0x200` `2·trunc(grid·unitscale)+1` `rd3d.data.xml` `trunc(world·256)` `width·height` |
| `READER-GAMEDATA.md` | spelling/formatting variant of a fact carried in the section named in §0 (sub-path, offset list, quoted call text), or a tooling/doc path that the section links under its new name | `"asserts"` `"filesystem"` `"pathplanner"` `"renderer"` `"soundengine"` `"system"` `"textengine"` `+0x3d..+0x3f` `0x141efeb04…0x141efeb74` `0x141f03c00` `0x141f05280` `0x141f07da0` `0x141f087a0` `count>>1` `dat_145050580` `docs/anno1800/readers/reader-filedb.md` `filedb_writetag()` `fileindex` `files[...]` `float3` `fun_140440d90(...)` `fun_140c2ae20` `fun_140c35060` `fun_141174580` `fun_1411748d0` `fun_141175ac0` `fun_14118d5b0(param_2,"filenames",grid+0x18)` `fun_141f366e0` `fun_141f367a0` `index/position/rotation/scale/color/adaptterrainheight` `map<string,…>` `propgrid/instances/none/*` `quaternion(x,y,z,w)` `this+0x220` `this+0x220..+0x230` `this+0x238` |
| `READER-ISLAND-RULES.md` | spelling/formatting variant of a fact carried in the section named in §0 (sub-path, offset list, quoted call text), or a tooling/doc path that the section links under its new name | `[doc+0x40]` |
| `READER-ISLAND-XPATHS.md` | spelling/formatting variant of a fact carried in the section named in §0 (sub-path, offset list, quoted call text), or a tooling/doc path that the section links under its new name | `activemapgrid/y` `levelsizex/z/nodesizews` `maptemplate/initialplayablearea` `maptemplate/templateelement/element/difficulty` `maptemplate/templateelement/element/islandlabel` `maptemplate/templateelement/element/locked` `maptemplate/templateelement/element/position` `maptemplate/templateelement/element/rotation90` `terrain/allnormalmaplevels/levels/none/maxyarray` `terrain/tintmaplevels/levels/none/hasmesharray` `terrain/tintmaplevels/levels/none/maxyarray` `terrain/tintmaplevels/levels/none/minyarray` `…/randomislandconfig/mineslotmapping` `…/randomislandconfig/randomizefertilities` |
| `READER-RD3D-HEADER.md` | spelling/formatting variant of a fact carried in the section named in §0 (sub-path, offset list, quoted call text), or a tooling/doc path that the section links under its new name | 0x141c72ab9 0x141dd6f83 309831 `(materialmapwidth/materialidblocksize)^2` `+0x18/+0x1c/+0x20` `+0x468…` `+0x6a8/+0x6b0` `+0x90=800.0f` `+0x94/+0x9c/+0xa4/+0xac/+0xd4…+0xe4` `+0x94/+0x9c/+0xd4` `+0x94=640000.0f` `+0x98=800` `+0x9c=640000` `+0xa0=200` `+0xa4=40000` `+0xa8=800` `+0xac=640000` `0x14008b120` `0x141c34cd0` `0x141c720f0` `0x141c72ab9` `0x1451f5790` `[node+0x10]` `[r15+0x30..0x40]` `[r15+0x44..0x54]` `[rbp+0x98]` `[rbx+0xa8]` `[rdi+0xc0]` `[rsp+…]` `cenginesettings+0x94` `crenderinterface` `cterrainisland+0xa4` `doc+0x91` `docs/anno1800/engine/engine-graphics-settings.md` `docs/anno1800/island/island-reader-chain.md` `element->vtable[0x38]` `fun_1402b66a0(param_2,"hasmesharray",&plstack_a8)` `fun_141e0f080(param_2,"maxyarray",&ustack_68)` `fun_141e0f080(param_2,"minyarray",&ustack_d0)` `gridheight\0` `gridwidth/nodesize` `gridwidth/unitscale` `istack_98` `levels\0` `qualityleveln` `session.xrefs_to` `settings+0x48` `settings+0x4c` `xrefs_to` `y*dat_14550d700` |
| `READER-REACH-2026-11-11.md` | Anno 117 detail (belongs in `docs/anno117/`, summarised in §10.1) and tooling paths/log files | 1359 208560 210173 `%temp%\opencode\readers\summary-1800.txt` `%temp%\opencode\readers\verify117.log` `--find` `<type>` `anno117.exe` `archivefileindex` `celtic_*` `cliff*` `ctrnalphasharpness` `ctrnrepetition` `egypt_materialset_01` `enable_britannia_shading` `enable_dawn_shading` `enable_island_border_fix` `gameinstall.trydetect` `gameinstallevidence` `gameprofiles.all` `getgritcoverage` `grit*` `kernel32` `position/compressedsize/uncompressedsize` `program*.cs` `reference/shaders/117/data/shaders/` `roman_*` `searchbytes` `slush*` `smoothstep(blendsplat(f))` `src/islandeditor.core/games/gameprofiles.cs:43` `subsurfacedepth` `subsurfacedistortion` `subsurfacetiling` `vegetatediffusetexture` |
| `SESSION-AUDIT-maps.md` | generated per-map index (§1) and value-domain samples beyond the first three per path, plus §5 optional-path duplicates — summarised in §13 | 0.25255778 0.38268358 1310.993 1453.1543 1480.1113 1549.7057 1887.6996 19.247568 1903.2773 1941.9406 1954.0737 39.22 7.046 71.89 79.34 8.211 82.84 101143 101153 101248 101386 101402 101882 102327 102504 11000000 1116718738 1117696085 1118154677 1120746627 1133608632 1140123959 1140684488 1141251518 1141837564 1147441063 1147517728 1147541471 1147545006 1147592960 1156759065 1156858460 12000000 120040 13000000 1308 13107199 1446 1453 1480 1486 1488 15000000 1567 16000000 1634 1638399 1644 1667 1680 1720 1887 1888 1903 1941 1954 2064 2110 2135 22000000 2309 2360 2365 25000000 2663 2876 2977 3063 3187 32767999 3277 3329 5121 5846 6315 7162 7450 8000000 8446501101133365244 8482529889562394618 8553461583693479935 8954 8995 9010576945871585279 9204196828944269296 9204196828944269297 9204196828944269298 9204196828944269299 9204196828944269300 9207609429569044478 94171774 9435 `0b000000` `0b00000002004c8a` `0c000000` `0c00000002004c8a` `0d00000002004c8a` `0e00000002004c8a` `1a0000000000cc8b` `1c000000` `207db2bf00000000` `2a000000` `30d8423f00000000` `30d842bf00000000` `4033d33f0030a93f` `4033d3bf0020ae3f` `496e74726f2053657175656e6365207633206661` `496e74726f5f666c79` `496e74726f5f666c795f7632` `4f7574726f2053657175656e6365` `4f7574726f2053657175656e6365206661737465` `60c1563f00000000` `60c156bf00000000` `7877cf400000203a` `802d583f00000000` `802d58bf00000000` `8088083f00000000` `808808bf00000000` `842d084000000000` `a0aaea3f007ac1bf` `a0aaeabf005b9b40` `b8600b4000d6993f` `b8600bc0009697bf` `b8bb834000000000` `b8bb834000c817c1` `b8bb834000ef6840` `b8bb83c000000000` `b8bb83c000d68fc0` `b8bb83c080733b41` `c416ac4000000000` `c416acc000000000` `c416acc0002598c0` `campaign_sa_izabelburntisland` `captain_ship` `cqo327_friendinneed_pyrobandit01leavemap` `d0270d4000b8653f` `d0270d4000d8593f` `d0270dc000a857bf` `d0270dc000d859bf` `edvardisland` |
| `SESSION-STUDY-colony01_l_01.md` | spelling/formatting variant of a fact carried in the section named in §0 (sub-path, offset list, quoted call text), or a tooling/doc path that the section links under its new name | 1456 200200 `2·cells+1` `cells·2+1` `docs/anno1800/island/session-audit-maps.md` |

Bundle-member path spellings from `CONTENT-LAYERS.md` (table-escaped form, facts in §10.2): <island>.a7m\|_gamedata/<island>/*.ctt, <island>.a7m\|_gamedata/<island>/*.tmc, <island>.a7m\|gamedata.data, <island>.a7m\|rd3d.data.

## Z. Proposed ledger rows (for `audit/ANNO1800-GAP-LEDGER.md` §3 "Island documents")

| item | state | evidence | owner |
|---|---|---|---|
| island root serializer `vtable[0xa8]` of `*(TLS_app+0x208)` | missing | §O1 | DS |
| `Terrain/Version` gate in the viewer | have (2026-11-08) | `0x141dd6f79`; `TerrainHeader` | VW |
| header defaults printed as `RenderOmission` (`MaxMeshLevel` 8, `MaterialIDBlockSize` 4, `MaterialSetFileName` `0x1451f5710`) | partial | §5.9 | VW |
| `NodesPerMeshCluster` absent → refuse (engine `#DE`) | missing | `0x141de2e00`; `IslandSceneLoader.cs:701-704` | VW |
| `CoarseHeightMap` regeneration rule when absent | missing (present 301/301) | §5.3 | VW |
| unread `rd3d` rasters (`BaseTextureData` ×2, `TintsMap`, `SlushMap`, `ActiveMap`) — consume or one omission line each | partial (`SlushMap` consumed 2026-11-24) | §9.2, §8.2 | VW |
| `.a7minfo` `MapSize` decode disagreement | missing | §C7 / §O19 | DS |
| `.a7minfo` `ObjectMetaInfo/SlotObjects`, `ActiveMapGrid/bits`, `SourceLayerGrid*` | missing | §9.3 | DS |
| `WaterFlow` bind or omission | missing | §9.2 | VW |
| Bezier `d`/`u0`/`TangentScale`/`Minimum`/`Maximum`/`PathColor` carried verbatim | missing | §9.4 | DS |
| object-field census over 301 islands (descend `AreaManagerData/None/Data`) | missing | §8 next action | DS |
| object fields `SequenceData`/`DyeColor`/`Mesh/Flags`/`QuestObject`/`ParticipantID` read sites | missing | §O25 | DS |
| placement gates (`Mesh/Conditions`, `CurrentSequenceID`) | have (2026-11-26) | §11, `ParticleGate.cs` | VW |
| `DAYNIGHT_TRANSFORM`, BONELINK pose | missing | §O26 | DS |
| file-reference rule (field-level, `DisabledByFlag`) | have | §7.1 | VW |
| implicit loads (`_gamedata`, `/meshes/`, `.tmc` format, `.a7minfo`) | have | §7.2 | VW |
| legacy `PropGrid/Props` (0x58) and legacy `Levels/None/Nodes` readers | missing (0 / 1 shipped users) | §3, §9.2 | VW |
