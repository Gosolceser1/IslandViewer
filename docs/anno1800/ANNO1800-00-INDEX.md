# Anno 1800 — subsystem documents (entry point)

Game: 1800        Topic: index
Status: current (2026-11-27)
Last verified: 2026-11-27

One document per subsystem. Each starts with a §0 section map (old document § → new §), labels every claim
CONFIRMED / INFERRED / OPEN / NOT FOUND, and ends with §C corrections, §O open items, §N not carried and §Z
proposed gap-ledger rows. Have/missing is tracked in one place only: [`audit/ANNO1800-GAP-LEDGER.md`](audit/ANNO1800-GAP-LEDGER.md).
The 297 superseded sources are in `archive/superseded-2026-11-27/` (a pointer stub stays at each old path; list in
`docs/MOVED.md`). Plan and inventory: `docs/process/ANNO1800-DOCS-CONSOLIDATION-PLAN-2026-11-27.md`.

| # | document | lines |
|---|---|---:|
| 01 | [containers: `file.db`, RDA, FileDB, maindata map](ANNO1800-01-CONTAINERS-FILEDB.md) | 1,472 |
| 02 | [PseudoXML](ANNO1800-02-PSEUDOXML.md) | 37 |
| 03 | [`.cfg` object configs, `.prp`, decals](ANNO1800-03-CFG-OBJECT-CONFIG.md) | 886 |
| 04 | [`.rdm` mesh and skeleton, LowPolyData, animation](ANNO1800-04-RDM-MESH-SKELETON.md) | 936 |
| 05 | [textures: DDS, PNG, upload](ANNO1800-05-TEXTURES-DDS-PNG.md) | 2,889 |
| 06 | [shaders and `.fxo`](ANNO1800-06-SHADERS-FXO.md) | 2,254 |
| 07 | [island documents (`gamedata.data`, `rd3d.data`, sessions)](ANNO1800-07-ISLAND-DOCUMENTS.md) | 4,862 |
| 08 | [load sequence, command stream, streaming](ANNO1800-08-LOAD-SEQUENCE-STREAMING.md) | 1,323 |
| 09 | [terrain pages, mesh, node tree, LOD](ANNO1800-09-TERRAIN-PAGES-MESH.md) | 1,631 |
| 10 | [terrain materials, bake, surface shader, tint](ANNO1800-10-TERRAIN-MATERIALS-BAKE-TINT.md) | 1,740 |
| 11 | [vegetation](ANNO1800-11-VEGETATION.md) | 1,200 |
| 12 | [props: placement, shading, delivery](ANNO1800-12-PROPS-RENDER.md) | 1,104 |
| 13 | [water](water/ANNO1800-WATER.md) (parts A–K, S, R, E) | 10,917 |
| 14 | [lighting, atmosphere, post](ANNO1800-14-LIGHTING-ATMOSPHERE-POST.md) | 1,331 |
| 15 | [shadows](ANNO1800-15-SHADOWS.md) | 908 |
| 16 | [renderer core](ANNO1800-16-RENDERER-CORE.md) | 5,280 |
| 17 | [graphics settings](ANNO1800-17-GRAPHICS-SETTINGS.md) | 3,880 |
| 18 | [camera, window, input](ANNO1800-18-CAMERA-WINDOW-INPUT.md) | 2,858 |
| 19 | [performance](engine/PERFORMANCE.md) | 3,130 |
| 20 | [exe map, RE corpus, tooling](ANNO1800-20-EXE-MAP-TOOLING.md) | 1,729 |
| 21 | [PHX UI](ANNO1800-21-PHX-UI.md) | 589 |
| 22 | [formats the viewer does not decode, sound](ANNO1800-22-UNREAD-FORMATS-SOUND.md) | 928 |
| 24 | [island port 1800 ⇄ 117](ANNO1800-24-PORT-1800-117.md) | 261 |
| 25 | [viewer literals audit (code)](ANNO1800-25-VIEWER-LITERALS-AUDIT.md) | 2,905 |

Live documents linked as primary, not merged yet (owners still writing): `readers/ENGINE-READERS-CATALOG.md`,
`readers/MAINDATA-CENSUS-2026-11-27.md`, `engine/ANNO1800-CFG-CONFIG-DISPATCH-2026-11-27.md`,
`scene/GENERATED-PROP-PLACEMENT-2026-11-27.md`. Generated listings kept as files: `engine/ENGINE-TREE.md`,
`engine/ENGINE-FUNCTION-INVENTORY.md`, `engine/*.tsv`, `readers/SOUND-INVENTORY.md`, `audit/HARDCODE-AUDIT*.md`,
`audit/PREDEFINED-VALUES.md`. Unchanged single-topic docs: `CUSTOM-NPC`, `AI-PIPELINE-AND-LIMITS`, `BEZIERPATH`,
`engine/PARTICIPANT-ID-EXTENSION`, `modding/ENUM-EXTEND-2026-11-16`, `preview/*`.
