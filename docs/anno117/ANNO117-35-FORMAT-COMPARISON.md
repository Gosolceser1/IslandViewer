# Anno 1800 vs Anno 117 — reader assumptions, field by field

Game: 117        Topic: readers
Status: current
Last verified: 2026-11-07 (mtime)
Supersedes: -        Superseded by: -
What our code assumes about Anno 1800, what Anno 117 actually ships, and which assumption breaks.
Every 117 column is a measurement on the installed build (2026-11-07); every "our code" column is a
`file:line` in this repository.

**Verdict by layer**

| layer | verdict |
|---|---|
| RDA container | **shared** — 42/42 archives pass every check `RdaDirectory` makes |
| index (`file.db` → `file_h.db`) | **different schema** — ids permuted, 8 attributes, flat `FileMap` |
| checksum | **same formula and salt**, different file names |
| install evidence / profile | **different** — no `data0.rda`, different archive taxonomy |
| path table | **partly shared** — both index roots are `data/`; 117 adds `shared/` and `filebrowsercache/` |
| island formats | **not examined yet** — see [04-ISLANDS.md](ANNO117-04-ISLANDS.md) |
| renderer / exe | **not examined yet** — see [07-EXECUTABLE.md](ANNO117-07-EXECUTABLE.md) |

## 1. Container (RDA V2.2)

| our code | assumption | 117 evidence | verdict |
|---|---|---|---|
| `RdaDirectory.cs:16` | magic `"Resource File V2.2"` (18 B) | 42/42 archives, first 64 B byte-identical to 1800 `data0.rda` | passes |
| `RdaDirectory.cs:18` | first block descriptor at `+0x310` (784) | 42/42; in 8 archives the value is exactly 792 | passes |
| `RdaDirectory.cs:20` | header size 792 | proven by those 8 archives: descriptor immediately after the header | passes |
| `RdaDirectory.cs:22-29` | 32-byte descriptor `{u32 flags, u32 count, u64 comp, u64 uncomp, u64 next}` | 24,023 descriptors parse, 0 violations of `uncomp == count × 560` | passes |
| `RdaDirectory.cs:40` | entry 560 B | 489,576 entries parse | passes |
| `RdaDirectory.cs:140` | `+520` position, `+528` compressed, `+536` uncompressed, `+544` mtime | verified on entries across all 42 archives | passes |
| `RdaDirectory.cs` chain walk | `next` terminates at file length | 42/42 chains end exactly at EOF | passes |
| `RdaEntry.cs:5`, `RdaMemberReader.cs:30-33` | block flag `8` = deleted | 23,247 flag-8 blocks, each `count == 1` with all-zero fields | passes |
| `RdaStoredBytes.cs:11-21` | bit 1 zlib, bit 2 XOR | 0 compressed/encrypted **directory** blocks; 341 index records carry `Flags=1`, so the member path will run | not exercised |

The container needs **no change**. `RdaConsole info/read/inspect` already work on all 42 archives.

## 2. Index

| our code | assumption | 117 evidence | verdict |
|---|---|---|---|
| `GameFileDatabase.cs:41,48` | index named `file.db` | 117 ships `file_h.db` (148,229,944 B); no `file.db` anywhere in `maindata` | **discovery added** (`IndexFileNames`) |
| `GameFileDatabase.cs:504-525` | version from the footer pair | footer `08 00 00 00 FD FF FF FF` → v3 | passes |
| `GameFileDatabase.cs:280-285` | six tags required **by name** | same six names, ids permuted (`FileMap=3, FileTree=4, PathMap=5`) | passes — name binding saves it |
| `GameFileDatabase.cs:287-297` | eleven attributes required by name, incl. `ResidentBufferIndex`, `Size`, `Buffer` | 8 attributes; those three absent | **fails loudly** (`RequireAttribute` throws) |
| `GameFileDatabase.cs:444-455` | `FileMap` only under `FileTree` / `PathContents` | flat `ArchiveMap > FileMap` | **fails silently if the attributes were relaxed** — records go to `Skipped` |
| `GameFileDatabase.cs:378-381` | the FileMap's first `StringId` is the path | 8-byte key, FNV-1a64 of the path | **misreads** — `FileName` overwrites it later, so it is recoverable |
| `GameFileDatabase.cs:341-355` | `Flags & 8` deleted, `& 4` resident, `& 1/2` compressed/encrypted | `8` ×22,836, `1` ×341, `4` ×0 | passes |
| `GameFileDatabase.cs:349` | absent `ResidentBufferIndex` → buffer 0 | moot: no resident records, no such attribute | needs optional handling |
| `GameFileDatabase.cs:468-472` | `ArchiveFiles` = `List + String + End` | 42 entries, same shape | passes |
| `GameFileDatabase.cs:418-421,497-499` | `LastArchiveFile`; `maindata/x.rda` → folder + basename | same | passes |
| `GameFileDatabase.cs:564-579,604-612` | dictionary names ASCII, values UTF-16LE | same | passes |

### The id trap

The ids are assigned by **first use**, not by a fixed enum. Measured:

- 117 record 0 emits `FileName, ArchiveFileIndex, Position, CompressedSize, UncompressedSize,
  ModificationTime` → ids 1–6 in that order; `Flags` first appears later → id 7;
  `LastArchiveFile` → id 8.
- 1800 record 0 emits `FileName, ArchiveFileIndex, Flags` → ids 1, 2, 3.

So `0x8003` means `Flags` in 1800 and `Position` in 117. **Bind by name.**

## 3. Checksum

| our code | assumption | 117 evidence | verdict |
|---|---|---|---|
| `GameFileChecksum.cs:48,50` | `checksum.db` | `checksum_h.db` (32 B) | **name discovered** |
| `GameFileChecksum.cs:52` | salt marker = wide `checksum.db` | wide `maindata/checksum_h.db` at `Anno117.exe:0x54A3780` | **marker parameterised** |
| `GameFileChecksum.cs:127` `Compute` | `md5(md5hex + "\r\n" + SALT)` | reproduces `checksum_h.db` exactly | passes |
| salt scan | 32 lowercase-hex ASCII ≤ 4096 B before the marker | same 32-char salt at `0x54A3690`, 130 B before the marker | passes |
| `ifo_checksum.db` | — | 10 ASCII bytes `3368597954` | **UNKNOWN** — see [GAPS.md](ANNO117-32-GAPS.md) |

## 4. Install evidence and profiles

| our code | assumption | 117 evidence | verdict |
|---|---|---|---|
| `GameProfiles.cs:20` | exe `Bin/Win64/Anno1800.exe`, folder `maindata`, confirm `^data0\.rda$`, Steam 916440 | `Anno117.exe`; **no `data0.rda`**; 42 named archives | `GameInstall.Detect` fails for 117 |
| `GameArchiveSet.cs:9,78-85` | `dataN` / `ll_ccN` / `benchmark` naming and rank | families: `graphics_*`, `provinces_*`, `dlc*`, `zz_patchfiles_*`, `config`, `shared_configs`, … | **different rule**; only the 4 locale names match |
| `GamePathTable.cs:6,8,52-112` | root `data/`, no shared folder, 1800 config paths | index roots `data/` 405,904, `shared/` 46,110, `filebrowsercache/` 463; config under `data/base/config/...` | **different table** |
| `GameFileDbFormat.cs:6-11` | accepted versions {1,2,3} | not consulted by `GameFileDatabase` today | wire it in when the schema moves to the profile |
| `FileDbSchemaSet.cs:3-6` | one schema set, `Anno1800Island` | 117 island documents not examined | needs its own set |

`tools/gameroot.py` carries the 117 row for **discovery only** (index name, checksum name, exe,
confirming archive `config.rda`).

## 5. What a 117 read hits, in order

1. `GameInstall.Detect` — no `data0.rda` → *"does not hold the archives of any supported game"*.
2. `GameFileDatabase.Open(maindata)` — `file.db` missing → `FileNotFoundException`.
3. `GameArchiveFiles.Build` — with an index present, goes to `BuildFromGameIndex`; a **missing** index
   would fall back to a glob (`GameArchiveFiles.cs:68-72`) that matches only the 4 locale archives.
   That fallback is now unreachable for 117 because `FindIndex` finds `file_h.db`.
4. Name fixed to `file_h.db` — `RequireAttribute("ResidentBufferIndex")` throws. **Loud.**
5. Attributes relaxed — 42 archives, correct `LastArchiveFile`, **0 files**, no exception.
6. Flat `FileMap` accepted — all 452,477 records bind by name; the key is overwritten by `FileName`.

Step 5 is the trap: a plausible empty index. Any 117 work must assert a non-zero record count.

## 6. The three changes a 117 index needs

1. index/checksum names from the profile — **proven**;
2. `ResidentBufferIndex`, `Size`, `Buffer` optional, empty `ResidentBuffers` allowed — **proven**;
3. `FileMap` directly under `ArchiveMap`, path from `FileName`, `0x8000` opaque — **proven** by
   walking all 452,477 records.

All three are **INFERRED** as an implementation: no patched reader was built or run.
