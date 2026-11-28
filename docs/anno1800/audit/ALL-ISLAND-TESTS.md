# All-island test gates

Game: 1800        Topic: gates
Status: active
Last verified: 2026-11-27 (last gate table update)
Supersedes: -        Superseded by: -

Population: **300 playable islands** (`IslandViewer --list-islands`), plus the
`data/sessions/_benchmark/...` fixture, which is audited and reported but not playable.
One island is not a test; every gate below runs the whole population.

Game: `C:\Program Files (x86)\Steam\steamapps\common\Anno 1800\maindata`
Index: `file.db` v3, **442,067 live files**, **38 archives** (`data0..data33` + `de_de0`,
`en_us0`, `fr_fr0`, `ru_ru0`).

| # | gate | scope | result | report |
|---|---|---|---|---|
| 1 | reader audit (`SequenceCore --island-audit`, no filter) | 301 `.a7minfo` | **300 PASS, 1 FINDING** | `%TEMP%\opencode\island-audit-all.csv` |
| 2 | archive/index audit (`SequenceCore --archive-audit`) | 38 archives, 442,067 records | **0 missing in merge, 0 duplicate paths, 0 different location** | console |
| 3 | DDS inventory (`DdsAudit`) | 160,374 `.dds` | **0 unreadable**, 20 format classes | `docs/anno1800/ANNO1800-05-TEXTURES-DDS-PNG.md` |
| 4 | island page inventory (live index) | 301 island folders | **301/301 ship tint pages and mesh pages** | `%TEMP%\opencode\island-page-inventory.csv` |
| 5 | size classes (one render per world size) | 7 sizes | 6 of 7 sizes rendered on the pre-final binary; re-run pending | `%TEMP%\opencode\size-*.png` |
| 6 | scene / material / placement load (`--dump-props`) | 300 islands | **running** (restarted after a server restart; the cancelled run reached 200/300 with 1 finding - `campaign_moderate_enemy01_01`, one stale `.cfg` material path) | `%TEMP%\opencode\island-material-all.csv` |
| 7 | full render smoke with tint (`--screenshot`, 64x64) | 300 islands | **running** on the current binary; the earlier cancelled run reached 23/300 with every frame captured, and its `NOT FOUND mesh page ... 0 with data` lines are now the classified empty-page `RenderOmission` (see findings) | `%TEMP%\opencode\island-render-all-tint.csv` |
| 8 | RDA archive analysis (`data0..data33`) | 33 archives | **done** | `docs/anno1800/audit/RDA-DATA-00-11.md`, `RDA-DATA-12-22.md`, `RDA-DATA-23-33.md` |

## 1. Reader audit

`SequenceCore --island-audit "<game>" island-audit-all.csv` reads every `.a7minfo`, its
`rd3d` terrain document, the level/tint/height page ladders, the material map, the placement
extent and the height-page vertex bands.

- 300 PASS.
- 1 FINDING: `data/sessions/_benchmark/islands/benchmark_island/benchmark_island.a7m` -
  `Terrain/MinMeshLevel` and `Terrain/Levels/None/HasMeshArray` are absent and the reader
  substitutes 0, which it reports. The fixture is not a playable island.

## 2. Archive / index audit

`SequenceCore --archive-audit "<game>"`:

```
file.db 442,067 live record(s)
merged  441,372 live record(s)
missing in merge 0  virtual .a7m member 695  extra in merge 0  different location 0  resident skipped 5,278
```

## 3. DDS inventory

`DdsAudit "<game>" --out docs/anno1800/ANNO1800-05-TEXTURES-DDS-PNG.md` reads the header of every shipped
`.dds` through the editor's own index and reader:

- **160,374** `.dds`, **39,222,297,477 B**, **0 unreadable headers**.
- 87,564 `DX10 BC7_UNORM` (the material/prop pages), 69,658 `DXT1` 512x512 one-mip (the tint
  pages), 2,562 `DXT1` with mips, 423 `BC4U`, 62 `DXT5`, plus BC6H, R8G8, R8G8B8A8 and
  uncompressed 8/32-bpp.
- Every shipped format has a named decoder or a named omission; the mapping is in
  `docs/anno1800/ANNO1800-05-TEXTURES-DDS-PNG.md`.

## 4. Island page inventory

From the live index, per island folder:

- `tintmaps/<level>/*.dds`, `meshes/<level>/*.tmc`, `normalmaps/<level>/*.ctt`;
- **301/301** island folders ship at least one tint page and at least one mesh page, so a
  "no tint page resolved" or "no terrain" run is a viewer defect, not an empty island;
- shipped tint ladders: 111 islands `0/1/2/3/4/5`, 105 `0/1/2/3`, 54 `0/1/2/3/4`, 28 `0/1/2`,
  3 `0/1/2/3/4/5/6`. Every island ships level 0.

## 5. Size classes

World sizes and island counts (from the reader audit):

| world WS | islands | level-0 tint atlas |
|---:|---:|---:|
| 64 | 28 | 2048x2048 |
| 128 | 105 | 4096x4096 |
| 192 | 41 | 6144x6144 |
| 256 | 13 | 8192x8192 |
| 320 | 81 | 10240x10240 |
| 384 | 29 | 12288x12288 |
| 768 | 3 | 24576x24576 (above the D3D12 16384 edge, so level 1 = 12288x12288) |

One render per size class is the minimum; the full render loop covers all 300.

## 6-7. Placement load and full render

Both loops run the same binary and the same `<game>\maindata` source. A row is `PASS` only
when the frame is captured and no material/texture/placement reference is unresolved. The
only accepted non-zero counts are the printed `RenderOmission` classes (dev/test
placeholders, CLOTH, DECAL, LIGHT, runtime markers, unshipped LOD/stale paths).

## Failures this population run found (all fixed)

1. Nested `<Files><ConfigType>FILE` boat configs were not followed - `moderate_c_01` drew
   121 of 127 meshes.
2. `CLOTH`, `DECAL`, `LIGHT` and `test_data/` / `data/dev/graphics/placeholder/` assets were
   counted as unresolved references.
3. Runtime-marker GUIDs absent from `assets.xml` were counted as unresolved.
4. `DynamicVariation/ConfigFilename` was ignored as the direct cfg source.
5. The near grid was fixed at `0.5 WS` for every island; it now derives the spacing from the
   island span and a printed 600,000-vertex budget (602,176 vertices at 0.083-0.991 WS).
6. The tint atlas requested level 0 unconditionally; a 768 WS island needs 24576x24576, above
   the D3D12 16384 max 2D texture edge. It now uses the finest shipped level that fits and
   says so.
7. Paths named by shipped `.cfg`/`.prp` documents and not present in the install (a stale
   `bushes_africa/` path, an unshipped `_lod0.rdm`) were counted as unresolved references;
   they are now a separate `named-file not shipped` RenderOmission with the path printed.
8. `SequenceVerification` failed step 9 on `campaign_moderate_player01_01` because that island
   declares no `VegetationPropSetName` at all (its `GameSessionManager/SessionSettings` carries
   only `GlobalAmbientName` and `PlayableArea`). An absent name is a property of the document,
   not a failed lookup, so the step now passes with "no vegetation set to verify"; a name that
   is declared but not listed in `prop_sets.xml` still fails. The verifier also reads the nested
   `GameSessionManager/SessionSettings/VegetationPropSetName` key the loader reads.

## Findings classified during the run

- **Empty shipped mesh page - classified as a RenderOmission.** `moderate_dst_04/05/06` and
  `colony03_a01_01/03/04` ship level-2 `.tmc` pages with 1,024 chunk nodes, 1,024 carrying
  `Vertices`+`Indices` and **0 carrying data**. Verified on `moderate_dst_04 meshes/2/0x1.tmc`:
  21,622 B, `chunks 1,024, max index -1, no stride` (`SequenceCore --mesh-stats`), against a filled
  page of the same level (`moderate_3rdparty06_01 meshes/2/0x0.tmc`: 828,347 B, `max index 88,
  stride 16`). The island's own coverage report says 244 of 2,304 node tiles are touched by
  level-2 chunk bounds, so these pages lie outside the built content. The viewer now prints
  `RenderOmission  mesh page ... the file is present and every chunk has zero payload, so this is
  an empty shipped page, not a lost page`, and the frame is built from the `.ctt` height pages.
- **Stale material path in a shipped `.cfg`.** `campaign_moderate_enemy01_01` resolves
  `construction_site_01.cfg`, whose `<cModelDiffTex>` is
  `data/graphics/buildings/public/world_fair/world_fair_02/maps/world_fair_02_diff.psd`. No
  `<stem>_0.dds` exists in that directory (the `buildings/public/world_fair` directory is not in the
  index at all); the shipped texture is
  `data/graphics/campaign/buildings/tunnel/maps/world_fair_02_diff_0.dds` (1,398,276 B, plus
  `_1.._4`). The document points at a directory the install does not carry, and no shipped file
  maps the old path to the new one, so the viewer reports it as one unresolved `cModelDiffTex`
  rather than guessing a relocation. Counted by the all-island `--dump-props` run.
