# The engine's own readers and tools (Anno1800.exe)

Game: 1800        Topic: readers
Status: current
Last verified: 2026-11-07 (mtime)
Supersedes: -        Superseded by: -

This is the inventory of the code paths that read shipped data, named by the engine's **own log
strings** (the only naming source that works on this binary: no PDB, and RTTI names are obfuscated).
Each row cites the address of the string in `.xtext`. A row is a **lead** unless a decompiled
function with instructions is shown; the "state" column says which.

Regenerated from the raw string scan (`%TEMP%\opencode\annore\inventory\strings.tsv`).

## 1. Format readers

| engine function | string address | reads | state |
|---|---|---|---|
| `rdsdk::CInOutBinary::ReadFromFile` | `0x145050dd8` | the base binary stream every `rd3d`/`rdgs` serializer sits on | string only; the paired `WriteToFile` is `0x145050e68` |
| `rdsdk::CResourceHandler::LoadResourceDirectImpl` | `0x1452a1048` | one file out of the mounted archive | string only |
| `rdsdk::CZipArchive::Open` | `0x145053110` | ZIP containers (`CZipArchive::Save` is `0x145053038`) | string only |
| `rdsdk::CEXRLoader::Load` | `0x1452a6580` | `.exr` | string only |
| `rd3d::CTerrainIsland::SerializeBinary` | `0x1452014f8` | island `rd3d.data` header (the reader chain starts at `0x141dd6890`) | **confirmed** — `docs/anno1800/readers/READER-RD3D-HEADER.md` |
| `rd3d::CSession::LoadIsland` | `0x1452010a8` | one island bundle | string only |
| `halo::CSceneLoader::LoadSceneInternal` | `0x1454c4d40`, `0x1454c4de0` (lambdas) | scene graph | string only; the named function is not resolved |
| `rdgs::CGameObjectMapSerializer::LoadBinaryAdd` | `0x145112590` | `gamedata.data` object placements | **confirmed** — `docs/anno1800/readers/READER-GAMEDATA.md` |
| `rdgs::CGameSessionLoader::LoadGameSessionInternal` | `0x1450c5d60` | session document | string only |
| `rdgs::CMetaGameObjectManager::SerializeBinary` | `0x1450f76b0` | metagame objects | string only |
| `rdgs::CGUIDVariation::LoadFcFile` | `0x145112930` | `.fc` | string only |
| `rdgs::CGameToolOneDataHelper::LoadScenario` / `LoadScenarioFinalize` | `0x1450ff2a0`, `0x1450ff268` | ToolOne scenario data | string only |
| `rd3d::CPostSequenceCompiler::ParseDefinesString` | `0x14520f618` | the `@defines` block of a `.pfx` post chain | string only |
| `rdnet::CBufferedSerializer::Read` | `0x145057bd0` | network blobs (not a shipped format) | string only |

Already exe-derived, with decompiled functions, in their own documents:

- **FileDB** — `FileDb_*` primitives `0x140098ec0…0x14009dca0`, node walker `0x140098930`
  (`docs/anno1800/readers/READER-FILEDB.md`).
- **`.ctt` height pages** — `CHeightPage::DeserializeCTT` `0x141dd11e0`, `GetHeight` `0x141dd8730`.
- **`.tmc` mesh pages** — entry `0x141ddcbe0` → `0x141ddbe80` → `0x141e238b0` → `0x141ddecd0`.
- **`.dds`** — format decision `0x141db9090`.
- **`.rdm`** — `FUN_144286700` plus five cited sites.
- **`.prp` / `.cfg`** — tokeniser `0x14008eb40`, tree `0x14008c860`, material set `0x141d0a860`.
- **compiled effects `.fxo`** — `docs/anno1800/readers/READER-FXO.md`.

## 2. The editor / tools inside the executable

The retail exe still contains the in-house editor and its tool services. These are not readers, but
they are the "tools in the exe" and they are what the reference editor preview was built against.

| tool | evidence |
|---|---|
| `CToolOneManager` (the asset/gameplay tool bridge) | `0x145077d30`; `rdgs::CToolOneManager::SetVariable` `0x1450c9c18`; property `0x14516ab80` |
| `CToolOneManagerTextSource` | `0x145167ee8`, `0x145153148` |
| `CGameToolOneDataHelper` | `0x1450fef18`, `0x1450ff2a0`, `0x1450ff268` |
| `Scenario3_Editor` / `Scenario3` editor mode | `0x14506df50`, `0x14506d79c` |
| Editor object model | `EditorObject` `0x1450d6218`, `AddToEditorObjectGrid` `0x1452f3258`, `IncludeEditorObjects` `0x1450feb18`, `EditorSavedCameraStates` `0x1450e0eb8`, `EditorChunkID` `0x14510d938`, `EditorFlag` `0x14510d948` |
| Build-tool toggles (`OpenBuildTools`, `ToggleBuildToolMode`) | `0x145079580`, `0x145079de8` |
| `rdui::CTradeRoutesEditorObject`, `rdui::CSessionTransferEditorObject` | `0x1453e4e58`, `0x145443db8` |
| `Phoenix::Tools` | `0x14504e7d8` |

## 3. What the viewer may still implement itself

Nothing on this list. A format is either read through a function derived from the binary (row
"confirmed") or it is reported `NOT FOUND`; a spec-derived decoder is labelled as such in
`docs/anno1800/readers/READER-INVENTORY.md` §1.
