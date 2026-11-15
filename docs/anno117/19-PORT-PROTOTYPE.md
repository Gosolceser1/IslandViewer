# Porting an island between Anno 1800 and Anno 117 — a measured prototype

Game: 117        Topic: port
Status: current
Last verified: 2026-11-07 (mtime)
Supersedes: -        Superseded by: -

Status: **prototype attempted end to end; both directions blocked at the transform step, with the
encode and the source-side load measured and passing.** Nothing here is a plan: every number is a
run, and every run's artifact is listed in §10.

Read first: [17-PORT-TOOLING.md](17-PORT-TOOLING.md) (both games round-trip byte-identically),
[04-ISLANDS.md](04-ISLANDS.md) (the island family, the 145-island census, the 35-island scene run),
[10-GHIDRA.md](10-GHIDRA.md) §4.2 (the 117 field table is FNV-1a32 hashes; four names have 0 hits).
None of that is re-derived here.

`14-PORT-SCHEMA.md` **did not exist when this prototype started** (it is absent from the directory
listing taken at the beginning of the session), so §3's schema diff was measured from the documents
rather than quoted. It was written by a parallel session while this prototype was running; the two
independent results agree on every element name (§3.6), and the only difference is sample size —
that document sampled 6 `rd3d.data`, this one 15 plus 2 decoded in full.

| | |
|---|---|
| written | 2026-11-07 |
| sample | **4 islands, 12 documents**, each decoded in full and diffed structurally; plus name scans over **301/301** 1800 `.a7minfo`, **145/145** 117 `.a7minfo` and **15** 1800 `rd3d.data` |
| game installs | read-only; no file under either install was written, moved or renamed |
| tools touched | none. `tools/`, `src/` and every other doc are unmodified |
| scratch | `%TEMP%\opencode\port\` (probe, decoded XML, target bytes, logs, `results.csv`) |
| ran | no Ghidra, no game |

---

## 1. The four islands

| # | game | world size | path (the `.a7m`; the `.a7minfo` is the sibling of the same stem) |
|---|---|---:|---|
| A1 | 117 | 960 | `data/dlc03/provinces/egypt/islands/pool/egypt_island_quadrant_01_x0_y0/egypt_island_quadrant_01_x0_y0.a7m` |
| A2 | 117 | 512 | `data/base/provinces/celtic/islands/pool/celtic_island_large_01/celtic_island_large_01.a7m` |
| B1 | 1800 | 384 | `data/sessions/islands/pool/moderate/moderate_l_01/moderate_l_01.a7m` |
| B2 | 1800 | 320 | `data/sessions/islands/pool/colony01/colony01_l_01/colony01_l_01.a7m` |

`MapSize` was read from each `.a7minfo` (`960 960`, `512 512`, `384 384`, `320 320`), not assumed from
the name: A1 is the island 04-ISLANDS §4.2 sampled, A2 is a pool island of the celtic province, B1 is
the document 17-PORT-TOOLING round-tripped, B2 is the New World (`colony01`) region at a different
size.

Every `.a7m` has exactly two members — `rd3d.data` and `gamedata.data` — so each island is **three
documents**: `<stem>.a7minfo`, `<stem>.a7m|rd3d.data`, `<stem>.a7m|gamedata.data`.

---

## 2. Step 1 — decode, and the element tree

`RdaConsole filedb <game> <path>` decodes the `.a7minfo` and both `.a7m` members. All 12 decoded,
none failed:

| island | document | bytes | FileDB | XML chars | element paths |
|---|---|---:|---:|---:|---:|
| A2 celtic512 | `.a7minfo` | 2,816 | 3 | 5,084 | 23 |
| A2 | `rd3d.data` | 16,591,376 | 3 | 35,347,286 | 97 |
| A2 | `gamedata.data` | 5,158,832 | 3 | 12,172,831 | 350 |
| A1 egypt960 | `.a7minfo` | 5,280 | 3 | 9,067 | 24 |
| A1 | `rd3d.data` | 60,554,736 | 3 | 124,356,199 | 98 |
| A1 | `gamedata.data` | 35,960,808 | 3 | 97,805,066 | 390 |
| B1 moderate384 | `.a7minfo` | 3,171 | **1** | 12,661 | 23 |
| B1 | `rd3d.data` | 11,038,181 | **1** | 23,523,277 | 102 |
| B1 | `gamedata.data` | 1,852,314 | **1** | 5,273,630 | 268 |
| B2 colony320 | `.a7minfo` | 6,248 | **2** | 14,088 | 23 |
| B2 | `rd3d.data` | 10,656,944 | **2** | 21,968,794 | 103 |
| B2 | `gamedata.data` | 1,536,296 | **2** | 3,805,056 | 293 |

The FileDB version column is the first hard fact: **117 ships v3 on all three documents of both
islands; in this sample 1800 ships v1 (B1) and v2 (B2)** — and 04-ISLANDS §2.1 records 1800
`.a7minfo` as v1 209, v3 62 and a 16-byte-footer variant 30 out of 301, so 1800 mixes versions while
117 does not. `FileDbDocument.Write` emits the version the document was read with, so the encoder
cannot re-version (measured: the re-encoded 1800 `.a7minfo` is byte-identical, v1/v2 kept).

Root-level nodes: 117 `rd3d.data` has **`Terrain`, `WaterInfos`, `WaterFlow`, `Fog`, `PropGrid`**; 1800
has the same list **without `Fog`** (`Fog` is an attribute, rendered as an element in the XML view).
`.a7minfo` has the same root-level set on both sides — `MapSize`, `ActiveMapGrid`, `ActiveMapRect`,
`ObjectMetaInfo`, `Version`, `MapSource` — plus `DefaultSessionGUID` (117, 6/145) and `AreaTiles`
(117, 74/145).

### 2.1 The `Terrain` child set, all four documents

Read from the decoded XML, not from a schema. `yes` = the element is present in that document.

| Terrain child | 117 celtic512 | 117 egypt960 | 1800 moderate384 | 1800 colony320 |
|---|:-:|:-:|:-:|:-:|
| ActiveMap | yes | yes | yes | yes |
| AllNormalMapLevels | yes | yes | yes | yes |
| CoarseDisplacementMap | yes | yes | - | - |
| CoarseHeightMap | yes | yes | yes | yes |
| Flags | - | yes | - | - |
| GridHeight / GridWidth | yes | yes | yes | yes |
| GritMap2 / GritMapWidth / GritMapHeight | yes | yes | yes | yes |
| HeightPageBorderTexels | yes | yes | yes | yes |
| Levels | yes | yes | yes | yes |
| MaterialAlphas2 / MaterialIDs2 / MaterialIDBlockSize | yes | yes | yes | yes |
| MaterialMapWidth / MaterialMapHeight | yes | yes | yes | yes |
| MaterialSetFileName | yes | yes | **-** | **yes** |
| MaxMeshLevel | yes | yes | - | - |
| MinMeshLevel | yes | yes | yes | yes |
| NodeSize | yes | yes | yes | yes |
| NodeSizeWS | - | - | yes | yes |
| NodesPerMeshCluster | yes | yes | yes | yes |
| NumMaterialCoverageLevels | yes | yes | - | - |
| NumUsedMatBitsMips | yes | yes | - | - |
| PageSize | yes | yes | yes | yes |
| SlushMap | - | - | yes | yes |
| TintMapHeight | - | - | yes | yes |
| TintMapLevels | yes | yes | yes | yes |
| TintMapWidth | - | - | yes | yes |
| TintPageSize | yes | yes | yes | yes |
| TintsMap | - | - | yes | yes |
| UnitScale | yes | yes | yes | yes |
| UsedMaterialBits | yes | yes | - | - |
| UsingSplitImageHeightMaps | yes | yes | yes | yes |
| Version | yes | yes | yes | yes |

**`MaterialSetFileName` is not a 117-only element.** `moderate_l_01` happens not to carry it;
`colony01_l_01` carries `data/config/engine/material_sets/south_america_01.xml`, and the 1800
`Rd3d` schema declares the path as `Utf16`. The instruction this prototype was given listed it as
droppable when going 117→1800; the shipped data says otherwise, so **it was kept** (§3.2). This is
the one place where the measured data overrides the brief.

---

## 3. Step 2 — the transform, and what "the target schema" means here

### 3.1 The rule, and its evidence base

A transform may only be a **drop**, a **rename**, or a **value the source itself carries**. This
prototype used drops only. A drop is justified when the target does not have the name, and that
claim needs a target-side authority per direction:

| direction | "target does not have X" is decided by | sample behind it |
|---|---|---|
| 117 → 1800 | the project's 1800 schema XML — `IslandEditor.Formats.FileDb.Schemas.Anno1800Island.Rd3d.xml` / `.IslandInfo.xml` / `.GameData.xml`, generated from 93 vanilla islands — **and** absence from every 1800 document decoded | 15 `rd3d.data` (3 pools × 5) + 2 decoded in full, 301 `.a7minfo` |
| 1800 → 117 | the 117 binary's FNV-1a32 field table ([10-GHIDRA.md](10-GHIDRA.md) §4.2, 396,163,064 B scanned, 0 hits = not in the schema) **and** the 145-island census in [04-ISLANDS.md](04-ISLANDS.md) §3.2 | 145/145 shipped 117 `rd3d.data` |

There is no 117 schema file in the repository and no 117 reader in the code; that asymmetry is the
whole reason the two directions are not symmetric below.

### 3.2 117 → 1800 — the drops, and what was *not* dropped

Measured over 15 sampled 1800 `rd3d.data` (pools `moderate`, `colony01`, `dlc06`; 5 each) plus the
2 decoded in full:

| name | 1800 presence | 117 presence | action |
|---|---|---|---|
| `TintsMap`, `SlushMap`, `TintMapWidth`, `TintMapHeight` | 15/15 | 0/145 | target-only: cannot be produced (§3.5) |
| `Terrain/NodeSizeWS` | 15/15 | 0/145 at Terrain level (per level instead) | target-only |
| `AllNormalMapLevels/BaseTextureData` | 15/15 | 0/2 decoded | target-only |
| `MaterialSetFileName` | 6/15 (moderate 1/5, colony 5/5, dlc06 5/5) | 145/145 | **kept** |
| `MaxMeshLevel` | 0/15 | 145/145 | **dropped** |
| `CoarseDisplacementMap` | 0/15 | 145/145 | **dropped** |
| `NumMaterialCoverageLevels`, `NumUsedMatBitsMips`, `UsedMaterialBits` | 0/15 | 145/145 | **dropped** |
| `Fog` (root attribute) | 0/15 | 145/145 | **dropped** |

`.a7minfo`: the 1800 side has `ObjectMetaInfo/SlotObjects` (301/301), the 117 side
`ObjectMetaInfo/RandomSlotObjects` (145/145) — a different shape, not a rename — plus
`ObjectMetaInfo/StartCoastDirection` (145/145), `AreaTiles` (74/145) and `DefaultSessionGUID` (6/145)
which 1800 never ships (0/301 each). Dropped, so the ported `.a7minfo` loses the island's 18 (A2) /
36 (A1) slot-object placements and its start-coast direction.

`gamedata.data`: **not transformed.** The 117 document has 43 managers (A2) / 44 (A1), the 1800 one
40. 10 managers are shipped only by 117 (`CSelectionCursorManager`, `CameraManager`,
`ObjectSpawnManager`, `RomanizationManager`, `SeasonManager`, `SessionCooldownManager`,
`SessionEffectManager`, `SessionMiscRenderManager`, `SessionUnitManager`, `WeatherManager`;
A1 swaps two of them for `DummyVisualEffectsManager`, `VolcanoEruptionManager`) and 7 elements only
by 1800 (`AreaLinks`, `MilitaryManager`, `SessionCameraManager`, `SessionEconomyManager`,
`SpawnAreaPoints`, `VisitorManager`, `WorkforceTransferManager`). There is no 1800 manager table to
say which side is "the schema", so dropping either set would be a guess — reported as a BLOCKER
rather than done.

### 3.3 1800 → 117 — the drops

| name | 117 presence | 1800 presence | action |
|---|---|---|---|
| `Terrain/TintsMap`, `Terrain/SlushMap`, `Terrain/TintMapWidth`, `Terrain/TintMapHeight` | FNV-1a32 **0 hits** in Anno117.exe | 15/15 | **dropped** (10 element paths) |
| everything else | — | — | kept unchanged |

`.a7minfo`: **nothing dropped**, and the re-encode is byte-identical to the source (hash equal). The
1800 document carries no name the 117 side would need removed.

`gamedata.data`: same blocker as §3.2, mirrored.

### 3.4 Verification that the transform is a pure drop

Each target document was re-decoded and compared to its source with a canonical form
(`path → (occurrence count, SHA-256 of the concatenated texts in document order)`). Result for all
four `rd3d.data` and all four `.a7minfo`:

```
117 celtic512 rd3d   removed=9   added=0  changed=0
117 egypt960  rd3d   removed=9   added=0  changed=0
1800 moderate rd3d   removed=10  added=0  changed=0
1800 colony   rd3d   removed=10  added=0  changed=0
117 celtic512 info   removed=8   added=0  changed=1   (ObjectMetaInfo left empty)
117 egypt960  info   removed=9   added=0  changed=1   (ObjectMetaInfo left empty)
1800 moderate info   removed=0   added=0  changed=0   (no drop justified)
1800 colony   info   removed=0   added=0  changed=0   (no drop justified)
```

`changed=1` is `ObjectMetaInfo`, whose only children were dropped; its text hash moves from the
children's concatenation to empty. No other value moved anywhere.

### 3.5 The blockers — exact element names

**117 → 1800 (both islands):** the target declares six Terrain elements the source does not carry,
and none is a rename:

```
Terrain/TintMapWidth
Terrain/TintMapHeight
Terrain/TintsMap          (width, height, map)
Terrain/SlushMap          (width, height, map)
Terrain/NodeSizeWS        (117 carries NodeSizeWS per level: Levels/None/NodeSizeWS)
Terrain/AllNormalMapLevels/BaseTextureData   (117 carries it under TintMapLevels)
```

`TintMapWidth`/`TintMapHeight` are integers that could be *derived* from the tint page grid, and
`NodeSizeWS` could be *moved* from the source's own L0 `Levels/None/NodeSizeWS`. Neither was done:
the first is a computed value, the second is a structural move whose target semantics are
unverified — both are exactly the "plausible number" the rules forbid. `TintsMap` and `SlushMap` are
raster payloads that no arithmetic can reconstruct at all.

**1800 → 117 (both islands):**

```
Terrain/MaxMeshLevel         117 145/145,  1800 0/15
Terrain/CoarseDisplacementMap 117 145/145, 1800 0/15
ObjectMetaInfo/StartCoastDirection   117 145/145, 1800 0/301
ObjectMetaInfo/RandomSlotObjects     117 145/145, 1800 0/301
Terrain/MaterialSetFileName  B1 only: 1 of the 5 sampled moderate-pool islands carries one and B1 is
                             not that one (B2 carries data/config/engine/material_sets/south_america_01.xml)
```

`RandomSlotObjects` is not a rename of `SlotObjects`: the 117 shape is `None/None/{ObjectId,
Position}`, the 1800 shape is `None/value/id` + `None/None/{ObjectId, ObjectGuid, Position}`.

### 3.6 Cross-check against the parallel `14-PORT-SCHEMA.md`

That document (written by another session while this prototype ran) reaches the same element list
from a different route — an all-document census, 6 `rd3d.data` sampled — and this prototype's
independent 15-document sample agrees on every name:

| claim | 14-PORT-SCHEMA.md | this prototype |
|---|---|---|
| `MaterialSetFileName` exists in 1800 | 2/6 | 6/15 (moderate 1/5, colony 5/5, dlc06 5/5) |
| `MaxMeshLevel`, `CoarseDisplacementMap` are 117-only | 0/6 | 0/15 |
| `TintsMap`, `SlushMap`, `TintMapWidth`, `TintMapHeight` are 1800-only | present | 15/15 |
| `Terrain/NodeSizeWS` is 1800-only (117 carries it per level) | present at Terrain level | 15/15 |
| `StartCoastDirection` is 117-only | 87/145 carry a value, tag 145/145 | 145/145 vs 0/301 |
| `SlotObjects` ↔ `RandomSlotObjects` is not a value-preserving rename | yes | yes |

What this prototype adds to that document is not the name list but the executed chain: the drops are
lossless (§3.4), the encoder accepts them (§4), and the 1800 reader's view of a 117 island does not
change at all (§5).

---

## 4. Step 3 — encode: the CLI cannot do it, the library can

**`RdaConsole filedb-roundtrip` cannot consume an edited XML.** `tools/RdaConsole/Program.cs:518`
decodes to an in-memory string and immediately feeds that same string back to
`FileDbIslandCodec.Encode`; there is no file argument and no `--from-xml` mode. The prototype is
therefore **blocked at the encode step for the CLI route** — recorded as such in `results.csv`.

What *is* reachable is the shipped encoder itself: `FileDbIslandCodec.Encode(string xml,
FileDbDocument source, kind, name)` (`src/IslandEditor.Formats/FileDb/FileDbIslandCodec.cs:20`). A
scratch driver in `%TEMP%\opencode\port\probe` (outside the repository, referencing the built
`IslandEditor.Formats.dll`) streams the decoded XML, copies every element except the requested drop
paths, and hands the result to that same encoder. **No encoder was written**: the only new code is
an XML filter and argument plumbing.

| document | source | target | change |
|---|---:|---:|---|
| A2 `rd3d.data` | 16,591,376 | 9,817,144 | −41 % |
| A2 `.a7minfo` | 2,816 | 1,648 | −41 % |
| A1 `rd3d.data` | 60,554,736 | 36,742,832 | −39 % |
| A1 `.a7minfo` | 5,280 | 3,072 | −42 % |
| B1 `rd3d.data` | 11,038,181 | 9,563,561 | −13 % |
| B1 `.a7minfo` | 3,171 | 3,171 | byte-identical |
| B2 `rd3d.data` | 10,656,944 | 9,632,800 | −10 % |
| B2 `.a7minfo` | 6,248 | 6,248 | byte-identical |

Every target was then read back with `FileDbDocument.Read`, which refuses a document that does not
rewrite byte-identically — all eight passed.

Two measured properties of the encode path a converter has to live with:

1. **The dictionary is not pruned.** `FileDbDocument.EmptyCopy` carries the source's full tag and
   attribute tables into the new document, so the 117→1800 target still declares `MaxMeshLevel`,
   `Fog`, `UsedMaterialBits` and `NumMaterialCoverageLevels` in its attribute dictionary (39
   attributes, identical list before and after). The *elements* are gone; the *names* are not. For a
   hash-keyed reader this is harmless (it looks up an id and finds no element) — **INFERRED**, not
   measured against an engine.
2. **The patch report is useless as a diff for a drop.** `FileDbXmlConverter.FromXml` matches XML
   children to the source's children *positionally*, so one removed sibling desynchronises every
   later sibling: the egypt 960 document reported **649,311 structural changes** for 6 dropped
   elements. The canonical diff (§3.4) is the trustworthy check, not `StructuralChanges`.

---

## 5. Step 4 — validation, and what each run actually proves

`IslandSceneLoader.Load(GameProfiles.Anno1800, source, islandPath)` is the project's real 1800
reader. The scratch data source is the same shape the islands survey used (`IGameDataSource` over the
install, with an overlay for the ported documents), so no repository code was touched. The 1800 side
now resolves through `GameFileDatabase.Open(maindata)` → `RdaFileSystem.FromFileDatabase` (the
index), because `.a7m|rd3d.data` is an index record, not an archive listing — the archive listing
alone cannot resolve a member path.

| run | source | overlay | result |
|---|---|---|---|
| A2 baseline | 117 install | none | SCENE OK, grid 16384 (512 WS), 620/346/691 pages, 24 materials, 78/78 props unresolved, `tintMap` NOT FOUND |
| A2 port | 117 install | ported `rd3d` + `.a7minfo` | SCENE OK — **output identical line for line to the baseline** |
| A1 baseline | 117 install | none | SCENE OK, grid 30720 (960 WS), 3737/1215/4810 pages, 27 materials, 108/108 props unresolved |
| A1 port | 117 install | ported `rd3d` + `.a7minfo` | SCENE OK — **identical to the baseline** |
| A2 into 1800 | **1800 install**, new path | ported `rd3d` + `.a7minfo` | SCENE OK, but **0/620 height, 0/346 mesh, 0/691 tint pages, 0 materials, 0/4 map images** |
| B1 baseline | 1800 install | none | SCENE OK, grid 12288 (384 WS), `tintMap 1536x1536`, 386/199/522 pages, `terra_01.xml` 37 materials |
| B1 drop-only | 1800 install | ported `rd3d` | SCENE OK; the only difference is `tintMap 1536x1536` → **NOT FOUND** |
| B2 baseline | 1800 install | none | SCENE OK, grid 10240 (320 WS), `tintMap 1280x1280`, 333/144/504 pages, `south_america_01.xml` 37 materials |
| B2 drop-only | 1800 install | ported `rd3d` | SCENE OK; only `tintMap 1280x1280` → **NOT FOUND** |

Three things follow, and they are the substance of the prototype:

1. **The 117→1800 drop changes nothing the 1800 reader consumes.** The transformed and untransformed
   117 islands produce byte-identical scene summaries. The 1800 reader never read `MaxMeshLevel`,
   `Fog` or `UsedMaterialBits`, so removing them is cosmetic: it does not make the document more
   "1800", it only makes it smaller.
2. **The 1800→117 drop costs exactly one reported field.** Removing `TintsMap`/`SlushMap` and their
   dimensions turns `tintMap 1536x1536` into `NOT FOUND` and changes nothing else in the 1800 reader.
3. **Assets do not travel with the document.** The same ported documents that load perfectly over the
   117 install load over the 1800 install with **0 pages of any kind and 0 materials**. That is the
   measured failure of the port, and it is not a schema problem.

### 5.1 Two validator holes the port exposed

Both are in `IslandSceneLoader`, not in the ported data, and both make a broken port look clean:

- `ReadPropResources` (`IslandSceneLoader.cs:338-341`) `continue`s when a prop descriptor is not in
  the source. Over the 1800 install the A2 port reports `unresolved 0` for 78 descriptors that do not
  exist, where the same island over its own install reports `unresolved 78`.
- `ReadMaterialSet` (`IslandSceneLoader.cs:530-533`) returns an empty material set with `File = null`
  when the named document is absent; the scene summary prints `(0 material(s))` and nothing else.

A port gate built on these two lines would pass an island with no props and no materials.

---

## 6. `results.csv`

`%TEMP%\opencode\port\results.csv` — 46 rows, columns
`direction,source_island,target_game,step,result,detail`.

| direction | decoded | transformed | encoded | loaded |
|---|---|---|---|---|
| 117→1800 | 6 PASS | 4 PASS, 4 BLOCKED | 4 PASS | 2 PASS, 2 FAIL |
| 1800→117 | 6 PASS | 4 PASS, 4 BLOCKED | 4 PASS | 2 PASS, 2 BLOCKED |
| tooling | 1 PASS | — | 1 BLOCKED | — |

Read it as: **decode is solved, encode is solved through the library, transform is blocked by
missing fields in both directions, and the load only validates against the source-side reader.**

---

## 7. What actually worked end to end

- **Decode** of every document of both games, in full, with the element trees recorded (§2).
- **A drop-only transform that is provably drop-only** — canonical diff `added=0` on all eight
  documents and `changed=0` on all six `rd3d.data`/`.a7minfo` pairs except `ObjectMetaInfo`, which is
  left empty because both of its children were dropped (§3.4).
- **Re-encode with the shipped encoder**, no new writer, all eight outputs re-read byte-identically
  (§4).
- **A scene load of the ported 117 documents by the 1800 reader**, identical to the untransformed
  baseline (§5). That is as far as "the target accepts the document" can be pushed without the game.

## 8. What blocked

1. **The CLI cannot encode from an edited XML** (§4) — worked around by calling the shipped library,
   which is not a port of the encoder but does mean `RdaConsole` alone is not enough for a converter.
2. **117→1800:** `TintMapWidth`, `TintMapHeight`, `TintsMap`, `SlushMap`, `Terrain/NodeSizeWS`,
   `AllNormalMapLevels/BaseTextureData` — the target has them, the source cannot supply them.
3. **1800→117:** `Terrain/MaxMeshLevel`, `Terrain/CoarseDisplacementMap`,
   `ObjectMetaInfo/StartCoastDirection`, `ObjectMetaInfo/RandomSlotObjects`, plus
   `Terrain/MaterialSetFileName` on B1 (`moderate_l_01` is one of the 4 of 5 moderate-pool islands
   that omit it).
4. **`gamedata.data` in both directions** — 10 managers only in 117, 7 elements only in 1800, and no
   target manager table to justify either drop.
5. **No 117 reader** — the 1800→117 bytes can only be checked for FileDB validity, never loaded by
   the target.
6. **The FileDB version is not converted** (117 v3 everywhere; 1800 v1/v2/v3). A ported `.a7minfo`
   keeps its source version.

## 9. The single most important obstacle

**The two games' island documents are not the same schema, and the differences run in both
directions with no value to carry across.** A drop-only port cannot produce a complete document in
either direction: 1800 needs six Terrain elements 117 never writes, and 117 needs four elements 1800
never writes (plus a material-set name the moderate pool mostly omits). Those are not renames —
`RandomSlotObjects` and `SlotObjects` have different shapes, `TintsMap` is a raster, `MaxMeshLevel`
is a level cap with no 1800 counterpart. And even a perfect document does not move the island's
assets: the ported island loads over the 1800 install with 0 pages and 0 materials. The document is
the easy half; the schema gap and the asset gap are the port.

---

## 10. Evidence

Everything below is in `%TEMP%\opencode\port\`.

| artifact | what it holds |
|---|---|
| `results.csv` | the 46-row result matrix |
| `probe/` | `PortProbe` (scratch C#): `entry`, `member`, `read`, `decode`, `encode`, `roundtrip`, `dict`, `names`, `catalog`, `scene`; references the built DLLs, contains no encoder |
| `dec117-celtic512/`, `dec117-egypt960/`, `dec117-*-info/` | decoded XML of A1 and A2 |
| `dec1800-moderate384/`, `dec1800-colony320/`, `dec1800-*-info/` | decoded XML of B1 and B2 |
| `src*.bin` | the 12 source documents extracted byte-exactly (sizes match `RdaConsole`'s decode) |
| `t117to1800-*.bin`, `t1800to117-*.bin` | the 8 encoded target documents |
| `drops-*.txt` | the exact drop lists per direction and document kind |
| `tree-*.tsv` | element tree per document (`path, count, min text, max text`) |
| `canon.py` | the canonical path/hash differ used for §3.4 |
| `log-scene-*.txt`, `log-names-*.txt`, `log-dict-*.txt` | every run quoted above |

**Build identity.** Every run used the assemblies built at 13:56 (`IslandEditor.Formats.dll`
173,056 B, `SequenceCore.dll` 538,624 B). The repository's `bin/Release` copies were rebuilt by a
parallel session at 15:04, after these runs; the probe keeps its own copies of the 13:56 binaries in
`probe/bin/Release/net10.0/`, so the numbers above reproduce against the build they were measured on
rather than against whatever `src/` becomes.

Reproduce one direction (both installs read-only, PowerShell):

```powershell
cd "$env:TEMP\opencode\port"
$P = "probe\bin\Release\net10.0\PortProbe.exe"
$G117 = "C:\Program Files (x86)\Steam\steamapps\common\Anno 117 - Pax Romana"
$G18  = "C:\Program Files (x86)\Steam\steamapps\common\Anno 1800"
$isl  = "data/base/provinces/celtic/islands/pool/celtic_island_large_01/celtic_island_large_01"

& $P member $G117 "$isl.a7m" src117-celtic512-rd3d.bin rd3d.data
& $P decode src117-celtic512-rd3d.bin rd3d src117-celtic512-rd3d.xml
& $P encode src117-celtic512-rd3d.xml src117-celtic512-rd3d.bin rd3d out.bin `
    --drop Content/Terrain/MaxMeshLevel --drop Content/Terrain/CoarseDisplacementMap `
    --drop Content/Terrain/NumMaterialCoverageLevels --drop Content/Terrain/NumUsedMatBitsMips `
    --drop Content/Terrain/UsedMaterialBits --drop Content/Fog
& $P read out.bin
& $P scene $G117 index "$env:TEMP\opencode\anno117\islands\index.tsv" "$isl.a7m" --overlay "$isl.a7m|rd3d.data=out.bin"
```

## 11. What is not established

| question | status |
|---|---|
| whether the 1800 engine accepts a 117-derived `rd3d.data` | **UNKNOWN** — the game was not run; the project's reader accepts it, the engine's own field table was not consulted |
| whether a hash-keyed reader ignores an unused dictionary entry | **INFERRED** harmless; not measured |
| whether `Terrain/NodeSizeWS` may be moved from `Levels/None/NodeSizeWS` | plausible, unverified — deliberately not done |
| whether `TintMapWidth/Height` can be derived from `TintPageSize` and the page grid | plausible, unverified — deliberately not done |
| whether the 117 engine reads `AllNormalMapLevels/BaseTextureData` | **UNKNOWN** — no 117 reader, no Ghidra pass in this session |
| whether 117 accepts FileDB v1/v2 `.a7minfo` | **UNKNOWN** — 117 ships v3 on 145/145, nothing else |
| how a ported island is registered so the target lists it | not attempted here; the registration chain itself is [16-PORT-ENGINE.md](16-PORT-ENGINE.md) |
| whether the 15-document 1800 `rd3d.data` sample generalises to all 860 | sample stated; 04-ISLANDS §3.2's 145/145 census covers the 117 side |
