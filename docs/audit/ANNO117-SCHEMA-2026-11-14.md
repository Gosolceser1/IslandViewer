# Anno 117 island FileDB schema set — change record and gates

Game: 117 (+1800 regression)        Topic: readers / schema
Status: current
Last verified: 2026-11-14
Supersedes: the "no schema ships for 117" statements corrected in
`docs/anno117/islands/ANNO117-ISLAND-INVENTORY.md` §6.6 and `docs/anno117/READER-PLAN.md`
Superseded by: -

## What changed

| file | change |
|---|---|
| `src/IslandEditor.Formats/IslandEditor.Formats.FileDb.Schemas.Anno117Island.{GameData,Rd3d,HeightPage,MeshPage,IslandInfo,MapTemplate}.xml` | new, measured over 145/145 shipped 117 bundles |
| `src/IslandEditor.Formats/IslandEditor.Formats.csproj` | the six resources registered as `EmbeddedResource` with explicit `LogicalName`, exactly like the six `Anno1800Island` ones |
| `src/IslandEditor.Core/Games/FileDbSchemaSet.cs` | the `Anno117Island` doc comment now describes the shipped set instead of its absence (the enum value and its position are unchanged) |
| `src/IslandEditor.Core/Games/GameProfiles.Anno117.cs` | the `SchemaSet` comment only; the value was and is `FileDbSchemaSet.Anno117Island` |
| `src/IslandEditor.Formats/FileDb/FileDbSchemaLibrary.cs` | untouched: it already resolves `<set>.<kind>.xml` |
| `tests/IslandEditor.Tests/FileDbSchemaSetTests.cs` | new guard: every `FileDbSchemaSet` × `FileDbDocumentKind` must resolve |
| `docs/anno117/islands/ANNO117-SCHEMA-SET.md` | new: the ledger (what was kept, dropped, added, left untyped, and why) |
| `docs/anno117/islands/ANNO117-ISLAND-INVENTORY.md`, `docs/anno117/READER-PLAN.md` | stale statements corrected |

Nothing on the 1800 path changed: no 1800 schema byte, no shared reader, no profile value.

## Gates

### 117 island audit (the blocker)

```
SequenceCore --island-audit "<117>" out.csv
```

| | islands | audited | with findings | failed |
|---|---:|---:|---:|---:|
| before | 145 | 0 | 0 | **145** (all `Aucun schéma FileDB GameData pour Anno117Island`) |
| after | 145 | **145** | **0** | **0** |

`audit117-after.csv`: 285,059 placements over 139 islands (6 islands ship empty `objects` arrays),
`outsideExtent` 0, `vertexBandFailures` 0, mesh/tint pages non-zero on 145/145, all 13 world-size
classes present, `missingFields` = `Terrain/TintMapWidth; Terrain/TintMapHeight` on 145/145 (fields 117
does not carry; reported, not defaulted).

### 117 document round trip (the type proof)

Every `.a7m` member (`gamedata.data`, `rd3d.data`), every `.a7minfo`, every `.a7tinfo` and every
height/mesh page is decoded to XML through the new schema and re-encoded from that XML; the bytes must
come back identical with an empty patch report. Result: **0 of 84,673 documents failed.**

| kind | documents | ok | failed |
|---|---:|---:|---:|
| `GameData` | 145 | 145 | 0 |
| `Rd3d` | 145 | 145 | 0 |
| `IslandInfo` | 145 | 145 | 0 |
| `MapTemplate` | 51 | 51 | 0 |
| `HeightPage` | 50,548 | 50,548 | 0 |
| `MeshPage` | 33,802 | 33,802 | 0 |

The validator caught one real defect during development: `Lake|River/{ColorDeep,ColorShallow,ScatterColor}`
were first emitted without `List="true"` (3 floats in 12 bytes), and the re-encode reported
`12 octet(s) pour Single`. Nothing else was reported, on any document, at any point after the fix.

### 1800 regression

| run | before the change | after the change |
|---|---|---|
| `--island-audit "<1800>"` | 301 islands, 301 audited, **1** with findings, **0** failed | 301, 301, **1**, **0** |
| audit CSV | MD5 `698B17CA12646BFE636328201F98DA0A` | **identical** |
| one frame, `moderate_3rdparty06_01 --size 320x180` | MD5 `A27226AA9E5D505F6445ADD457A14AA0`, 103,638 B | **identical** |

The two audits and the two frames were produced from the same source snapshot, differing only in
whether the six 117 schema resources are embedded (`%TEMP%\opencode\before-tree`, a copy of `src/` +
`third_party/`): 117 must not move a single 1800 value, and it does not. The single 1800 finding is the
documented `_benchmark` fixture (`Terrain/MinMeshLevel`, `Terrain/Levels/None/HasMeshArray` absent).

## How to reproduce

```
dotnet build src\IslandEditor.Sequence\IslandEditor.Sequence.csproj -c Release -o %TEMP%\opencode\build-seq --no-incremental
SequenceCore --island-audit "<game>" out.csv
SequenceCore --scene-capture "<117>" <island> out.json
SequenceCore --dump-island "<117>" <island> out-dir
dotnet test tests\IslandEditor.Tests --filter FullyQualifiedName~FileDbSchemaSetTests
```

`--no-incremental` matters: an incremental build here can keep a `IslandEditor.Core.dll` older than the
`GameProfiles.Anno117.cs` source, which is how a "145/145 PASS" measurement was once recorded with no
117 schema present at all (see `ANNO117-SCHEMA-SET.md` §3).
