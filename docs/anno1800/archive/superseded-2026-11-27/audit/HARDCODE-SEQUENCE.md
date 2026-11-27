# Hardcode audit — `src\IslandEditor.Sequence\*.cs`

Game: 1800        Topic: audit
Status: current
Last verified: 2026-11-07 (mtime)
Supersedes: -        Superseded by: -

Scope: the 47 `.cs` files directly in `src\IslandEditor.Sequence` (no subfolders). Nothing outside
this folder was modified except the audit document itself. The audit follows AGENTS.md §"No hardcoded content. Read the shipped data."

Each row is one literal or predefined value. The **class** column uses the three permitted kinds:

| class | meaning |
|---|---|
| **format** | binary-format constant, with the shipped reader/engine line that defines it |
| **shipped** | a name/path/field the game itself declares (profile, schema, shipped file) |
| **rule** | viewer/loader/audit rule derived from the frame/device/input, never island content |
| **neutral** | identity for missing data (0 / 1 / identity), now printed as `NOT FOUND`/`RenderOmission` |

## Verification

- Build: `dotnet build src\IslandEditor.Sequence\IslandEditor.Sequence.csproj -p:BaseOutputPath=C:\Users\vadim\AppData\Local\Temp\opencode\build-seq\`
  → **succeeded, 0 warnings, 0 errors**.
- Run against the real install (`C:\Program Files (x86)\Steam\steamapps\common\Anno 1800\maindata`):
  - default sequence `moderate_3rdparty06_01`: `checksum.db Verified`, 10/10 sequence steps pass.
  - `--stream moderate_3rdparty06_01`: 9/9 steps pass; S3 prints the reader's 1,048,576 B chunk.
  - `--height-mesh moderate_3rdparty06_01`: sampler self-test passes; the derived last-texel probe
    prints `(127.9,127.9)` as before.
  - `--boot`: `checksum.db ... 32 B` (now read from the file, not typed) and the same user-config path.
  - `--island-origin colony01_m_06`: bundle and all 417 pages in `data24.rda`, 0 pages in a later
    archive — the control case in `docs\anno1800\engine\ARCHIVE-ORDER.md:131-134`.
  - `--latest-audit`: 98 islands with pages in an archive later than their bundle.

## Fixed

| file:line | literal before | meaning | source / class | why fixed |
|---|---|---|---|---|
| `Program.cs:102-103` | `page.Archive >= 22` | called `data22+` the "patch archives" | no shipped field marks base vs patch; `file.db` only gives `ArchiveFiles` order (**shipped**, `docs\anno1800\engine\ARCHIVE-ORDER.md:26-28`) | install-specific ordinal typed into the viewer. Replaced by the data-derived relation `page.Archive > bundleEntry.Archive`, printed with its rule. |
| `Program.cs:192-226` | `file.Archive >= 22` | same patch boundary in `--latest-audit` | same | same. Now `file.Archive > bundleArchive` of the island's own `.a7m`; the bundle→archive map is built from `file.db` itself. |
| `Program.cs:629-630` | `Bin/Win64/Anno1800.exe` | executable used to find the checksum salt | **shipped**, `GameProfiles.cs:20` (`GameInstallEvidence("Bin/Win64/Anno1800.exe", …)`) | the profile already carries it; now `install.Profile.Install.ExecutableUnder(gameFolder)`. `Verify()` already reports `ExecutableMissing` for an absent file, so the old `Directory.Exists` probe was redundant. |
| `StreamingSequence.cs:64-65` | `Bin/Win64/Anno1800.exe` | same | **shipped**, `GameProfiles.cs:20` | same fix as `Program.cs`. |
| `StreamingSequence.cs:105-106` | `bootRead == 3`, `"{bootRead}/3"` | number of boot documents | **rule**: the count of the declared boot list | now `bootDocuments.Length`; a fourth boot document cannot silently pass. |
| `StreamingSequence.cs:133` | `nested.Files.Count == 2` | asserted every `.a7m` has exactly two members | observed on the corpus, not an engine rule (`docs\anno1800\island\ISLAND-PAGES.md:15`) | demoted to a report: `gamedata != null && rd3d != null`, member names printed. A third member no longer fails the sequence for no engine reason. |
| `GameBootSequence.cs:90` | `Documents\Anno 1800\config\engine.ini` | engine's user config | **shipped**, `EngineIni.cs:9-11,50-54` owns the same path | path is now `EngineIni.DefaultPath`; the product folder name is not retyped in Sequence. |
| `GameArchiveFiles.cs:91-96` | `32, 32` | `checksum.db` stored/size fields | **neutral**; the file's own length is the value | read with `new FileInfo(checksumPath).Length` (0 when absent). The former `32` was this install's value, not a format constant. |
| `SessionAudit.cs:35,44,86` | `GameProfiles.Anno1800.FileDb` | FileDB format for `.a7tinfo` / `.a7minfo` | **shipped**: the detected install's profile | a full-game walk has an install, so it now uses `GameInstall.Detect(gameFolder).Profile.FileDb`. |
| `NameCatalog.cs:39,57` | `GameProfiles.Anno1800.FileDb` | FileDB format for the name catalog | **shipped**: the detected install's profile | same fix. |
| `IslandRenderDependencies.cs:21` | `data/config/game/camera.xml` (`CameraConfigPath`) | default camera document | **shipped**, `GamePathTable.CameraFile = "config/game/camera.xml"` (`GameProfiles.cs:20`); the exe literal is `0x1450e0d30` (`docs\anno1800\engine\ENGINE-SEQUENCE-CONFIG.md:62`) | the profile is the single declaration; now `profile.Paths.GamePath(profile.Paths.CameraFile)`. The duplicate public const was removed (no other project referenced it). |
| `HeightFieldCheck.cs:253-275` | silent `return 1f` | `NodeSizeWS` fallback | **neutral** | every fallback path (no LOD row, absent field, wrong width) now prints `NOT FOUND ... neutral 1` before returning, so the size formula is visibly not the shipped one. |
| `HeightFieldCheck.cs:204-210` | `127.9f, 127.9f` | probe for "last texel" | **rule**: test probe derived from the shipped map | derived from `mapWidth/mapHeight` and `CoarseHeightSampler.TexelsPerWorldUnit`; the probe is no longer tied to a 128-unit island. (The `MapSize(128, 1f) → 257` self-test stays: it is a fixed fixture that checks the formula independently of the island.) |
| `SequenceVerification.cs:51-56` | `unitScale != "0"`, `mapWidth != "0"` | "is the header usable" | **neutral** check; the typed value is the source | parses the typed value and requires `> 0`; `"0.000000"`, `""` and `"0.0"` no longer pass. |
| `IslandSceneLoader.cs:59` | `/4 resolved` | count of map-image slots | **shipped**, `IslandPreviewAssets.Preference` (`Core\Models\IslandPreviewAssets.cs:25`) | now `IslandPreviewAssets.Preference.Length`. |
| `IslandSceneLoader.cs:96-118` | `activemapimage.png`, `gamemapimage_0.dds`, `mapimage_0.dds`, `mapimage` | the four map-image names | **shipped**, `Core\Models\IslandPreviewAssets.cs:17-23` | uses the constants; the wildcard stem is cut from `MapImagePngPattern`. |
| `IslandSceneLoader.cs:134-136,176-178` | `?? 0f`, `?? 0` | `UnitScale`, `GridWidth/Height`, material-map dimensions | **neutral** | replaced by `OrNeutral(...)` (`:691`), which prints `NOT FOUND <field>: the island document does not carry it; neutral 0`. |
| `IslandCorpus.cs:46,72,108-109,126-128` | `?? 0f`, `?? 0` | same header values in the CSV/histogram | **neutral** | missing cells now say `NOT FOUND`; the console prints how many islands lack each field instead of folding them into a `0` grid row. |
| `IslandPlacementAssets.cs:328,416,443` | alpha `1f` for a three-component colour | missing colour alpha | **neutral** (`Vector4.One` identity) | counted and printed: `N three-component value(s) got the neutral alpha 1`. The scale/quaternion engine defaults were already counted and printed. |
| `IslandDump.cs:174-190` | `128`, offsets `12/16/84`, `"DDS "` | DDS header fields | **format**: `src\IslandEditor.Dds\DdsHeader.cs:24` (base 128), `:116-117` (height +12 / width +16), `:122` (fourCC +84); engine only requires `0x80` bytes at `0x141db9179` | the constants are now named and cited in the method comment. |

## Kept and proven

### Binary-format constants

| file:line | literal | meaning | source |
|---|---|---|---|
| `IslandPages.cs:56` | `HeaderSize = 8` | `_CTT` = 4-byte magic + u32 uncompressed size | shipped page layout, class doc `IslandPages.cs:46-52` |
| `IslandPages.cs:59` | `_CTT` | compressed page magic | same; `5F 43 54 54` |
| `IslandPages.cs:176-184` | `NuggetVertexCodec.Stride`, `2` | vertex stride / index width | `0x141ddf2dd`, `0x141ddf2e3`, `0x141cf8770` (cited in `Measure` doc) |
| `IslandPages.cs:219-299` | v1 `u16 id`, v2/3 `int32 size + int32 id`, `0x8000` attribute flag, 7-bit length | FileDB node stream | `FileDbDocument` reader; the walk is documented at `:206-211` |
| `IslandSceneLoader.cs:25` | `PropIndexSize = 4` | one `PropGrid/Instances/None/Index` cell | shipped schema, Int32 (comment on the const) |
| `IslandSceneLoader.cs:643` | `>> 3`, `& 7`, `1` | `HasMeshArray` bit order | shipped FileDB bitmap; documented at `:617-643` |
| `IslandSceneLoader.cs:744-757` | `4`, `1` | int32 / bool field widths | shipped FileDB scalar widths; `Int`/`Single`/`Bool` |
| `IslandPlacementAssets.cs:163,201,270,275` | `24`, `32` | 3 / 4 little-endian f32 as 8 hex digits each | shipped FileDB float3/float4 payload form |
| `IslandCatalog.cs:80-82` | `4`, `8` | `MapSize` = two int32 | shipped `.a7minfo` field |
| `SessionAudit.cs:207-215` | `8`, `1`, `4` | 2-float position, byte rotation, int32 fertility | shipped `.a7tinfo` element fields |
| `IslandDump.cs:181` | `BaseLength = 128` | DDS header | see fixed row |
| `Program.cs:483-494` | `/256f`, `+32768` | world = raw/256 − 128; mesh uint16 = raw + 32768 | `HeightFieldCheck.cs:16-23`, `CoarseHeightSampler` (`0x141dd8730`) |
| `HeightFieldCheck.cs:137` | `+128f`, `*256f` | same height encoding | same |
| `HeightFieldCheck.cs:200-201` | `1/256`, `2` | raw step / texels per world unit | `0x141dd8730` port |
| `StreamingSequence.cs:55` | `Version is 2 or 3` | FileDB versions of `file.db` | `GameFileDbFormat` declares `[1,2,3]`; `file.db` is v2/v3 (`GameFileDatabase`) |

### Shipped names, paths and schema fields

| file:line | literal | meaning | source |
|---|---|---|---|
| `GameBootSequence.cs:36` | `benchmark.rda` | optional benchmark archive | engine literal `0x1400e0f28` / UTF-16 `0x1450552e0`; cited in the const comment |
| `IslandRenderDependencies.cs:20` | `data/graphics/effects/noise/blue_noise_32_0.dds` | cBlueNoiseTex base mip | engine path `0x14520a9c0` + `docs\anno1800\engine\ENGINE-POST-CONSTANTS.md §4` |
| `IslandRenderDependencies.cs:94-103` | 7 `*Texture` slots | material-set layers | shipped set header, `docs\anno1800\reference\testings\TERRAIN-MATERIAL-SET.md:19-28` |
| `IslandSceneLoader.cs:542-546` | `DiffuseFileName`, `HeightFileName`, `SpecFileName`, `NormalFileName` | terrain material texture slots | shipped material document, `docs\anno1800\engine\TERRAIN-BAKE.md:233-236` |
| `IslandSceneLoader.cs:405-417` | `graphics`, `config`, `shaders`, `sessions` | region marker in `RegionOf` | **rule**: path convention with no shipped field; it is one candidate in a fallback chain (exact → region → suffix) and degrades. Kept, documented as a convention. |
| `IslandSceneLoader.cs:261,428,434,454,461` | `data/` | game data root | `GamePathTable.DataFolder` (`"data"`); used as a string prefix in helpers that have no profile parameter |
| `GameIsland.cs:15` | `meshes` / `normalmaps`, `.tmc` / `.ctt`, `_gamedata` | island page layout | shipped page paths, `docs\anno1800\island\ISLAND-PAGES.md` |
| `IslandAssetIndex.cs:85-135` | depth `+1/+2/+3/+5` | `assets.xml` nesting | documented in the class remarks (8,802 shipped occurrences) |
| `IslandAssetIndex.cs:191` | `variation % files.Count` | variation selection | engine fallback branch (documented on the method) |
| `IslandPlacementAssets.cs:696` | five `c(?:Model\|Prop)(?:Diff\|Normal\|Metallic)Tex` keys | engine material texture keys | `docs\anno1800\island\PROP-MODELS.md §4.10` |
| `GameDataTree.cs:44`, `ManagerCatalog.cs:71` | `GameSessionManager/` | gamedata manager root | shipped `gamedata.data` tree |
| `IslandCatalog.cs:74,93` | `.a7minfo`/`.a7m`/`.a7me`, `EditorFile`, `FileVersion` | island info fields | shipped documents |
| `GameArchiveFiles.cs:92`, `GameBootData.cs:47-59` | `file.db`, `checksum.db`, `assets.xml`, … | boot document names | `GameFileDatabase.cs:40`, `GameFileChecksum.cs:43-44` |
| `IslandPacker.cs:43-260` | `package.xml`, `.prp`→`.brp` | packer manifest / shipped `.prp`+`.brp` pair | `package.xml` is the packer's own manifest (tool format); the `.prp`/`.brp` twin is shipped behaviour, `docs\anno1800\engine\ENGINE-STREAMING.md` §3. `IslandPacker` has no call site (dead code) |

### Viewer / loader / audit rules

| file:line | literal | meaning | rule |
|---|---|---|---|
| `StreamingSequence.cs:29` | `8 MiB` page budget | editor CPU page cache | declared through `RenderProvenance.DeclareBudget`; explicitly an editor budget, not the engine's 80 MiB (`docs\anno1800\engine\ENGINE-STREAMING.md:252-259`) |
| `StreamingSequence.cs:37` | `1 MiB` copy chunk | reader copy buffer | `RdaMemberReader.cs:12` `CopyChunkSize = 1048576`; now named and cited |
| `StreamingSequence.cs:189` | `+1 MiB` | fitting test budget | test fixture |
| `GameBootSequence.cs:31` | `8 MiB` retain limit | hashing-sink threshold | loader rule (assets.xml is ~289 MB) |
| `GameArchiveFiles.cs:19,21` | `.rdaindex`, `500` | cache extension / progress interval | loader rule; both are currently unused (dead constants, not content) |
| `GameArchiveFiles.cs:142,158` | `1048576` | file buffer | loader rule |
| `IslandGeometryAudit.cs:53` | `1e-3f` | extent tolerance | audit rule (shipped values are powers of two) |
| `IslandGeometryAudit.cs:56` | `VertexPageBudget = 4` | mesh pages decoded per island | sampling budget, documented in the class summary |
| `IslandGeometryAudit.cs:496-499` | `±1f` | vertex band tolerance | audit rule |
| `IslandPlacementAssets.cs:31` | `MaxChainFiles = 64` | reference-walk bound | loader loop guard |
| `IslandPlacementAssets.cs:203,218` | `1e-8f` | quaternion epsilon | numeric robustness |
| `IslandGeometryAudit.cs:163,171,265,294,299,460` | `Take(40/5/3/1)` | report/sampling caps | report rule |
| `IslandCorpus.cs:208`, `IslandPacker.cs:240,254`, `LinkageAudit.cs:159`, `ManagerCatalog.cs:114`, `SessionAudit.cs:143`, `Program.cs:227,331,704`, `IndexAudit.cs:57` | `Take(100/200/15/3/20/8)`, `25000` | report caps / progress interval | report rule |
| `IslandGeometryAudit.cs:312-313` | `(width − 1) / 2` | coarse-map world extent | engine identity (2 texels/unit, `MapSize`); documented at `:38-39` |
| `IslandGeometryAudit.cs:408-422` | second int32 of `WorldSize` | gamedata terrain extent | documented from shipped documents in the method comment |
| `HeightFieldCheck.cs:204` | `MapSize(128, 1f) → 257` | sampler self-test fixture | audit fixture, independent of the island |
| `HeightFieldCheck.cs:224-226` | `0.5f`, `0.12f`, `0.38f` | truncation probe offsets | audit fixture around the `(int)(2x+0.5)` boundary; `0.5f` is `1/TexelsPerWorldUnit` |
| `Program.cs:780` | `>= 16` | savegame payload head shown | display rule |

### Neutral identities (now printed)

| file:line | value | printed as |
|---|---|---|
| `IslandSceneLoader.cs:691-699` | `0` / `0f` | `NOT FOUND <field>: the island document does not carry it; neutral 0` |
| `HeightFieldCheck.cs:261-275` | `1f` | `NOT FOUND Terrain/Levels/None[...] ... neutral 1` |
| `IslandCorpus.cs:108-109,126-128` | `NOT FOUND` CSV cell + count | console line |
| `IslandGeometryAudit.cs:187-190,360-370` | `?? 0` / `?? 0f` | the audit reports them: `SilentDefaultFields` findings (`:99-114`) and "extent NOT derivable" (`:202-205`), so they are not silent |
| `IslandPlacementAssets.cs:443` | alpha `1` | console count |
| `IslandPlacementAssets.cs:376-430` | `Vector3.One`, `Quaternion.Identity`, `Vector4.One` | already counted and printed (`missingScale`, `missingOrientation`, `malformed*`), with the engine source (`IslandGameObject.Read`, `Floats.Scale/Quaternion`) |
| `GameIslandPage` / `GameSourceEntry` | `Archive = -1` | documented "folder-backed" sentinel, printed as `file` / `resident` |

## Not changed, and why

- `Program.cs` `--doc*` probes still use `GameProfiles.Anno1800.FileDb`: they decode one file the
  user names and have no install to detect a profile from. A comment at the first probe says so; the
  full-game walks (`SessionAudit`, `NameCatalog`) now detect the profile.
- `Path.Combine(gameFolder, "maindata")` appears in the CLI entry points. `maindata` is the install's
  archive-folder name declared by `GameInstallEvidence.ArchiveFolder` (`GameProfiles.cs:20`), and the
  fallback accepts a folder that already is `maindata`. This is a shipped folder name, not island
  content; the duplication is the S-25/S-28 class and is left for a profile-wide cleanup.
- `IslandSceneLoader.RegionOf` still lists four content folders (S-30). It is one candidate in a
  fallback chain and has no shipped field to read; replacing it with an index-existence test would
  misclassify `data/config/...` paths, so it stays and is labelled a convention.
- `docs\anno1800\engine\ARCHIVE-ORDER.md:73` still quotes `islands with pages in data22+ (patch archives): 116`.
  `--latest-audit` now prints the data-derived metric (`98` on this install: pages in an archive
  later than the island's own bundle). The doc is outside this task's folder scope and was not
  edited; it should be updated to the new label.
- `GameBootData.Summary()` prints the boot labels (`engine.ini`, `file.db`, `benchmark.rda`, …).
  They are display labels for the shipped files, not values used to read the game.

## Behaviour changes to be aware of

1. `--island-origin` and `--latest-audit` no longer classify archives by the ordinal `22`; both print
   "later than the bundle" with the `ArchiveFiles`-order rule. On this install `--latest-audit`
   reports 98 islands (the old fixed-`22` metric reported 116, including islands whose bundle itself
   lives in a patch archive).
2. `StreamingSequence` S4 now passes when the bundle carries `gamedata.data` + `rd3d.data` even if it
   also carries a third member; the member list is printed.
3. `IslandSceneLoader` now prints `NOT FOUND` for an absent `UnitScale`/`GridWidth`/`GridHeight`/
   material-map dimension instead of silently substituting `0`.
4. `SequenceVerification` step 5 now rejects a non-positive `UnitScale`/`MaterialMapWidth` instead of
   comparing their text to `"0"`.
