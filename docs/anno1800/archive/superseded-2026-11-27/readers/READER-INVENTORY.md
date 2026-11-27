# Reader inventory — every format the game ships, and where our reader comes from

Game: 1800        Topic: readers
Status: current
Last verified: 2026-11-07 (mtime)
Supersedes: -        Superseded by: -

Measured, not remembered. Method:

```
RdaConsole list "<gameFolder>" --all        # walks all 38 .rda in maindata
```

Result: **441,373 files across 115 distinct extensions** (plus 6,439 extension-less files).

---

## 1. Provenance vocabulary

| label | meaning |
|---|---|
| **exe** | the reader cites a decompiled address in `Anno1800.exe` |
| **spec** | the reader follows a published format spec (RDAExplorer wiki, FileDBReader wiki, DXGI) |
| **shipped** | the reader was derived from the shipped data files themselves |
| **tool** | decoding is delegated to a depended-on tool (texconv, BBDom) that must not be modified |
| **none** | no reader; the format is not read at all |

A reader marked **shipped** or **spec** is not wrong — it is simply not *proven from the binary*.
AGENTS.md wants that distinction stated rather than blurred.

---

## 2. The formats the renderer actually needs

| ext | count | what | reader | provenance |
|---|---:|---|---|---|
| `.dds` | 160,374 | textures | `DdsHeader`, `DdsFormatTables`, `DdsTexture` (CPU block/mask decode), `GpuTextureDecode` (BC7/BC6H) | **exe** — the format decision is `0x141db9090` (`docs/anno1800/readers/READER-DDS.md` §3); the published DXGI names are **spec** |
| `.ctt` | 52,547 | terrain height pages | `HeightPageTerrain`, `CoarseHeightSampler` | **exe** — `CHeightPage::DeserializeCTT` `0x141dd11e0`, `GetHeight` `0x141dd8730`, `UploadPages` `0x141dd41c0`, `Materialize` `0x141dd1b30` |
| `.tmc` | 26,339 | terrain mesh pages | `MeshPageReader` (`IslandPages.cs`), `NuggetVertexCodec` | **exe** — `0x141ddcbe0` read entry, `0x141e14700` page handler, `0x141e280e0` per cluster, `0x141ddecd0` attributes, vertex stride `141ddf2dd`, index `141cf8770` (see `docs/anno1800/readers/READER-TMC.md`, `docs/anno1800/readers/READER-TMC-MESH.md`) |
| `.rdm` | 23,790 | prop meshes | `RdmMesh` | **exe** — `FUN_144286700` + 5 cited addresses |
| `.prp` | 3,405 | prop display descriptors | `PropDescriptor` | **exe** — `0x141f05280` (Prop fields), `0x141ca9ff0` (material flags), `0x141cda081` (`DOUBLE_SIDED`), grammar `0x14008eb40` + `0x14008c860` |
| `.cfg` | 7,927 | object / model configs | `PropDescriptor` tokeniser | **exe** — same grammar (`0x14008eb40` tokeniser, `0x14008c860` tree, `0x141d0a860` material-set loader) |
| `.png` | 979 | images | `StbImageSharp` | **exe-confirmed library** — the engine links stb_image (`"bad png sig"`, `"bad IHDR len"`, `"outofmem"`) |
| `.a7m` | 301 | island documents | `FileDb` + `AnnoMods.BBDom` | **exe** — the `FileDb_*` primitives `0x140098ec0…0x14009dca0` and the node walker `0x140098930` (`docs/anno1800/readers/READER-FILEDB.md` §1); the document parse itself is delegated to BBDom, a depended-on tool |
| `.a7minfo` | 301 | island document index | same | same |
| `.a7t` / `.a7tinfo` | 93 / 93 | template documents | same | same |
| `.fx` / `.fxh` | 89 / 67 | shader **sources** | compiled at runtime with DXC | **shipped** |
| `.fxo` | 56,832 (base) / 605,409 (all archives) | **compiled** shaders | `FxoEffect` (container), `FxoCatalog` (locate) | **measured from the shipped bytes** — every `.fxo` is a tag list (`0x8001` name, `0x8008` DXBC blob); 55,104 of 56,832 base-cache files carry real DXBC (`docs/anno1800/readers/READER-FXO.md`) |
| `.xml` | 415 | config / schema | `System.Xml` | n/a |
| `.json` | 864 | config | `System.Text.Json` | n/a |
| `.rda` | 38 | archives | `RdaArchive` | **spec** |
| `file.db` | 1 | index | `GameFileDatabase` | **spec**, checksum verified |

### Verification the project already holds for these

- island pages **63/63 `.ctt`**, **26/26 `.tmc`**
- population: **301** `.a7minfo` bundles exist; `IslandViewer --list-islands` returns **300 playable
  islands**, the 301st being the fixture `data/sessions/_benchmark/islands/benchmark_island/`
- reader audit over the whole population: `SequenceCore --island-audit "<game>" <csv>` with no island
  filter → **300 PASS, 1 FINDING** (the finding is the `data/sessions/_benchmark/` fixture, whose
  document omits `Terrain/MinMeshLevel` and `Terrain/Levels/None/HasMeshArray`)
- placement resolution: `IslandViewer --dump-props` over the full island list - the all-island run
  is in progress; a partial run found three islands naming paths the install does not carry, which
  are now reported as `RenderOmission  placement named-file not shipped`. The finished count is in
  `%TEMP%\opencode\island-material-all.csv`.
- render smoke: one headless frame per island plus at least one render per world size
  (64/128/192/256/320/384/768 WS) — gate table in `docs/anno1800/audit/ALL-ISLAND-TESTS.md`
- `file.db` v3: **442,067 live records**, 38 archives, checksum verified
- props on `moderate_3rdparty06_01`: **99 descriptors, 99 `.rdm`, 1,848 instances, 93,426 unique vertices, 88,873 triangles**
- **40/40** diffuse textures resolved

---

## 3. Shipped but deliberately not read

| ext | count | why not |
|---|---:|---|
| `.wem` | 70,997 | Wwise audio — nothing to render |
| `.fxo` | 56,832 | compiled shaders — we compile the shipped `.fx`/`.fxh` **sources** instead, which is stronger evidence than reading compiled blobs |
| `.ifo` | 10,206 | see `docs/anno1800/readers/READER-UNREAD-FORMATS.md` |
| `.bfg` | 7,885 | see `docs/anno1800/readers/READER-UNREAD-FORMATS.md` |
| `.brp` | 3,424 | low-poly prop data (`CLowPolyData` `0x141cd9050` is known) |
| `.py` / `.pyc` | 2,185 / 2,151 | game logic scripts |
| `.fc` | 2,017 | see `docs/anno1800/readers/READER-UNREAD-FORMATS.md` |
| `.rdp` | 307 | see `docs/anno1800/readers/READER-UNREAD-FORMATS.md` |
| `.a7me` | 258 | see `docs/anno1800/readers/READER-UNREAD-FORMATS.md` |
| `.bk2` | 90 | Bink video |
| `.bnk` | 59 | Wwise sound banks |
| `.lua` | 31 | scripts |
| `.ani` | 30 | animation |
| `.ttf` / `.ttc` | 18 / 5 | fonts (the overlay rasterises the system font instead) |
| remainder | < 30 each | certs, web assets, tooling leftovers |

---

## 4. The remaining gaps, ranked

1. **`.tmc`** — the terrain mesh-page reader is decompiled (`docs/anno1800/readers/READER-TMC.md`,
   `docs/anno1800/readers/READER-TMC-MESH.md`): the engine copies the 16-byte vertex and 2-byte index buffers
   verbatim and interprets no field. What remains open is the engine's GPU input layout (the file
   stride is 16; the IA descriptor was not located). → `docs/anno1800/readers/READER-TMC-MESH.md` UNKNOWN 1
2. **`.dds`** — 160,374 files. The header parse and the format decision are ours and match the
   engine (`0x141db9090`); BC1/BC3/BC4/BC5 and uncompressed data are decoded on the CPU
   (`DdsTexture.cs`), BC7/BC6H are decoded by D3D12 (`GpuTextureDecode.cs`). → `docs/anno1800/readers/READER-DDS.md`
3. **`.a7m` / `file.db`** — the FileDB v3 layout is exe-derived (`FileDb_*` primitives, the node
   walker `0x140098930`, footer `0x140099120`); the document parse is delegated to BBDom, so a
   BBDom divergence from that layout is the remaining risk. → `docs/anno1800/readers/READER-FILEDB.md`
4. **`.rda`** — spec-based by design; AGENTS.md names it a depended-on tool.
5. **`.prp` / `.cfg`** — the tokeniser cites three addresses but has no nesting-depth bound.

---

## 5. Per-format documents

| doc | covers |
|---|---|
| `docs/anno1800/readers/READER-TMC.md` | terrain mesh pages |
| `docs/anno1800/readers/READER-DDS.md` | textures, DXGI formats, sRGB decision, mip/array handling |
| `docs/anno1800/readers/READER-FILEDB.md` | island documents, file.db layout, prop config grammar |
| `docs/anno1800/readers/READER-UNREAD-FORMATS.md` | `.ifo`, `.bfg`, `.brp`, `.fc`, `.rdp`, `.a7me`, `.fxo`, `.wem`, `.bnk` |
