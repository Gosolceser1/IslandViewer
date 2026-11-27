# Archive override — how `file.db` selects the copy of a path that ships in several `.rda`

Game: 1800        Topic: engine
Status: current
Last verified: 2026-11-07 (mtime)
Supersedes: -        Superseded by: -

**Question.** `data/config/export/main/asset/assets.xml` (and other shared paths) ships in many
archives (`data0.rda` … `data33.rda`). Which copy does the engine read, and where is the
"later archive wins" rule implemented?

**Answer.** Not at run time. `maindata/file.db` is already a merged index: it holds **one record per
path**, and that record's `ArchiveFileIndex` names the archive the path is read from. The newest
archive's copy wins because the index was built that way. `LastArchiveFile` in the document is the
name of the last archive in `ArchiveFiles` (`maindata/ru_ru0.rda`), not a per-file selector.

## 1. Measured index (`GameFileDatabase`)

```
archives in ArchiveFiles order: 38
  [0]  data0.rda … [33] data33.rda
  [34] de_de0.rda [35] en_us0.rda [36] fr_fr0.rda [37] ru_ru0.rda
files:              442,067
duplicate paths:    0
LastArchiveFile:    maindata/ru_ru0.rda

data/config/export/main/asset/assets.xml
    archive 33   size 289,292,488 B   offset 0x4add8
data/dlc06/graphics/buildings/storytelling/fortress/rdm/fortress_square_01_02_lod1.rdm
    archive 16   size 9,078 B         offset 0x11c41869e
data/graphics/effects/water/waterfall_01.cfg
    archive 12   size 6,600 B         offset 0x561247bc
```

The same `assets.xml` path ships in 23 archives, growing monotonically:

| archive | uncompressed size | contains GUID 120243 |
|---|---:|---|
| data0 | 90,951,631 | no |
| data10 | 94,703,756 | no |
| data11 | 100,107,100 | no |
| data12 | 114,210,109 | no |
| data13 | 112,989,788 | no |
| data14 | 113,952,259 | no |
| data15 | 115,031,845 | no |
| data16 | 158,926,048 | **yes** |
| … | … | yes |
| data33 | **289,292,488** | **yes** |

`file.db` selects **archive 33**, the newest copy. A direct read of `data0.rda` sees the stale
90 MB document; that is why `120243 fortress_platforms_02` looked absent until the data33 copy was
read.

## 2. Engine-side evidence (Anno1800.exe)

### 2.1 The archive array is built in `ArchiveFiles` order

`FUN_14007db50` (the file.db reader/dispatcher):

| address | instruction | meaning |
|---|---|---|
| `14007ded7` | `LEA RDX,[0x145050550]` | string `"ArchiveFiles"` |
| `14007dfab` | `LEA RDX,[0x145050560]` | string `"LastArchiveFile"`, then `CALL 0x14009da60` (`FileDb_ReadStringField`) into the document object at `+0x88` |
| `14007e36e`–`14007e393` | `SUB RCX,[R12+0x50]`; magic `0x6666666666666667`, `SAR 4`, … | count = `(end − begin) / 0x28`: the `ArchiveFiles` entry stride is 40 bytes |
| `14007e402` | `MOV ECX,0xa8`; `CALL 0x1443d5968` | one 0xa8-byte archive object per archive entry |
| `14007e42d` | `MOV [RCX + R14*8],RAX` | archive object stored at `array[index]` |
| `14007e434` | `CMP R14,RSI; JC 0x14007e402` | loop over every archive entry, in list order |

So the runtime archive array index is exactly the position in `ArchiveFiles`: `data0` = 0 …
`data33` = 33, then the four localisation archives.

### 2.2 Each file record carries its archive index

`FUN_14009eb20` reads one `FileMap` record:

| address | instruction | meaning |
|---|---|---|
| `14009f377` | `LEA RDX,[0x145050f70]`; `CALL 0x140099720` | string `"ArchiveFileIndex"` read into `record+0` |
| `14009f38d` | `LEA RDX,[0x145050fa8]`; `CALL 0x140099680` | next record field into `record+0x8` (Position) |
| `14009f3a3` | `LEA RDX,[0x145050f98]` | next field into `record+0x10` |
| `14009f3b9` | `LEA RDX,[0x145050fd0]` | next field into `record+0x18` |
| `14009f3cf` | `LEA RDX,[0x145050fb8]` | next field into `record+0x20` |

Callers `FUN_1400a2b00` (the path-map walk) invoke it per `FileMap` at `1400a2e86` and
`1400a3399`; `FUN_1400a34d0` does the same at `1400a34fc`/`1400a3532`.

`ArchiveFileIndex` is an **optional** attribute that is omitted when its value is 0 (`GameFileDatabase`
reads a missing index as 0), which is what a direct array index looks like.

### 2.3 What this establishes

- **CONFIRMED by instructions**: the engine builds the archive array in `ArchiveFiles` order; every
  file record carries an `ArchiveFileIndex`; the document carries a `LastArchiveFile` string.
- **CONFIRMED by the shipped index**: `file.db` has 442,067 records and **zero duplicate paths**;
  each path is stored once with the archive it is read from.
- **CONFIRMED for the `assets.xml` case**: the record points at archive 33 (the 289 MB copy).
- **INFERRED (not traced)**: the accessor that opens the file uses `record+0` to index the array.
  The record layout and the index document make the intent unambiguous, but the seek call itself
  was not followed to an instruction.
- **UNKNOWN**: the offline packer that writes `file.db` (`LastArchiveFile` / `ArchiveFileIndex`) is
  not in the exe. "Later archives overwrite earlier ones" is therefore evidenced by the index
  contents (one record, index = newest copy), not by decompiled builder code.

## 3. Consequence for the viewer

`GameFileDatabase` reads `ArchiveFileIndex` per record and `RdaFileSystem.FromFileDatabase` keeps
that one record, so `<game>\maindata` reads the same copy the engine does. `RdaFileSystem.Build`
(used when reading archives directly) merges in load order with `dictionary[path] = entry`, i.e. a
later archive replaces an earlier one — the same result as the engine's index.

A tool that reads an `.rda` by hand instead of through `file.db` can read an older copy; that is an
audit bug, not a game behaviour.
