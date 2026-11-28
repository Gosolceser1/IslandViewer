# Anno 117 index reader — the change, the guard, the tests

Game: 117        Topic: readers
Status: current
Last verified: 2026-11-07 (mtime)
Supersedes: -        Superseded by: -
**Status: implemented 2026-11-07.** The three changes and the guard are in
`src/IslandEditor.Formats/Archive/GameFileDatabase.cs`; two unit tests cover the flat layout and the
guard (`tests/IslandEditor.Tests/FileDbSchemaTests.cs`). Verified on both installs:

```
117   file_h.db v3  live=429,641  deleted=22,836  resident=0  buffers=0  archives=42
      checksum_h.db Verified (salt 5443083368c9be33b50e3fdb3a8fa287)
      member read through the index: data/base/config/engine/ambientsettings/amb_celtic_01.xml
        -> archive 3, offset 351,496, 3,706 B, sha256 656b82feeb3066bc
1800  file.db   v3  live=442,067  deleted=606,849 resident=5,278 buffers=4 archives=38   (unchanged)
tests 200/200
```

Decision-ready plan for reading `maindata\file_h.db`. Scope is the **index only**: the container is
already shared (42/42 archives), the checksum formula is already shared, and the island family and
renderer are separate questions ([04-ISLANDS.md](ANNO117-04-ISLANDS.md), [07-EXECUTABLE.md](ANNO117-07-EXECUTABLE.md)).

Every claim about 117 is measured; every edit cites the line it changed in
`src/IslandEditor.Formats/Archive/GameFileDatabase.cs`.

## Why it is three changes, not one

The file is recognised as FileDB v3 (footer `08 00 00 00 FD FF FF FF`), the dictionaries parse, and
the tree is walked — the failure is the schema, not the container. Measured on the shipped file
([02-INDEX.md](ANNO117-02-INDEX.md), [FORMAT-SURVEY.md](ANNO117-34-FORMAT-SURVEY.md) §3):

| | Anno 1800 | Anno 117 |
|---|---|---|
| tags | 6 | 6, **ids permuted** (`FileMap=3, FileTree=4, PathMap=5`) |
| attributes | 11 | **8** (no `ResidentBufferIndex`, `Size`, `Buffer`; ids permuted) |
| tree | `ArchiveMap > FileTree > PathMap* > FileMap` | **`ArchiveMap > FileMap` flat** |
| record key | `0x8000` = leaf name (UTF-16) | `0x8000` = 8-byte FNV-1a64 of the path |
| records | 1,048,916 (436,789 live) | **452,477 (429,641 live, 22,836 deleted)** |

The code already binds tags and attributes **by name** (`:302-319`), which is why the permuted ids do
not break it. Three assumptions remain.

## Change 1 — optional attributes

`GameFileDatabase.cs:316-319` requires every attribute:

```csharp
ushort residentIndexId = RequireAttribute(attributeIds, ResidentBufferIndexName, path);
ushort sizeId = RequireAttribute(attributeIds, SizeName, path);
ushort bufferId = RequireAttribute(attributeIds, BufferName, path);
```

Measured on the shipped 117 file ([02-INDEX.md](ANNO117-02-INDEX.md) §4): the writer omits attributes far
more than 1800 does. Six distinct attribute sets cover all 452,477 records:

| attribute | absent in | what it means |
|---|---:|---|
| `Flags` | 429,300 | 0 — no flag |
| `ArchiveFileIndex` | 1,389 | archive 0 (`cdlc01_graphics.rda`), proven by the path prefix on 1,389/1,389 and `max(Position+Compressed) ≤ 2,404,430,979` |
| `Position`, `CompressedSize`, `UncompressedSize` | 22,836 (all tombstones) **and 1 live record** | no location |
| `ModificationTime` | 341 | 0 |

So `Flags`, `ArchiveFileIndex`, `ResidentBufferIndex`, `Size`, `Buffer` and `ModificationTime` must
all be optional. `FileName` stays required — a record without it is not a file record.

`Position`/`CompressedSize`/`UncompressedSize` need care: the 22,836 tombstones legitimately have
none (they are dropped by `Flags & 8`), but **one live record** (`…roman_dlc01_island_medium_01/activemapimage.png`)
has a timestamp and no location. Do not invent zeros silently: parse it, count it, and print
`N record(s) have no location` once per open (1 on this install). A read of that path then fails
with its own `FileNotFoundException`, which is correct.

The `0x8000` attribute and tag `1` are **structural**, not dictionary entries (452,561 and 452,519
uses). The parser already treats both as built-ins (`StringId`, `ListId`), so no change is needed —
but a reader that resolved every id through the dictionaries would throw on record 0.

## Change 2 — `FileMap` directly under `ArchiveMap`

`GameFileDatabase.cs:474` accepts `FileMap` only under `FileTree`/`PathContents`:

```csharp
else if (id == fileMapId && (current == State.FileTree || current == State.PathContents))
```

Change: add `|| current == State.ArchiveMap`. `FileTree` and `PathMap` still exist in 117 and are
empty, so nothing else moves. The `List` transition (`:482-485`) and the record walk are unchanged.

## Change 3 — the 8-byte key is not a path

`GameFileDatabase.cs:400-403` seeds the record path from the first `StringId`:

```csharp
else if (state == State.FileMap && record == null)
{
    record = new FileRecord { Path = ReadString(source, offset, payloadSize) };
}
```

In 117 that payload is 8 bytes of FNV-1a64, so `ReadString` yields four replacement characters. It is
then overwritten by `FileName` (`:407-410`), so today it is harmless — but only by luck. Change: when
the payload is not valid UTF-16 (odd length, or a decode that produces replacement characters), leave
`Path` empty and let `FileName` set it.

## The guard — this is the part that matters

With changes 1 and 2 but not 3 the parser returns **42 archives, a correct `LastArchiveFile`, and 0
files, with no exception**. That is the failure mode to design against, and it is what a naive patch
produces.

Add, after the walk (`:513`), before sorting:

```
files.Count == 0  ->  InvalidDataException
"'{path}' declares N archive(s) and M file record(s) but no file survived the walk; refusing an empty index"
```

The guard fires on the file count alone, not on records seen: when the `FileMap` itself lands in
`Skipped`, no record is ever counted either, so a `recordsSeen`-based guard would miss the exact
case it exists for.

Then, after the sort, assert every `Path` is non-empty and contains no replacement character; a
record with an unusable path is an error, not a skipped row. Both are cheap (452,477 comparisons) and
they turn the silent case into a named failure for any future schema, not just 117.

## Phase B — the install profile (separate change)

`GameInstall.Detect` still fails on 117: `GameInstallEvidence` confirms with `^data0\.rda$` and 117
ships no `data0.rda`. Reading the index does not fix that, and `GameArchiveSet` orders `dataN`.

Phase B adds `GameProfiles.Anno117` with:

- `GameInstallEvidence("Bin/Win64/Anno117.exe", "maindata", ["^config\\.rda$"], null)`;
- a `GameArchiveSet` pattern for the 117 taxonomy (`config`, `graphics_*`, `provinces_*`, `dlc*`,
  `cdlc*`, `zz_patchfiles_*`, locale, `shaders`, `ui`, `sound`, `video`, `script`, `infotips`,
  `shared_configs`, `file_browse_patterns`);
- a `GamePathTable` with the `data/base/...` roots and no mod packaging.

Everything else on `GameProfile` (island formats, material map storage, engine constants, renderer,
rd3d block maps, object shaders) stays **unsupported** until the island survey lands — the existing
`GameFeatureNotSupportedException` path already reports that per feature.

Phase B changes install detection, so it needs the same 1800 regression proof as Phase A.

## Test matrix

| test | kind | asserts |
|---|---|---|
| flat `FileMap` document | unit, synthetic | 3 records in, 3 out, paths from `FileName`, flags honoured |
| same document without change 2 | unit, synthetic | throws, **not** 0 files |
| same document without change 3 | unit, synthetic | still 3 records (key ignored), paths from `FileName` |
| absent `ResidentBufferIndex`/`Size`/`Buffer` | unit, synthetic | parses, `ResidentBuffers` empty |
| absent `Flags` | unit, synthetic | parses, flags 0 |
| absent `ArchiveFileIndex` | unit, synthetic | parses, archive 0 |
| one record with no `Position`/sizes, not a tombstone | unit, synthetic | parses, counted, one `NOT FOUND` line — never a silent 0 |
| empty `ResidentBuffers` (`id 7 + END`) | unit, synthetic | parses, 0 buffers |
| 1800 tree | existing tests | unchanged |
| real `file_h.db` | integration, needs the install | 429,641 live files, 42 archives, deleted 22,836, resident 0, checksum `Verified` |
| real `file.db` | integration | **442,067 files, 38 archives, deleted 606,849, resident 5,278, buffers 4** |

The two integration rows are the acceptance gate; the unit rows are what keep the trap closed.

## Acceptance

```
117  RdaConsole gameindex <117>   file_h.db v3  live=429,641  deleted=22,836  resident=0  buffers=0  archives=42
     checksum_h.db Verified   salt=5443083368c9be33b50e3fdb3a8fa287
1800 RdaConsole gameindex <1800>  file.db v3  live=442,067  deleted=606,849  resident=5,278  buffers=4  archives=38
     checksum.db Verified
tests 198/198 + the new unit rows
build 0 warnings
```

## Rollback

The three edits are independent and each is behind a condition that 1800 never hits (absent
attribute, `ArchiveMap` parent, non-UTF-16 key). Reverting any one leaves the other two valid. The
guard is the only behaviour change for a malformed 1800 index, and it can only fire where the parser
previously returned an empty file list.

## Phase C — the island (answered by 04-ISLANDS.md)

The 1800 island reader already works on 117 bytes once the index is readable. Measured by running
the project's own `IslandCatalog` and `IslandSceneLoader` over the 117 files through a scratch
`IGameDataSource`:

| | result |
|---|---|
| `IslandCatalog.Read` | 145/145 islands, 0 unreadable, 0 without container |
| `IslandSceneLoader.Load` | **`SCENE OK` on 35/35 only while the 117 profile still pointed at `Anno1800Island`**; with the 117 schema set (`ANNO117-SCHEMA-SET.md`) the loader runs on 145/145 | the loader reaches the schema at `IslandSceneLoader.cs:68` → `GameDataTree.cs:67`, so this row was measured with a temporary schema substitution, not with 117's own set |
| header | `Version 2`, `GridWidth = 32 × MapSize`, `UnitScale 0.03125`, `NodeSize 32`, `PageSize 512`, cluster 32, `MinMeshLevel 2`, `MaxMeshLevel 12`, `TintPageSize 512` |
| page ladder | `ceil(log2(MapSize)) + 1` levels; every L0/L1 page is a 65,736 B placeholder; L2 carries geometry — 1800's rule |
| `.ctt` / tint `.dds` | `_CTT`+zlib→FileDB, same element set; 512×512 DXT1, 131,200 B |

So Phase C is **not** a reader rewrite. It is:

1. the 117 profile and path table (Phase B), so `data/base/config/...` resolves;
2. a `.cfg` branch in the prop descriptor — `PropGrid/FileNames` names `.cfg` in 117 (1800 names
   `.prp`/`.brp`), and the current reader feeds non-`.prp` files to the FileDB reader, which
   rejects the pseudo-XML: unresolved descriptors == prop file count on 35/35 islands;
3. nothing in the terrain reader. The first field that breaks is `Terrain/TintMapWidth` (absent from
   145/145, nullable, no render path consumes it), immediately followed by `TintMapHeight`.

`TintsMap`/`SlushMap` are gone from 117's `rd3d.data`; `MaterialSetFileName`, `MaxMeshLevel` and
`CoarseDisplacementMap` are new.

## What this does not do

- It does not render a 117 island. "Decodes and loads" is proven; "renders correctly" is not claimed
  — the 117 renderer is behind the unpacking blocker ([07-EXECUTABLE.md](ANNO117-07-EXECUTABLE.md) §9).
- It does not make `--package` or any second data source exist. The viewer still reads only
  `<game>\maindata`.
