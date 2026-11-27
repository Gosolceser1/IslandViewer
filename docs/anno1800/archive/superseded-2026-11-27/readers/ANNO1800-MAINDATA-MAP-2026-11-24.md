# Anno 1800 — maindata, level by level: archives, file types, readers (2026-11-24)

Game: 1800        Topic: readers
Status: current

How the engine-side reader must walk the install, and where each level is decoded. Source: our own archive reader (`SequenceCore --archive-files`, `--archive`, `--find`) over `C:\Program Files (x86)\Steam\steamapps\common\Anno 1800\maindata`; exe evidence from `ANNO1800-ENGINE-FILE-LOADERS-2026-11-24.md`.

## Level 1 — maindata

| entry | role | reader |
|---|---|---|
| `file.db` | the archive index (442,067 live records; 5,278 small files resident inside it) | `Formats/Archive/GameFileDatabase.cs` |
| `data0..data33.rda` (34) | content archives | `Formats/Archive/RdaArchive.cs`, `RdaFileSystem.cs` |
| `de_de0`, `en_us0`, `fr_fr0`, `ru_ru0` `.rda` | per-language voice audio | same |
| `checksum.db` | install checksums | not game content |

## Level 2 — what each archive holds

| archive | files | GB | top types | top folders |
|---|---|---|---|---|
| data0 | 5640 | 0.21 | .py 2187, .pyc 2151, .json 507, .txt 160, .dectest 143 | data/script/lib (4630); data/script/pydevd (191); data/config/engine (89) |
| en_us0 | 17723 | 1.06 | .wem 17715, .bnk 2, .json 2, .txt 2, .xml 2 | data/sound/generatedsoundbanks (17723) |
| de_de0 | 17735 | 1.1 | .wem 17724, .json 3, .txt 3, .xml 3, .bnk 2 | data/sound/generatedsoundbanks (17735) |
| fr_fr0 | 17701 | 1.02 | .wem 17690, .json 3, .txt 3, .xml 3, .bnk 2 | data/sound/generatedsoundbanks (17701) |
| ru_ru0 | 17693 | 0.98 | .wem 17682, .json 3, .txt 3, .xml 3, .bnk 2 | data/sound/generatedsoundbanks (17693) |
| data1 | 57000 | 8.57 | .fxo 56832, .fx 89, .fxh 67, .fxb 12 | data/shaders/cache (56832); data/shaders/fx (89); data/shaders/include (67) |
| data2 | 42008 | 2.06 | .dds 35622, (none) 6374, .png 11, .json 1 | data/ui/2kimages (35536); data/ui/studio (6415); data/ui/credits (36) |
| data3 | 65 | 8.47 | .bk2 59, .bik 6 | data/ui/video (65) |
| data4 | 32 | 0.04 | .ttf 15, .txt 12, .ttc 5 | data/blacklists/brazilian.txt (1); data/fonts/metaserifoffcpro-medium.ttf (1); data/fonts/metaoffcpro-norm.ttf (1) |
| data5 | 213 | 0.02 | .a7t 71, .a7te 71, .a7tinfo 71 | data/sessions/maps (213) |
| data6 | 83487 | 8.5 | .dds 39152, .ctt 29421, .tmc 14157, .png 396, .a7m 132 | data/sessions/islands (83487) |
| data7 | 859 | 0.14 | .dds 446, .ctt 260, .tmc 144, .png 3, .a7m 1 | data/sessions/_benchmark (859) |
| data8 | 34177 | 10.8 | .dds 13749, .rdm 8307, .ifo 3897, .cfg 3024, .bfg 2972 | data/graphics/buildings (16166); data/graphics/units (4267); data/graphics/props (4116) |
| data9 | 391 | 0.84 | .wem 180, .json 54, .xml 54, .txt 52, .bnk 51 | data/sound/generatedsoundbanks (391) |
| data10 | 3536 | 0.47 | (none) 1301, .dds 522, .xml 335, .cfg 286, .bfg 272 | data/ui/studio (1617); data/graphics/buildings (608); data/dm/graphics (585) |
| data11 | 12255 | 2.37 | .dds 4801, .ctt 2657, .tmc 1714, (none) 1370, .rdm 645 | data/dlc01/sessions (8483); data/ui/studio (1582); data/dlc01/graphics (886) |
| data12 | 7323 | 2.22 | .dds 2022, .xml 1159, (none) 1126, .cfg 717, .bfg 650 | data/ui/studio (2249); data/graphics/buildings (2118); data/dlc02/graphics (1161) |
| data13 | 22658 | 5.76 | .dds 8847, .ctt 4803, .tmc 2202, (none) 1742, .rdm 1421 | data/dlc03/sessions (12885); data/dlc03/graphics (5733); data/ui/studio (2063) |
| data14 | 4457 | 0.99 | (none) 1742, .dds 991, .rdm 384, .cfg 316, .ifo 313 | data/ui/studio (1743); data/graphics/buildings (904); data/ui/2kimages (560) |
| data15 | 4249 | 0.95 | (none) 1661, .dds 966, .rdm 448, .ifo 302, .cfg 293 | data/ui/studio (1665); data/graphics/buildings (918); data/dlc05/graphics (895) |
| data16 | 27478 | 6.29 | .dds 10427, .ctt 4496, .rdm 3026, .tmc 2501, .ifo 1835 | data/dlc06/graphics (11582); data/dlc06/sessions (11315); data/sessions/islands (1602) |
| data17 | 3581 | 1.47 | .dds 1014, .rdm 969, (none) 447, .ifo 321, .cfg 201 | data/dlc07/graphics (957); data/cdlc04/graphics (915); data/ui/studio (447) |
| data18 | 19611 | 1.99 | .dds 16717, .rdm 676, (none) 465, .cfg 369, .bfg 367 | data/graphics/buildings (6381); data/dlc06/graphics (2490); data/dlc08/graphics (1739) |
| data19 | 20451 | 1.98 | .dds 14864, (none) 3775, .rdm 756, .bfg 257, .ifo 247 | data/ui/2kimages (14129); data/ui/studio (3789); data/dlc09/graphics (2130) |
| data20 | 1876 | 0.51 | .rdm 727, .dds 594, .ifo 171, .cfg 165, .bfg 163 | data/cdlc05/graphics (1685); data/ui/2kimages (111); data/dlc09/graphics (54) |
| data21 | 16644 | 2.89 | .dds 4265, (none) 3980, .brp 2774, .rdm 1720, .ctt 905 | data/ui/studio (3989); data/eoy21/sessions (2368); data/cdlc06/graphics (2342) |
| data22 | 16115 | 1.89 | .bfg 6657, .dds 2970, .brp 2735, .ctt 997, .tmc 594 | data/dlc10/scenario02 (3364); data/graphics/buildings (2580); data/dlc06/graphics (1820) |
| data23 | 1073 | 0.38 | .dds 411, .rdm 340, .ifo 79, .bfg 55, .cfg 55 | data/cdlc08/graphics (830); data/ui/2kimages (216); data/config/gui (13) |
| data24 | 33071 | 5.42 | .ctt 11208, .dds 6703, .bfg 5566, .tmc 5350, (none) 2220 | data/sessions/islands (11823); data/dlc11/scenario03 (7487); data/ui/studio (2229) |
| data25 | 34072 | 5.73 | .dds 14901, .ctt 7392, (none) 5344, .tmc 3404, .rdm 1097 | data/dlc12/sessions (19434); data/ui/studio (5350); data/dlc12/graphics (3854) |
| data26 | 861 | 0.71 | .dds 427, .rdm 173, .ifo 61, .bfg 45, .cfg 45 | data/cdlc10/graphics (689); data/ui/2kimages (117); data/ui/studio (12) |
| data27 | 6831 | 1.5 | (none) 3218, .dds 1414, .ctt 505, .rdm 365, .cfg 244 | data/ui/studio (3226); data/cdlc09/graphics (1163); data/sessions/islands (766) |
| data28 | 981 | 0.77 | .dds 555, .rdm 177, .ifo 59, .bfg 52, .cfg 52 | data/cdlc11/graphics (744); data/ui/2kimages (192); data/config/gui (11) |
| data29 | 2204 | 0.8 | .dds 948, .rdm 451, .ifo 175, .bfg 148, .cfg 147 | data/cdlc12/graphics (1949); data/ui/2kimages (190); data/ui/studio (19) |
| data30 | 1504 | 0.87 | .dds 1053, .rdm 225, .ifo 52, .bfg 43, .cfg 43 | data/cdlc13/graphics (1357); data/ui/2kimages (123); data/config/gui (11) |
| data31 | 1473 | 0.92 | .dds 886, .rdm 342, .ifo 63, .bfg 62, .cfg 62 | data/cdlc14/graphics (1260); data/ui/2kimages (139); data/cdlc13/graphics (39) |
| data32 | 1612 | 0.92 | .dds 698, .rdm 473, .ifo 128, .prp 73, .brp 72 | data/cdlc15/graphics (1450); data/ui/2kimages (123); data/config/gui (13) |
| data33 | 1793 | 0.92 | .dds 672, .rdm 511, .ifo 175, .bfg 93, .cfg 93 | data/cdlc16/graphics (1538); data/ui/2kimages (216); data/sound/generatedsoundbanks (16) |

## Level 3 — file types: format and reader

| type | files | format (first bytes) | engine opens it | our reader |
|---|---|---|---|---|
| `.dds` | 160,374 | DDS texture | by full path | `Dds/*`, `Viewer/Assets/DdsTexture.cs`, `GpuTextureDecode.cs` |
| `.wem` / `.bnk` | 70,997 / 59 | Wwise audio / sound bank | Wwise IO hook `0x14401b400` | **none (audio not decoded)** |
| `.fxo` / `.fx` / `.fxh` / `.fxb` | 56,832 / 89 / 67 / 12 | compiled shader cache / shader source / DXBC | `0x141e9b240` family (INFERRED) | `Formats/Effects/FxoDocument.cs` (fxo); fx/fxh as text; fxb **not read** |
| `.ctt` | 52,547 | terrain height/normal page | path `0x141dcfb40` | `Viewer/Terrain/*HeightPages*` |
| `.tmc` | 26,339 | terrain mesh page (FileDB) | `0x141ddcbe0` | `Formats/FileDb`, `Viewer/Terrain` |
| `.rdm` | 23,790 | mesh (`RDM\x01`) | `.rdm` reader `0x144287560` | `Viewer/Assets/RdmMesh*.cs` |
| `.cfg` / `.bfg` | 7,927 / 7,885 | object config: **XML** (models, materials, bounds, PropContainers) / **FileDB companion** holding `LowPolyData` (not in the .cfg) + a binary `PropContainers` (checked on `barrel_pile_small_04`) | both: `0x141e59210` renames .cfg -> .bfg (LEA `0x141e59a29`) for the low-poly/container load | .cfg: `Viewer/ObjectConfig.cs`; .bfg LowPolyData: `docs/anno1800/readers/READER-LOWPOLYDATA.md` — whether every consumer uses it is open |
| `.prp` / `.brp` | 3,405 / 3,424 | prop descriptor: XML / FileDB binary | .prp -> .brp path builders `0x141e919c0`, `0x141e91ed0` | `PropDescriptor.cs` (.prp), .brp read in places |
| `.ifo` | 10,206 | XML `<Info><BoundingBox>` | name built by `CGUIDVariation::GetFilenames` `0x140ca8960` | **referenced only** |
| `.fc` | 2,017 | XML `<DummyRoot>` (dummies/attachment points) | same builder | **referenced only** |
| `.rdp` | 307 | particle stream | not found by extension | `Sequence/WaterfallEffect.cs` |
| `.a7m` / `.a7minfo` / `.a7me` | 301 / 301 / 258 | island: RDA container (rd3d.data + gamedata.data) / FileDB info / XML editor level | `.a7m -> .a7minfo` `0x1411710e0` | `Sequence/IslandScene*.cs`, `GameIsland.cs` |
| `.a7t` / `.a7te` / `.a7tinfo` | 93 each | session map template: `Resource File V2.2` RDA container / XML editor level / FileDB info | `CSessionLoaderJob::LoadTemplate` `0x14072f8c0` | validation only |
| `.data` | 695 | FileDB document (island members and others) | FileDB open `0x14009c4b0` | `Formats/FileDb/FileDbDocument.cs` |
| `.xml` / `.json` | 415 / 864 | config / metadata | mod loader `0x1400a3ac0`, settings `0x1403527c0` | various |
| `.png` | 979 | map images, UI | | stb_image path |
| `.bk2` / `.bik` | 90 | Bink video | `0x141ebd920` (INFERRED) | **none** |
| `.pfx` | 12 | post-effect script (text) | `0x141e85590` (INFERRED) | path only |
| `.ani` | 30 | RIFF animated cursor | `0x141d0ccf0` (INFERRED) | none (UI) |
| (no extension) | 6,439 | UI studio data | | not read |
| `.py` `.pyc` `.lua` `.exe` `.pem` fonts web | | tools / scripts shipped in the archives | | not game content |

## Level 4 — inside the text formats (engine tree rule, every file)

`SequenceCore --xml-census <game> .ifo,.fc,.cfg,.prp,.a7te,.a7me <out.tsv>` (`Sequence/XmlCensus.cs`) reads every shipped file of those types with the engine's own tree rule (`FUN_14008c860`: a tag starting with `/` pops, anything else opens) and counts every element path. 2026-11-24: **23,906 files, 0 read failures, 2,177 distinct paths** — full table `docs/anno1800/readers/data/ANNO1800-TEXT-FORMAT-CENSUS-2026-11-24.tsv` (path, files, occurrences, files with a value, example).

| type | distinct paths |
|---|---|
| `.cfg` | 808 |
| `.prp` | 234 |
| `.ifo` | 144 |
| `.fc` | 967 |
| `.a7te` | 12 |
| `.a7me` | 12 |

- `.ifo` = per-object bounding boxes: `Info/BoundingBox` and `Info/MeshBoundingBox` (`Position`, `Rotation` quaternion `xf..wf`, `Extents`), 10,204 of 10,206 files. Not consumed by the viewer yet.
- `.fc` = feedback definitions (animated actors): `DummyRoot/Groups/.../Dummies` (attachment points with extents), `SplineData`, `ActorNames`, `FeedbackDefinition/FeedbackConfigs`, `ValidSequenceIDs`. This is the definition side of the island fields `Mesh/SequenceData/CurrentSequenceID` and `FeedbackController/*` (unread, `ANNO1800-ISLAND-DATA-COVERAGE-2026-11-24.md`). Not consumed yet.

## Level 4b — engine readers for .ifo and .fc

Anno 1800, `Anno1800.exe`, project `ghproj_ifo` (clone of `ghproj_anim`), 2026-11-24. Functions were
created from their `.pdata` entries (`decomp --create`). Bodies are 1-byte stubs in the project, so
`role` returns UNKNOWN for all of them (a fact about the project); the direction below is read from the code.

### Loader (CONFIRMED, decompiled call sequence)

`0x140ca74f0` — owns log string `rdgs::CGUIDVariation::LoadFcFile` `0x145112930` (refs `0x140ca7861`, `0x140ca7b45`):
- `0x140ca8960` GetFilenames -> `FUN_14007ee90` opens each file -> `FUN_14008c860` / `FUN_14008c420` builds the tree;
- `.ifo` tree -> `0x140ca9660(variation, tree, names)` (call `0x140ca7679`); `.fc` tree -> `0x140cab680(variation, tree)` (call `0x140ca77ea`);
- then `0x140cac0e0` (index dummies) and `0x140cab4a0` (weapon dummy lists).
- Other callers of `0x140ca9660`: `0x140ca6af0` (CGUIDVariation ctor, vtable `0x14511b430`; also calls `0x140ca74f0`), `0x140ca7ed0`, `0x140ca8fa0`.

### .ifo parser `0x140ca9660` — read direction (CONFIRMED)

Enters `Info` (`FUN_14008c250(tree, "Info" 0x145096790, 1)`), walks the children, compares names with `FUN_1443d8d00`:

| child | string | handler -> destination in the CGUIDVariation |
|---|---|---|
| BoundingBox | `0x145112900` (cmp at `0x140ca98ac`) | `0x140cab8f0` -> `+0x358`; then `+0x348` = centre copy, `+0x354` = 0.5·‖max−min‖ (bounding-sphere radius) |
| MeshBoundingBox | `0x145112970` (`0x140ca9993`) | `0x140cab8f0` -> `+0x39c` |
| DisableFeedbackArea | `0x145112980` | `FUN_14008be00`, bool |
| IntersectBox | `0x145112958` | box -> vector `+0x68`, stride `0x44` |
| Dummy | `0x145112968` | `0x140cac150`: 0x60-byte dummy (name + box) -> vector `+0x2b0`, extra fields via `0x14402c6d0` |
| BuildBlocker, PathBlocker, FeedbackBlocker, PriorityFeedbackBlocker, UnevenBlocker, QuayArea, AirBlocker, WaterBlocker, MeshHeightmap, InvisibleQuayArea, ExtraBlocker | `0x1451126e0`…`0x145112790` | polygon lists via `FUN_140cac2e0` (0x40-byte entries) |
| Sequence | `0x1450dcc00` | sequence list (`Looped` `0x1451127e8`) |

Box record (0x44 bytes, stores of `0x140cab8f0`, CONFIRMED): `+0` Position xyz (`Position` `0x145050fa8`),
`+0xC` Extents xyz (`0x1451129e0`), `+0x18` min = P−E, `+0x24` max = P+E, `+0x30` Rotation quaternion
(`0x145102b20`; defaults from `0x145e64e7c..84`, w = 1.0), `+0x40` yaw = atan2 of the rotated axis wrapped
to [0, 2π). min/max are axis-aligned — the rotation is not applied to them.

A second serializer `0x141dff700` (refs `0x141dff730`, `0x141dff743`) handles the same tag set into another
object (`+8` BoundingBox, `+0x58` MeshBoundingBox, `+0xa8` IntersectBox, `+0xc0` Dummy, stride 0x50). Its only
caller `0x141e91a40` emits the `Info` tag through a stream vtable slot `+0x10` -> INFERRED writer/exporter, not the
game load path.

### .fc parser `0x140cab680` — branches on tree `+0x91` (read/write, CONFIRMED branch)

- `DummyRoot` `0x1451129c0` -> `FUN_140cbb400` -> `+0x2c8` (Groups/Dummies tree).
- `SplineData` `0x1451129d0` -> `FUN_140ce7230` -> `+0x330`.
- `FeedbackDefinition` `0x1451129a8` -> new 0x40-byte object (vtable `0x14549a968`) at `+0x340`, via `0x140cc91f0`
  (`hasValue` `0x145112a28`) -> `0x14402ca20`: `FeedbackConfigs` `0x14549ab68` -> `+8` (`FUN_1440374b0`),
  `ValidSequenceIDs` `0x14549abe8` -> `+0x20` (`FUN_141c27560`); `+0x38` = 1 when any config has `[cfg+0xb8] & 4`
  (tail of `0x140cab680`).
- `ActorNames`: no NUL-preceded string start found by a whole-memory byte scan — NOT FOUND in the paths examined.

Post-load: `0x140cac0e0` indexes `+0x2c8` and every `+0x2b0` dummy into the name map `+0x270` (`FUN_140cae1c0`,
`FUN_140cabe00`); `0x140cab4a0` collects the dummies of groups `shootFront/Left/Right/Turret`
(`0x1451127c0/d0/a0/b0`) into four 12-byte position lists starting at `+0x2d0` (from dummy `+0x20`).

### Island object SequenceData (CONFIRMED field order, binary FileDB)

`0x1410af0c0` (`SequenceData` tag `0x1451440a8`; read/write on stream `+0x40`) -> `0x14106a1c0`:
`+0` CurrentSequenceID (`0x145144078`, default −1), `+4` CurrentSequenceSpeed (`0x145144198`, default 1.0),
`+8` CurrentSequenceStartTime (`0x145144178`), `+0x10` IdleSequenceID (`0x145144168`, default −1), `+0x14` Dirty.

### Consumers and rendering effect

- Sphere `+0x348/+0x354` and box `+0x358`/`+0x370`: getters exist (`0x1423fc340` = `lea rax,[rcx+0x348]; ret`,
  `0x1423fc350` = `+0x370`, `0x142839400` = `+0x358`), but they are ICF-folded generic getters with 6–100+ callers
  across classes. Attribution to culling or picking is **UNKNOWN**. `movss xmm,[reg+0x354]` occurs 3 times in the
  image (`0x141e61782`, `0x141ed3959`, `0x1446a1345`), unclassified.
- Blocker polygons: by name they feed the build/path grids (INFERRED; consumer not traced). Not rendered.
- `shoot*` dummies: projectile origins (INFERRED from names). Not rendered geometry.
- How CurrentSequenceID/IdleSequenceID select an `.fc` FeedbackConfig, and whether `ValidSequenceIDs` gates it:
  **UNKNOWN** — no code joining SequenceData `+0`/`+0x10` with FeedbackDefinition `+0x20` was found.
- Viewer consequence: nothing here is proven as a render input (no bind); the .ifo box is a cull-bound candidate only.

Next step: decompile one of the 20 direct callers of `0x1423fc340` in `0x14286a000..0x142876000` to see whether it is a
visibility test; trace readers of FeedbackDefinition `+0x20` with `fields`/`stores`.

## Level 5 — inside the session templates (.a7t)

A `.a7t` (`data/sessions/maps/...`, 93 shipped incl. the editor copies) is the same RDA container as an island `.a7m` (`Resource File V2.2`); `SequenceCore --archive <a7t>` lists one member, `gamedata.data` (moderate_corners_sm_01: 99,462 B compressed, 22,441,369 B), a FileDB document readable with `--doc-tree`. Top level `GameSessionManager/...`:

| path | holds | viewer |
|---|---|---|
| `SessionSettings` [`GlobalAmbientName`, `PlayableArea`] | the session ambient and playable rectangle | not read from the template |
| `TerrainManager` [`WorldSize`] / `TerrainManager/HeightMap` [`Width`, `Height`, `HeightMap` 15,870,978 B] | a session-wide height grid - candidate source of the engine's `cUnderwaterHeightMap` (the viewer prints that input as not reproduced) | **not read**; format and meaning to confirm in the exe |
| `AreaManagerData`, `IslandManager`, `SessionCoastManager`, `SpawnAreaPoints`, `MinimapManager` | island slots, coast, spawn grid, minimap | not read |
| `SessionCameraManager/EditorSavedCameraStates` [`View` From/Up/Direction, `Projection` Flags/NearClip] | saved camera presets | not read |
| economy, AI, items, quests, sound, regrow, ... | gameplay state | not rendering content |

Session template entry point in the exe: `rdgs::CSessionLoaderJob::LoadTemplate` `0x14072f8c0` (LEA `0x14072f989`, `ANNO1800-ENGINE-FILE-LOADERS-2026-11-24.md`).

Population check 2026-11-24 (`SequenceCore --extract`, `--archive <a7t> gamedata.data`, `--doc-attrs`; every shipped .a7t): **93/93 templates carry `TerrainManager/HeightMap`, and Width x Height x 2 = blob bytes in all 93** (u16 per vertex, no header). Session sizes (`WorldSize`, square): 2048 x42, 1536 x17, 2560 x8, 1408 x6, 2368/1664/1856/2176/2304 x3 each, 1600/1920 x2, 2240 x1. Grid = 2*WorldSize+1 vertices (0.5 m) where checked (1408 -> 2817). The 2048 sessions match the captured `cWaterInfoCoord` 1/2048 (Wormways frames). The u16 -> metres scale and the GPU consumer are being traced in the exe (`docs/anno1800/water/ANNO1800-WATER.md` section S).

## Level 6 — the full reader, `SequenceCore --read-all` (Anno 1800, 2026-11-24)

`SequenceCore --read-all <game> <outDir> [--ext .a,.b]` opens `maindata` through `file.db`, reads every
file, decides the format from its bytes (never the extension), recurses into `.a7m`/`.a7t` containers
and writes `formats.tsv`, `extensions.tsv`, `census.tsv` (every element/field path per format) and
`failures.tsv`. Code: `src/IslandEditor.Sequence/GameDocumentReader.cs`, `MaindataReader.cs`,
`ReadAllCommand.cs`, tree model `GameTree.cs`.

Full run on the installed game: **442,067 files in 6 min 02 s, 8 failures** (output `%TEMP%\claude\read-all3`).

| format | files | how it is read |
|---|---|---|
| DDS | 160,374 | name + size (the viewer's texture loader decodes) |
| FileDB | 95,662 + 695 inside containers | full tree, every tag and attribute with its raw bytes (BBDom) |
| RIFF:WAVE | 71,000 | name + size |
| CTT | 52,547 | name + size (the viewer's height-page reader decodes) |
| PseudoXML | 24,643 | full tree by the engine rule `FUN_14008c860`, binary blocks included (below) |
| RDM | 23,790 | name + size (the viewer's mesh reader decodes) |
| PHXW/I/S/E/T/B/C/V/L/P | 6,357 | named by magic only; the engine's UI format under `data/ui/studio/generated`, decode open |
| Text | 2,874 | kept as text (`.py`, `.txt`, `.fx`/`.fxh` sources, `.lua`) |
| PythonBytecode | 2,151 | named by the CPython magic |
| JSON | 865 | full tree |
| other named (PNG, Bink2, Wwise, fonts, GIF, PE, DXBC, ...) | ~1,700 | name + size |
| Unknown | 123 in 68 magics | first 4 bytes kept; mostly non-UTF-8 text and audio (`.au`, `.aiff`) |

**Binary blocks inside pseudo-XML (CONFIRMED, Anno 1800).** The tokenizer `FUN_14008eb40` (called from
`FUN_14008c860` at `0x14008c8b9`) accepts element text that starts with `CDATA[` (`0x14008f00c`–`0x14008f047`),
then a little-endian u32 byte count (`0x14008f1a3`–`0x14008f261`), then exactly that many raw bytes, then
`]`. Checked on 48 of 48 payloads in 6 shipped `.rdp`/`.fc` files; after the change all 2,324
`.rdp`/`.fc` files read with 0 failures.

**The 8 remaining failures** are 7 real HTML pages under `data/config/http` and `data/config/gui`, and
`data/sound/stt/en-us/acoustics/noisedict`; none is engine markup.

**Field types are the open gap.** FileDB fields are kept as bytes; a type comes only from the
inferred schemas (`IslandEditor.Formats/*.Schemas.*.xml`, 359 paths, built from values seen in 93
islands — leads, not exe-confirmed) or from a dedicated reader (`LowPolyData.cs`,
`OcclusionProbeVolume.cs`, the `.fxo` reader). Of 132 island-related FileDB value paths with no schema
type, 56 are named by a C# reader and 76 by none. The 76 are mostly camera sequences; the others:
`SessionSettings/North|SouthAmbientName` (2 documents), `Terrain/Levels/*/Nodes/*/MinY|MaxY|HasMesh`,
`Prop/ProbeGrid/Data/*/Irradiance*|SH`, `Objects/*/GroupName|InternalID|ParentID`, `MapTemplate`
flags. Typing them needs the engine's read function per document (example: `FUN_14106a1c0` reads
`SequenceData`'s `Speed` as a float compared with 1.0).

## Level 7 — the loader, `SequenceCore --load` (Anno 1800, 2026-11-24)

The reader (Level 6) turns bytes into trees. The loader does the engine's next step: starting from a
seed file it reads every value that names another file, resolves it and loads that file too, until
nothing new is named. Code: `src/IslandEditor.Sequence/GameLoader.cs`, `LoadCommand.cs`.

`SequenceCore --load <game> <outDir> <seed>... [--per-seed]` writes `references.tsv` (source, node, named,
resolved, rule), `unresolved.tsv`, `loaded.tsv` and `seeds.tsv` (one line per seed with `--per-seed`).

| rule | how a name becomes a file | evidence |
|---|---|---|
| Exact | the named path is a live file | file.db index |
| TextureMip0 | cut at the last `.`, append `_0.dds` | `FUN_141ec11f0` (`"%ls_%u.dds"` 0x14520d238), index 0 from `FUN_141ebca50` (`141ebd3c5 XOR R8D,R8D`) |
| AssetGuid | object `guid` → `assets.xml` `Asset/Values/Standard/GUID` → `Values/Object/Variations/Item/Filename` | shipped assets.xml; all variations are loaded, not only the one `Variation` picks |
| AssetNoGraphic | the GUID's asset names no config file | reported, not an error |
| NotFound / GuidNotFound | none of the above gives a live file | reported in `unresolved.tsv` |

Which values are file names is still a **value-shape rule** (text starting `data/` with an extension); it
is replaced field by field as the engine's read functions are traced. The object `guid` is read as
int32 from the island schema (a lead) and the 4-byte census size; the exe read call is still to be shown.

**Nested documents.** `gamedata.data` holds the island's objects as a FileDB v1 document inside the field
`GameSessionManager/AreaManagerData/None/Data`. The reader opens a field as a nested document when its
bytes carry a FileDB version sentinel, or — for v1, which has none — when the preceding sibling
`ByteCount` equals the payload length exactly and the parse succeeds (the island schemas'
`SizeField="ByteCount"`). Test: `NestedV1DocumentOpensOnlyWhenByteCountMatches`.

**All-island gate: 136/136 island containers under `data/sessions/islands/` loaded on their own**, 64,307
files in 25 s, 0 documents with an error (`%TEMP%\claude\load-islands`). References: 71,407 Exact, 83,245
TextureMip0, 110,512 AssetGuid, 5,334 AssetNoGraphic, 24 NotFound (12 distinct names in 7 islands):

- `.prp` names whose archive ships only a `.brp` (`rocks_coast/rock_coast_01..03.prp`): an engine rule,
  being traced.
- `heavy_02/rdm/heavy_02_small_kettles.rdm`, shipped only as `data/eoy21/.../heavy_02_small_kettles_lod0.rdm`:
  a DLC folder overlay plus a `_lod<N>` suffix, being traced.
- Genuinely absent from every archive: `world_fair_02_{diff,norm,metal}.psd` (named by
  `campaign/buildings/uncle_island/construction_site.cfg`) and `data/graphics/ui/placeholder/fishshoal *.cfg`
  (editor fish-shoal markers). These stay NOT FOUND.

Not loaded yet: files the engine opens by naming convention instead of a stored path
(`_gamedata/<island>/meshes/*.tmc`, `mapimage*`, `.a7minfo`). Their path templates are in the exe and
must be proven before the loader follows them.

### Field types from the engine's serializers (Anno 1800, 2026-11-24)

FileDB fields are decoded only by the type the **serializer that reads that path** uses: 59 paths in
`docs/anno1800/readers/data/ANNO1800-FIELD-TYPES-EXE.tsv` (embedded in SequenceCore as
`FieldTypeTable`), each with its read call and instruction as evidence and a shipped byte size that
agrees. A row matches its own path or a path ending in it (a serializer reads its subtree wherever it
sits). A field with no row, or whose length the row's reader would reject, stays raw bytes — the
engine's typed readers check the chunk size first (`CMP dword [RAX],0x4` at `0x140099780`, `0x2` at
`0x1400998c1`, `0x1` at `0x140099aa1`, `0x8` at `0x140238718`, `0x10` at `0x140926e18`).

Typing by field **name** is not the engine's rule: `Position` is read as float2, float3 and int64 by
different serializers. `tools/annore/field_types.py` lists, per name, every `LEA RDX,[name]` site and
the reader it calls; it is a search tool for finding serializers, not a source of types.

The object `guid` fields are int32: `guid` reaches the 4-byte reader at 3 sites and `GUID` at 41
(`field_types.py`), and every shipped payload is 4 bytes. The loader follows every FileDB field whose
name contains `guid` (guid, ObjectGuid, GUID, ProductGUID, the UpgradeGUIDs lists, …) through
`assets.xml`, skipping 0 and -1 (the data's empty values).

### Implicit loads (Anno 1800, 2026-11-24)

Files the engine opens by naming convention, not from a stored path (templates found by deepseek,
`ENGINE-IMPLICIT-LOADS-2026-11-24.md`; strings re-read as UTF-16 bytes in Ghidra 12.3-DEV):

| load | template / evidence | in the loader |
|---|---|---|
| `X.a7m` → `X.a7minfo` | `FUN_1411710e0`, `".a7m"` 0x145150d18, `".a7minfo"` 0x145150d28 | yes (rule `Implicit`) |
| `<folder>/_gamedata/<name>/gamemapimage.png` | `FUN_141177b00`, `"/_gamedata/"` 0x145150e20, `"/gamemapimage.png"` 0x145150df8 | yes (rule `Implicit`) |
| `.../meshes/<level>/<x>x<y>.tmc` | `FUN_141ddc8f0`: `"%ls%d/%d%s%d.tmc"` 0x145201d38; level `[RBX+0x14]` (`141ddc966`), x `[RBX+0xc]` (`141ddc96d`), y `[RBX+0x10]` (`141ddc96a`) | **no** — which keys are requested is being traced |
| `mapimage.png`, `activemapimage.png` | no literal in the exe | NOT FOUND; followed only when data names them |

The exe takes `<folder>` and `<name>` from the island object (`+0x40`); the loader uses the container's
folder and its file name without `.a7m`, which matches the shipped `_gamedata/<name>/` folder of all
136 island containers (river variants included). That link is data-consistent, not traced.

`.tmc` keys are not the shipped folder listing: per level the data holds `LevelSizeX`, `LevelSizeZ`,
`NodeSizeWS` and a `HasMeshArray` bit grid (level 0 of `moderate_l_01`: 384×384 bits), while level 0
ships 12×12 pages, and levels 0/1 carry empty placeholder meshes. The page loop must come from the exe.

All-island gate after this step: 136/136 containers, 64,739 files, 0 documents with an error; 272
implicit loads, all resolved; NotFound unchanged (24, 12 distinct names).

### Name rules found, not yet in the loader

- **`.prp` → `.brp`.** `0x141e919c0` copies the path and calls `FUN_1400525b0(str, ".prp", ".brp")`
  (`".brp"` 0x145202a88, `".prp"` 0x1451127f0), a replace-all: the swap is unconditional inside that
  function. Its only caller is `0x141f051c7`; whether that call is conditional is not checked. Archive:
  3,405 `.prp` names, 3,398 with a `.brp` sibling, 7 `.prp`-only; 3,424 `.brp`, 26 with no `.prp`.
- **`_lod<N>` for `.rdm`.** `0x141e7ec80(out, name, lod)` cuts at `"_lod0."` (0x14520b630) when present,
  else at the last `.` for `lod != 0`, returns the name unchanged for `lod == 0`, otherwise formats
  `"%ls_lod%u.rdm"` (0x14520b640, at `141e7edeb`). `0x141e7e8f0` rewrites `_lod1.`..`_lod4.` to
  `_lod0.`. Which `lod` the four callers pass first is not checked.
- **DLC roots.** `0x142046a60` stores 23 root strings (`data/dlc01`–`dlc12`, `data/dm`, `cdlc04/05/06`,
  `data/eoy21`, and six not read) at `this+0x138`; the code that searches a `data/...` name through
  them is not found yet. The archive has 28 roots holding `graphics/`.

- **Path templates from the engine-name site table** (`data/ENGINE-NAME-SITES.tsv`, `kind = path`; checked
  against the archive with `SequenceCore --find`, 2026-11-25):
  - `{}/rdm/{}_decal_detail{:0>2}_lod{}.rdm`, loaded at `0x141dfed15`, in the code range of
    `Config/ConfigOptimizer.cpp` (`rd3d::OptimizeFileConfig` `0x141df5250`, `rd3d::OptimizeProps` `0x141df4790`).
    The archive holds 1,169 `_decal_detail*` `.rdm`, 1,149 `.prp`, 1,148 `.brp` and 104 `.ifo`. The island
    loader reaches 9 of the `.rdm`, all through an explicit `.prp` `Prop/MeshFileName` naming `_lod0.rdm`. That
    the template is a build-time naming rule (the optimiser that writes the `.prp`) and not a load-time one is
    INFERRED from where it sits; its function is not decompiled.
  - `data/ui/studio/generated/{}scene` and `{}sceneconsole` (`0x1442357a5`, `0x144235805`, call `0x140411a30`;
    also `0x14422a315`/`0x14422a193`). The archive ships 177 `*scene` and 77 `*sceneconsole` files there. The
    reader reads them (`--read-all` reads every file); the island loader does not reach them, because no island
    seeds UI. `data/ui/studio/videos/{}` and `images/{}` have no shipped files.
- **Session load functions** (the containing `.pdata` function of each name site): `rd3d::CSession::LoadIsland`
  `0x141dbeb20`, `rd3d::CSession::DoFinalizeLoading` `0x141dbf970`, `rd3d::CSession::ProcessResource`
  `0x141dbdec0`. Cross-check: the same pass puts `rd3d::CTerrainIsland::SerializeBinary` in `0x141dd6890`, the
  header reader already proven by decompile. Not yet decompiled.

### Terrain pages in the loader (Anno 1800, 2026-11-24)

`FUN_141ddcd00` requests every `.tmc` page of level L at island load (through `FUN_141dde030(this, x, y,
L, force=1)`) when `(int)((NodeSize << L) * UnitScale + 0.5) >= 0x80` — `0x141ddcdf7 MOV EAX,[R8+0xac]`,
`SHL EAX,CL`, `CVTSI2SS`, `MULSS [R8+0xb0]`, `ADDSS XMM6` (0.5 = `0x3F000000` at 0x14550d700),
`CVTTSS2SI`, `0x141ddce1a CMP EAX,0x80 / JNC` — or when L is the last level (`0x141ddce21`..`0x141ddce27`).
The path is `"%ls%d/%d%s%d.tmc"` with the separator `"x"` (UTF-16 `78 00` at 0x1452018e4). Other levels
are streamed by camera (`FUN_141de252a`, at most 3 requests in flight unless forced) and are recorded by
the loader as `StreamedTerrainLevel`, not loaded. The page grid per level,
`ceil(LevelSizeX / NodesPerMeshCluster) × ceil(LevelSizeZ / NodesPerMeshCluster)`, equals the shipped
page count on 6 islands (64- to 768-unit levels); where the exe stores that count is not traced.
`FUN_141ddc8f0`, earlier taken for the requester, runs in the island destructor and releases pages.

With island data `NodeSize` 32, `UnitScale` 0.03125: levels 7 and up load whole (moderate_l_01: 7, 8, 9).
All-island gate: 136/136, 65,041 files, 0 documents with an error; 302 whole-level pages and 948
streamed levels; NotFound unchanged (24, 12 distinct names).

### PHX UI templates in the reader and loader (Anno 1800, 2026-11-24)

`src/IslandEditor.Sequence/PhxReader.cs` decodes what is proven of the `data/ui/studio/generated/<guid>`
files (exe facts with deepseek's leads re-checked on the instructions and on the shipped files):

- the 5-byte tag `PHX` + kind (pool at 0x1454b0230);
- two ids, the u32 at `0x11` and at `0x65`;
- named strings `<u32 crc32(text)><u8 len><0x01><text>`, non-empty only (`crc32("")` = 0 would validate
  zero runs); the hash is the engine's CRC-32 (`FUN_1442bffd0`, table 0x1454a1c50 = polynomial
  0xEDB88320, entry 1 0x77073096);
- template references `<u8 X><0x01><u32 id><GUID, little-endian fields>`, v4 GUIDs only.

The loader follows a reference to `data/ui/studio/generated/<guid>` (UTF-16 template 0x1454cfbf8) when the
file ships, skips a file's own GUID, and checks the carried id against the target's two ids.

Load of all 6,357 templates as one group: 16 kinds, 0 documents with an error; **57,810 template
references, 57,781 of them matching a target id; 29 mismatches**, all `PHXWI` → `PHXTS` carrying
`cd6d9d63`, which is in none of the 16 target files checked (unexplained, reported). Cross-checks with
the data that shaped the rule: 3,185 apparent mismatches were files naming their own GUID; the `PHXFT`
targets referenced from `PHXLF`/`PHXEC` carry the reference id at `0x65` (6/6 extracted), like `PHXTS`
(11/11). 33,396 v4 GUIDs in PHX files name no shipped template and are counted, not followed. The record
grammar between these pieces (numbers, colours, the meaning of `X`) is not decoded.

### Data → exe index (Anno 1800, 2026-11-24)

`docs/anno1800/readers/data/ANNO1800-DATA-EXE-INDEX.tsv`, built by `tools/annore/data_exe_index.py` from
`tools/Anno1800.exe` and the read-all censuses, without Ghidra (pefile + capstone; one pass, ~1 min,
426 MB peak). For every name the reader found in the shipped data (12,822 leaf names of FileDB tags,
pseudo-XML elements and JSON keys) it lists the ASCII/UTF-16 string(s) in the exe, every
`LEA r64,[rip+disp32]` that loads one, the register, and the first direct call after it.

- 12,058 names (94 %) located, at 31,805 code sites. Unlocated: 580 pseudo-XML names (mostly tool and
  HTML files), 188 JSON keys (Wwise sound-bank info), 40 FileDB names (e.g. `IsEnlargedTemplate`, which
  has no string in the exe — hashed or built at run time).
- Checked against sites proven on the instructions: `MinY`/`MaxY` → `0x140099860` (`0x141ddeb32`,
  `0x141ddeb48`), `HasMesh` → `0x140099a40`, `DiffTexFileName` → `0x14009da60` (`0x141cd5221`), `GUID` →
  `0x140099720` (`0x14040d54c`, …), `InternalID`/`ParentID` → `0x140708c60`, `NorthAmbientName` →
  `0x14009da60`, `VoxelSizeRS` → `0x140099ae0` — all reproduced.
- Most frequent call with the name in RDX: `0x140090840` (4,449), `0x14008c250` (3,893), `0x14008b280`
  (3,317), `0x140090960` (1,173), `0x14008cbc0` (1,003) — the text-tree (pseudo-XML) field readers, not
  yet identified by type; then the FileDB readers `0x140099720` (611), `0x140099a40` (286), ….

It is a finding aid: a row says where to look; a type or meaning still needs the instructions and the
data. Rebuild it after a census change:
`python -I tools/annore/data_exe_index.py tools/Anno1800.exe <out.tsv> <census.tsv>...`.

### All island roots, and mesh-embedded paths (Anno 1800, 2026-11-24)

**Gate correction.** The loader gate above seeded only `data/sessions/islands/` (136 containers). Island
containers also live under `data/dlc01|dlc03|dlc06|dlc12|eoy21/sessions/islands/`: **244 in all**. Rerun
over every root: 244/244, 115,014 files, 0 documents with an error, 21 distinct NotFound names (81
references; `%TEMP%\claude\load-all-islands`). New cases from the DLC islands, read against the file list:
`dlc06/.../wall_top_trim_01.rdm` ships only as `_lod0`–`_lod2`, `fortress_square_01_02` only as `_lod1`–`_lod4`
(no `_lod0`), so the engine's LOD request (`0x141e7ec80`, callers' `lod` not yet read) decides the name;
`bushes_africa/bushes_dry/bush_dry_small_03.prp` ships under `bushes/bushes_dry/` (authoring path); a GUID's
`fireplace_02.cfg` ships as `.prp`/`.brp` only; `oilfire_anm.psd` ships nowhere.

**Mesh-embedded paths.** `.rdm` meshes carry `data/...` strings their exporter wrote (the source scene's
texture paths). The viewer's prop audit (`IslandSceneLoader.EmbeddedPaths`, a byte scan) counted them as
references; the loader now records them as `RdmEmbedded` without following them. All island roots:
13,142 such paths; over `data/sessions/islands/` 6,716 ship and 654 do not, the unshipped ones mostly
developer workspace paths (`dummy_andy/...`, `dummy/tim/...`, `dummy/david/...`, `lp/...`).
**All four names the props gate reported unresolved come from mesh bytes, not from any document:**
`flower_earth_diff.psd` (in `grass_earth_02_lod0.rdm`, `grass_earth_04_lod0.rdm`,
`plant_underwater_moderate_02_lod0.rdm`), `dummy_andy/anno7_stuff/palmtree.psd`, and
`data/addon01/.../prop_atlas_2k_diff.psd|.jpg`. That the engine loads mesh-embedded paths is not established,
so the viewer now prints them on one `RenderOmission  props ... embedded in .rdm meshes do not ship` line and
no longer as `NOT FOUND prop resource ... named by the island's shipped documents`
(`moderate_l_01`: 0 unresolved, was 1; `colony01_c_01`: 0, was 2). Retracted: the `addon01` → `dlc03` atlas
is **not** evidence for a DLC-folder rule — no document names that path.

### No typed walls in the loader (Anno 1800, 2026-11-24)

Rule (user, 2026-11-24): any typed rule - a path or folder list, a size cap, an extension filter, a name
list - is a wall that stops game data from being read or loaded. The loader now has none of these that can
drop data silently:

- **Islands are found by content**, not by typed folders: `SequenceCore --load <game> <out> --islands
  --per-seed` reads every file's header, keeps the RDA containers ("Resource File V") and among them the
  ones whose members include `rd3d.data` (UTF-16 0x1450763e0, opened at 0x1411764b6 in `FUN_1411763e0`)
  and `gamedata.data` (0x1450dda78, opened at 0x14072f29a). Result: **301 island containers** - the typed
  roots had reached 136, then 244. Implicit island loads trigger on the same content test.
- Value length caps (1,024 / 2,048) and the 16-byte nested-document minimum are gone.
- What is still not followed is **counted and written**, not dropped: `relative-names.tsv` (values ending in
  a shipped extension but not under `data/`: 46, all developer paths, `test_data` dummies or bytes that
  decode as text) and `guid-valued-fields.tsv` (4-byte values not in a `...guid...` field that equal an
  assets.xml GUID: 146 field paths; mostly small numbers colliding with small GUIDs, but
  `Residence7/ConsumptionStates` holds real product GUIDs such as 120016 that the name rule misses).

Gate: 301/301, 146,311 files, 0 documents with an error, 24 distinct NotFound names
(`%TEMP%\claude\load-islands-auto`).

### Walls removed across the project (Anno 1800, 2026-11-24)

- **Islands by content everywhere.** `src/IslandEditor.Sequence/IslandContainers.cs` is the one rule: an RDA
  container whose members include `rd3d.data` and `gamedata.data` (the two documents the engine opens from an
  island by name). It replaces the `path.EndsWith(".a7m")` island filters in 21 places: the audits
  (`EditorLevelAudit`, `IslandDataAudit`, `IslandGeometryAudit`, `IslandReferenceAudit`, `IslandScaleAudit`,
  `IslandWaterAudit`, `IslandWaterSplines`, `WaterfallEffectAudit`, `LinkageAudit`, `IslandCorpus`,
  `ManagerCatalog`, `NameCatalog`, `LatestAuditCommand`), `SceneCapture`, `DefaultSequence`, `StreamingSequence`,
  `IslandPortValidator`, `FolderIslandSource`, `IslandSelection` (all five callers pass the found islands) and
  the viewer's vegetation command. `IslandCatalog` (`--list-islands`) now starts from the containers and derives
  the `.a7minfo` by the engine's suffix rule (`FUN_1411710e0`), counting islands without a record: 301 islands,
  the benchmark island included on its own content. Reader audit 301/301, 0 failed; water audit 301 rows.
  Kept as engine rules, cited: the `.a7m` → `.a7minfo` swap, and `ShippedPost`'s container name rebuilt from a
  page path (`FUN_141177b00`).
- **Engine defaults instead of viewer rejections.** `LowPolyData`: a missing `MaxUV` is (0,0), the float2 the
  engine passes in R9 (`0x141cd52ca`–`0x141cd52d0`), not (1,1); no shipped block lacks it. `OcclusionProbeVolume`:
  a missing `Dimensions`, `GridOriginRS` or `VoxelSizeRS` reads as zero as in `FUN_141efc0e0` (`0x141cf1a70`
  writes 0,0,0; `[RBP-0x49]` zeroed at `0x141efc130`/`0x141efc134`; XMM3 = 0 at `0x141efc15d`) instead of
  rejecting the grid — the 24 shipped prop grids without `GridOriginRS` now load with origin (0,0,0).
- **Skips are printed.** `tools/annore/data_exe_index.py` prints every census row it does not search, with the
  reason (784 non-identifiers, 714 names shorter than 3 characters, 288 unnamed nodes).
- **`TERRAIN_BAKED_TEX_SIZE` is read, not typed (2026-11-25).** `SequenceCore --fxo-audit` over every shipped
  `.fxo` (56,832, 0 failed): the 288 variants of each of `terrain`, `terrain_arctic` and `terrain_africa` all carry
  `TERRAIN_BAKED_TEX_SIZE=512` in their LocalDefines, and no other effect carries the define. The Anno 1800 profile
  no longer states 512. `Viewer/Terrain/ShippedTerrainDefines.cs` reads it per island from the family the
  material set's `ShaderType` selects (hash2 = MD5 of the shipped `.fx`, `FxoFamily.ValuesOf`). Several values or
  none print `NOT FOUND` (`NF-TERRAIN-BAKE-SIZE`), and the bake is then skipped. Checked on `moderate_l_01`
  with and without `ISLAND_SHIPPED_TERRAIN=1`: the log prints the read value and its family, and the shipped
  variant lookup finds `..._8bff39b8..._33cd28f1....fxo` with it. Anno 117 keeps its profile value: it ships no `.fx`,
  so its family cannot be identified this way.
- **Typed `data/...` literals checked against the exe (2026-11-25).** All 65 distinct `"data/..."` strings in
  `src/` were compared with every ASCII/UTF-16 string in `Anno1800.exe`. 31 are exact engine strings, 7 are
  prefixes of an engine string, and 27 are not in the exe. Of the 27:
  - **The engine's own name under its texture rule.** `blue_noise_32_0.dds` is the engine's
    `data/graphics/effects/noise/blue_noise_32.png` (0x14520a9c0, loaded at 0x141e66874) after the
    `<stem>_0.dds` rule. `IslandRenderDependencies.BlueNoiseEnginePath` now holds the engine name, and the
    file is read through `Core/Games/EngineTextureName` (one implementation of `FUN_141ec11f0`;
    `EngineWaterTextures.Read` uses it too).
  - **Anno 117 profile paths.** `data/base/graphics/engine/...` names are 117 exe strings (`noise_3d.dds`
    0x145595e30, `waves_small_y.dds` 0x145597c60, `foam01.psd` 0x14559cfa0, `noise01.png` 0x145595f20,
    `noise_tex_3_16.png` 0x145595ea0). The 117 profile's `_0.dds` forms are **not** backed by a 117 name
    rule: the 117 exe has no `_%u.dds` format, and its one `.dds` format is `%ls%d/%ls.dds` (0x14557d860).
    They stay as stated, NOT FOUND as a rule. The water pass's typed 117 `noise_3d.dds` fallback now comes
    from the island's profile (`GameProfile.Paths.EngineTextures.Noise3D`).
  - **A placeholder folder list was a wall, now removed.** `IslandPlacementAssets.IsDevPlaceholderPath` treated
    anything under `data/dev/graphics/placeholder/`, `data/graphics/ui/placeholder/` or `test_data/` as
    non-drawable without looking. The archive ships 397 files in `data/graphics/ui/placeholder/`
    (52 `.cfg`, 52 `.bfg`, 52 `.ifo`, 235 `.dds`, 6 `.rdm`), and islands place them through assets.xml:
    `herd_goat.cfg` 135 references, `herd_deer.cfg` 128, `herd_crocodile.cfg`, `herd_bear.cfg`, `herd_gorilla.cfg`.
    The test is now "does the file ship" (`source.TryFind`). A direct cfg that does not ship (`test_data/...`)
    still yields to a shipped assets.xml record, and is otherwise reported as Missing with its path.
    Removing the folder test made two placeholder markers appear on `colony01_c_01` that the game does not show
    (a herd marker on the water, a quest spawn box on the beach). The asset data says why, so visibility now
    comes from it (`Sequence/AssetMeshVisibility.cs`):
    - `constraint_dummy.cfg` belongs to GUID 101476 `S03_Letter1_Spawnpoint` (`PositionMarker`, `QuestObject`),
      whose asset sets `Mesh/InitialVisibility 0`. `properties-toolone.xml` describes that value as "invisible on
      map load".
    - `herd_dolphin.cfg` belongs to GUID 1001792, a `FishShoal` (the game spawns `dolphin.cfg` units from
      `AnimalCFGs`). Its `<Mesh />` is empty, and the `FishShoal` template sets `Mesh/OnlyVisibleInEditor 1`.
    - Engine reads: one function, 0x1422b25a0. `OnlyVisibleInEditor` is loaded at 0x1422b2831 (string
      0x1452e68f0) and `InitialVisibility` at 0x1422b2971 (0x1452e6928), both through 0x140077d90 with
      `R9 = 0`. The engine opens `assets.xml`, `properties.xml` and `templates.xml` together at
      0x1400e0ea8 / 0x1400e0ecf / 0x1400e0ef6.
    - Defaults: 15 templates set `OnlyVisibleInEditor`; `properties.xml` `DefaultValues/Mesh/InitialVisibility`
      is 1. The order asset → template → property default → reader 0 is INFERRED.
    - 470 assets set `InitialVisibility 0` and 73 set `OnlyVisibleInEditor 1`.
- **Deepseek's game-log reading checked (2026-11-25).** The logged `.psd` open failures (`data/maps/grass_02_norm.psd`,
  `.../cdlc14/.../water_plane_01_norm.psd`) name folders where nothing ships in any form. The same stems ship as
  `_0.dds` elsewhere: `data/cdlc12/graphics/buildings/ornamental/grass_system/maps/grass_02_norm_0.dds` and
  `data/graphics/effects/water/water_plane_01_norm_0.dds`. These are wrong-folder references; they do not show
  that the engine skips the `<stem>_0.dds` rule (`FUN_141ec11f0`, proven).
  - **Tool and viewer chrome, left as is:** the camera presets in `SettingsDump`, `2052503.sp` in
    `IslandFileAudit`, and the loading-screen fonts, logos and brush strokes.
  - **`water_ocean.fx`.** No exe string names it. Deepseek's ocean area.
  - **Open:** the `data/[A-Za-z0-9_./\-]+` pattern in `GameLoader.EmbeddedPaths`. It only labels unresolved
    names found inside `.rdm` bytes and never decides a load, but it is still a typed character class.
- **`data_exe_index.py` missed UTF-16 strings packed after an ASCII string.** The search required two NUL bytes
  before a UTF-16 string, so `%ls_%u.dds` (0x14520d238, after `"%d\t\0"`) was invisible. It now requires one
  NUL plus the even-offset check. `--names <exe> <names.tsv> <out.tsv>` was added: for every name it gives the
  `.pdata` function that contains each site. For a log/assert string that is usually the named method, which is
  how `CSession::LoadIsland` resolves to 0x141dbeb20.
- **Waterfall emitters were placed without the object's rotation (fixed 2026-11-25).** `WaterfallScene` added
  each emitter's `ORIENTATION_TRANSFORM` `Position` to the object position as `position + offset * scale`,
  without the object's rotation. The shipped offsets are up to (0.27, 7.28, 0) (`waterfall_01.cfg`), and
  `colony01_c_01`'s 230 waterfall objects (GUID 100961) tilt up to 44.6°. The error was a median 0.97 m, p90
  4.0 m and max 20.1 m (worst: the object at (306.4, 22.8, 491.9), scale 3.63). Now
  `position + R * (offset * scale)`. The data itself is right: every waterfall object lies within 7.1 m of a
  river knot (median 1.45 m). Before/after: `docs/anno1800/audit/screens-2026-11-25/waterfall-worst-before-after.png`.
